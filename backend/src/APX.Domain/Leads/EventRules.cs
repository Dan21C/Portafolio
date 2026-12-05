namespace APX.Domain.Leads;

/// <summary>Reglas de eventos y sedes.</summary>
public static class EventRules
{
    /// <summary>La fecha de fin no puede ser anterior a la de inicio (también hay un CHECK en la base).</summary>
    public static bool DatesAreValid(DateOnly? start, DateOnly? end) => start is null || end is null || end >= start;

    /// <summary>Clave de duplicado: mismo nombre normalizado y misma edición.</summary>
    public static bool IsSameEvent(string normalizedName, int? edition, LeadEvent other) => other.NormalizedName == normalizedName && other.Edition == edition;

    /// <summary>Nombre con la edición, tal como lo escriben en las hojas ("ANATO 2027").</summary>
    public static string DisplayName(string name, int? edition) => edition is { } year ? $"{name} {year}" : name;
}

/// <summary>Reglas del registro de correos enviados.</summary>
public static class EmailLogRules
{
    /// <summary>Un contacto no debe recibir dos correos de la misma campaña en esta ventana.</summary>
    public static readonly TimeSpan DuplicateWindow = TimeSpan.FromHours(72);

    public static bool IsDuplicate(DateTimeOffset previousSentAt, DateTimeOffset sentAt) => (sentAt - previousSentAt).Duration() < DuplicateWindow;

    /// <summary>Resultados válidos al marcar la respuesta a un correo.</summary>
    public static readonly IReadOnlySet<InteractionOutcome> ReplyOutcomes = new HashSet<InteractionOutcome>
    {
        InteractionOutcome.RepliedPositive, InteractionOutcome.RepliedNeutral, InteractionOutcome.RepliedNegative, InteractionOutcome.MeetingBooked, InteractionOutcome.UnsubscribeRequest,
    };
}
