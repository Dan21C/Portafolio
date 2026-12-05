namespace APX.Domain.Leads;

public sealed record CadencePolicy(int MaxAttempts = 5, int WindowDays = 14);

/// <summary>Reglas de negocio del contacto que no dependen de infraestructura (reglas 3, 4, 6, 7, 8, 9 y 10).</summary>
public static class ContactRules
{
    public const int MinHunterConfidence = 70;

    /// <summary>Regla 3: no contactar nunca más.</summary>
    public static bool IsBlocked(Contact contact) => contact.LifecycleStatus == LifecycleStatus.DoNotContact || contact.ConsentStatus == ConsentStatus.OptedOut;

    /// <summary>Debe tener email o teléfono, y nombre o empresa. Devuelve los errores por campo.</summary>
    public static IReadOnlyDictionary<string, string[]> ValidateIdentity(Contact contact)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(contact.Email) && string.IsNullOrWhiteSpace(contact.Phone)) errors["email"] = ["El contacto necesita un correo o un teléfono."];
        if (string.IsNullOrWhiteSpace(contact.FirstName) && string.IsNullOrWhiteSpace(contact.LastName) && contact.CompanyId is null && contact.Company is null) errors["firstName"] = ["El contacto necesita un nombre o una empresa."];
        if (contact.HunterConfidence is < 0 or > 100) errors["hunterConfidence"] = ["La confianza debe estar entre 0 y 100."];
        return errors;
    }

    /// <summary>Regla 4: calidad del correo. Inválido descarta; dudoso marca para revisión.</summary>
    public static void ApplyEmailQuality(Contact contact, Actor actor, DateTimeOffset now)
    {
        contact.NeedsReview = !string.IsNullOrWhiteSpace(contact.Email) && contact.EmailStatus != EmailStatus.Invalid
            && (contact.EmailStatus is EmailStatus.AcceptAll or EmailStatus.Unknown || contact.HunterConfidence < MinHunterConfidence);
        if (contact.EmailStatus == EmailStatus.Invalid && string.IsNullOrWhiteSpace(contact.Phone)
            && contact.LifecycleStatus is not (LifecycleStatus.Discarded or LifecycleStatus.DoNotContact or LifecycleStatus.Customer or LifecycleStatus.Opportunity))
            ContactLifecycle.Force(contact, LifecycleStatus.Discarded, actor, now, "Correo inválido");
    }

    /// <summary>Base legal para correos comerciales: autorización explícita (marketing_consent) o interés legítimo.</summary>
    public static bool HasMarketingBasis(Contact contact) => !IsBlocked(contact) && (contact.MarketingConsent || contact.ConsentStatus == ConsentStatus.LegitimateInterest);

    /// <summary>Regla 9, más la base legal para correos comerciales.</summary>
    public static bool IsEligibleForSequence(Contact contact, CadencePolicy cadence) =>
        contact.DeletedAt is null && !IsBlocked(contact) && HasMarketingBasis(contact) && contact.EmailStatus == EmailStatus.Valid && !string.IsNullOrWhiteSpace(contact.Email)
        && contact.LifecycleStatus is LifecycleStatus.New or LifecycleStatus.InSequence && contact.AttemptsCount < cadence.MaxAttempts;

    /// <summary>Regla 10.</summary>
    public static bool IsEligibleForWhatsapp(Contact contact) =>
        contact.DeletedAt is null && !IsBlocked(contact) && contact.HasWhatsapp && contact.WhatsappOptIn && !string.IsNullOrWhiteSpace(contact.Phone);

    /// <summary>Regla 7: un contacto activo necesita próximo paso.</summary>
    public static bool RequiresNextStep(Contact contact) => ContactLifecycle.ActiveStatuses.Contains(contact.LifecycleStatus);

    /// <summary>Regla 7 (API): si falta el próximo paso, hoy + 2 días hábiles en Bogotá a las 9:00. No contempla festivos.</summary>
    public static DateTimeOffset DefaultNextStep(DateTimeOffset now, int businessDays = 2)
    {
        var zone = BogotaTimeZone();
        var local = TimeZoneInfo.ConvertTime(now, zone).Date;
        var added = 0;
        while (added < businessDays) { local = local.AddDays(1); if (local.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) added++; }
        var at = local.AddHours(9);
        // Se devuelve en UTC: es lo que guarda Postgres (timestamptz) y Npgsql no acepta otros desfases.
        return new DateTimeOffset(at, zone.GetUtcOffset(at)).ToUniversalTime();
    }

    /// <summary>America/Bogota (UTC-5, sin horario de verano). Si el sistema no tiene la zona, usa el desfase fijo.</summary>
    public static TimeZoneInfo BogotaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(LeadDefaults.TimeZoneId); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.CreateCustomTimeZone(LeadDefaults.TimeZoneId, TimeSpan.FromHours(-5), "Bogotá", "Bogotá"); }
    }

    public static bool IsOverdue(Contact contact, DateTimeOffset now) => RequiresNextStep(contact) && contact.NextStepAt is { } next && next <= now;

    /// <summary>
    /// Regla 8: pasa a unresponsive si no ha respondido desde el primer intento, su secuencia ya no tiene pasos
    /// pendientes y además (a) llegó al máximo de intentos o (b) pasó la ventana de días desde <c>FirstContactAt</c>.
    /// Mientras queden pasos programados nunca se marca. Si el contacto tiene secuencia, <c>contact.Sequence.Steps</c>
    /// debe venir cargado; si no viene, se asume que quedan pasos (no se marca).
    /// </summary>
    public static bool ShouldBecomeUnresponsive(Contact contact, CadencePolicy cadence, DateTimeOffset now)
    {
        if (contact.LifecycleStatus is not (LifecycleStatus.InSequence or LifecycleStatus.Contacted)) return false;
        if (contact.AttemptsCount == 0) return false;
        var repliedAfterFirstTouch = contact.LastReplyAt is { } reply && (contact.FirstContactAt is null || reply >= contact.FirstContactAt);
        if (repliedAfterFirstTouch) return false;
        if (HasPendingSequenceSteps(contact)) return false;
        return contact.AttemptsCount >= cadence.MaxAttempts || (contact.FirstContactAt is { } first && first <= now.AddDays(-cadence.WindowDays));
    }

    /// <summary>True si el contacto está en una secuencia con pasos posteriores a <c>SequenceStep</c> (el último paso ejecutado).</summary>
    public static bool HasPendingSequenceSteps(Contact contact)
    {
        if (contact.SequenceId is null) return false;
        if (contact.Sequence is null) return true;
        var done = contact.SequenceStep ?? 0;
        return contact.Sequence.Steps.Any(step => step.StepOrder > done);
    }

    public static ContactStatusHistory MarkUnresponsive(Contact contact, CadencePolicy cadence, DateTimeOffset now) =>
        ContactLifecycle.Force(contact, LifecycleStatus.Unresponsive, Actor.System, now, $"Sin respuesta tras {contact.AttemptsCount} intentos (máximo {cadence.MaxAttempts} en {cadence.WindowDays} días)");

    /// <summary>
    /// Regla 6: efectos de una interacción sobre el contacto. Devuelve true si hay que crear una oportunidad en etapa meeting
    /// (la creación y la transacción las maneja Application).
    /// </summary>
    private static string FirstContactReason(Interaction interaction) => interaction.Channel == InteractionChannel.Email
        ? (interaction.Campaign is { Length: > 0 } campaign ? $"Correo enviado ({campaign})" : "Correo enviado")
        : "Primer contacto registrado";

    public static bool ApplyInteraction(Contact contact, Interaction interaction, Actor actor, DateTimeOffset now)
    {
        contact.Raise(new InteractionRegistered(contact.Id, interaction.Id, interaction.Channel, interaction.Direction, interaction.Outcome, now));
        contact.UpdatedAt = now;

        if (interaction.Direction == InteractionDirection.Outbound)
        {
            contact.AttemptsCount++;
            contact.FirstContactAt ??= interaction.OccurredAt;
            if (contact.LastContactAt is null || interaction.OccurredAt > contact.LastContactAt) contact.LastContactAt = interaction.OccurredAt;
            if (contact.LifecycleStatus == LifecycleStatus.New && interaction.Outcome != InteractionOutcome.Bounced) ContactLifecycle.Force(contact, LifecycleStatus.Contacted, actor, now, FirstContactReason(interaction));
        }

        if (interaction.Outcome == InteractionOutcome.Bounced)
        {
            contact.EmailStatus = EmailStatus.Invalid;
            ApplyEmailQuality(contact, actor, now);
            return false;
        }

        if (interaction.Outcome == InteractionOutcome.UnsubscribeRequest)
        {
            contact.ConsentStatus = ConsentStatus.OptedOut;
            contact.ConsentAt = now;
            contact.ConsentSource = $"unsubscribe:{interaction.Channel.ToString().ToLowerInvariant()}";
            contact.WhatsappOptIn = false;
            contact.MarketingConsent = false; contact.MarketingConsentAt = null;
            if (contact.LifecycleStatus != LifecycleStatus.DoNotContact) ContactLifecycle.Force(contact, LifecycleStatus.DoNotContact, actor, now, "Pidió no ser contactado");
            return false;
        }

        if (interaction.IsReply)
        {
            if (contact.LastReplyAt is null || interaction.OccurredAt > contact.LastReplyAt) contact.LastReplyAt = interaction.OccurredAt;
            contact.SequenceId = null; contact.SequenceStep = null;
            contact.Raise(new ContactRepliedEvent(contact.Id, interaction.Id, interaction.Outcome, now));
            if (contact.LifecycleStatus is LifecycleStatus.New or LifecycleStatus.InSequence or LifecycleStatus.Contacted or LifecycleStatus.Unresponsive or LifecycleStatus.Discarded)
                ContactLifecycle.Force(contact, LifecycleStatus.Replied, actor, now, "Respondió");
            if (RequiresNextStep(contact) && contact.NextStepAt is null) contact.NextStepAt = DefaultNextStep(now);
        }

        return interaction.Outcome == InteractionOutcome.MeetingBooked;
    }
}
