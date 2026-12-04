namespace APX.Domain.Leads;

public sealed class LeadRuleException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Máquina de estados del ciclo de vida del contacto (regla de negocio 5).</summary>
public static class ContactLifecycle
{
    private static readonly IReadOnlyDictionary<LifecycleStatus, LifecycleStatus[]> Transitions = new Dictionary<LifecycleStatus, LifecycleStatus[]>
    {
        [LifecycleStatus.New] = [LifecycleStatus.InSequence, LifecycleStatus.Contacted, LifecycleStatus.Replied, LifecycleStatus.Qualified, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.InSequence] = [LifecycleStatus.Contacted, LifecycleStatus.Replied, LifecycleStatus.Unresponsive, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.Contacted] = [LifecycleStatus.InSequence, LifecycleStatus.Replied, LifecycleStatus.Qualified, LifecycleStatus.Unresponsive, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.Replied] = [LifecycleStatus.Qualified, LifecycleStatus.Unresponsive, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.Qualified] = [LifecycleStatus.Opportunity, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.Opportunity] = [LifecycleStatus.Customer, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.Customer] = [LifecycleStatus.DoNotContact],
        [LifecycleStatus.Unresponsive] = [LifecycleStatus.Contacted, LifecycleStatus.Replied, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
        [LifecycleStatus.Discarded] = [LifecycleStatus.New, LifecycleStatus.Replied, LifecycleStatus.DoNotContact],
        [LifecycleStatus.DoNotContact] = [],
    };

    public static readonly IReadOnlySet<LifecycleStatus> ActiveStatuses = new HashSet<LifecycleStatus> { LifecycleStatus.New, LifecycleStatus.InSequence, LifecycleStatus.Contacted, LifecycleStatus.Replied, LifecycleStatus.Qualified };

    public static IReadOnlyList<LifecycleStatus> AllowedFrom(LifecycleStatus from) => Transitions[from];

    public static bool CanTransition(Contact contact, LifecycleStatus to, out string? errorCode)
    {
        errorCode = null;
        if (contact.LifecycleStatus == to) { errorCode = "status_unchanged"; return false; }
        if (ContactRules.IsBlocked(contact) && to is LifecycleStatus.New or LifecycleStatus.InSequence) { errorCode = "contact_blocked"; return false; }
        if (to == LifecycleStatus.InSequence && contact.EmailStatus == EmailStatus.Invalid) { errorCode = "email_invalid"; return false; }
        if (!Transitions[contact.LifecycleStatus].Contains(to)) { errorCode = "invalid_transition"; return false; }
        return true;
    }

    /// <summary>Nombre del estado para los mensajes que ve el usuario.</summary>
    public static string SpanishName(LifecycleStatus status) => status switch
    {
        LifecycleStatus.New => "nuevo", LifecycleStatus.InSequence => "en secuencia", LifecycleStatus.Contacted => "contactado", LifecycleStatus.Replied => "respondió",
        LifecycleStatus.Qualified => "calificado", LifecycleStatus.Opportunity => "oportunidad", LifecycleStatus.Customer => "cliente", LifecycleStatus.Unresponsive => "sin respuesta",
        LifecycleStatus.Discarded => "descartado", _ => "no contactar",
    };

    /// <summary>Cambia el estado validando la transición, escribe el historial y levanta <see cref="ContactStatusChanged"/>.</summary>
    public static ContactStatusHistory ChangeStatus(Contact contact, LifecycleStatus to, Actor actor, DateTimeOffset now, string? reason = null)
    {
        if (!CanTransition(contact, to, out var code))
            throw new LeadRuleException(code!, code switch
            {
                "status_unchanged" => "El contacto ya está en ese estado.",
                "contact_blocked" => "El contacto pidió no ser contactado o retiró su consentimiento; no puede volver a nuevo ni entrar a secuencias.",
                "email_invalid" => "Un contacto con correo inválido no puede entrar a secuencias.",
                _ => $"No se puede pasar de \"{SpanishName(contact.LifecycleStatus)}\" a \"{SpanishName(to)}\".",
            });
        if (to == LifecycleStatus.Discarded && string.IsNullOrWhiteSpace(reason)) throw new LeadRuleException("discard_reason_required", "Para descartar un contacto hay que indicar el motivo.");
        return Apply(contact, to, actor, now, reason);
    }

    /// <summary>Cambios que impone el sistema por una regla (correo rebotado, baja, cadencia). No pasan por la tabla de transiciones.</summary>
    internal static ContactStatusHistory Force(Contact contact, LifecycleStatus to, Actor actor, DateTimeOffset now, string reason) => Apply(contact, to, actor, now, reason);

    private static ContactStatusHistory Apply(Contact contact, LifecycleStatus to, Actor actor, DateTimeOffset now, string? reason)
    {
        var from = contact.LifecycleStatus;
        contact.LifecycleStatus = to;
        contact.DiscardReason = to == LifecycleStatus.Discarded ? reason?.Trim() : null;
        if (to is not (LifecycleStatus.New or LifecycleStatus.InSequence)) { contact.SequenceId = null; contact.SequenceStep = null; }
        if (!ActiveStatuses.Contains(to)) { contact.NextStepAt = null; contact.NextStepNote = null; }
        contact.UpdatedAt = now;
        var history = new ContactStatusHistory { Id = Guid.NewGuid(), ContactId = contact.Id, FromStatus = from, ToStatus = to, Reason = reason?.Trim(), ChangedByType = actor.Type, ChangedByUserId = actor.UserId, ChangedByAgent = actor.AgentName, ChangedAt = now };
        contact.StatusHistory.Add(history);
        contact.Raise(new ContactStatusChanged(contact.Id, from, to, history.Reason, actor, now));
        return history;
    }
}
