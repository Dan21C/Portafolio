namespace APX.Domain.Leads;

/// <summary>Pesos del lead score v1. Se cargan desde configuración (LeadScoring en appsettings); estos son los valores por defecto.</summary>
public sealed record LeadScoreWeights
{
    public Dictionary<Industry, int> Industry { get; init; } = new()
    {
        [Leads.Industry.Tourism] = 15, [Leads.Industry.Retail] = 15, [Leads.Industry.BankingInsurance] = 15, [Leads.Industry.ConsumerGoods] = 15,
        [Leads.Industry.BtlAgency] = 12, [Leads.Industry.GovernmentGuild] = 10, [Leads.Industry.Technology] = 8, [Leads.Industry.Education] = 5,
    };
    public Dictionary<CompanySizeRange, int> SizeRange { get; init; } = new()
    {
        [CompanySizeRange.From51To200] = 10, [CompanySizeRange.From201To1000] = 15, [CompanySizeRange.Over1000] = 15, [CompanySizeRange.From11To50] = 5,
    };
    public Dictionary<IcpFit, int> IcpFit { get; init; } = new() { [Leads.IcpFit.A] = 15, [Leads.IcpFit.B] = 8, [Leads.IcpFit.C] = 2 };
    public Dictionary<Seniority, int> Seniority { get; init; } = new() { [Leads.Seniority.Executive] = 15, [Leads.Seniority.Director] = 15, [Leads.Seniority.Manager] = 10, [Leads.Seniority.Senior] = 4 };
    public Dictionary<DecisionRole, int> DecisionRole { get; init; } = new() { [Leads.DecisionRole.DecisionMaker] = 15, [Leads.DecisionRole.Influencer] = 8, [Leads.DecisionRole.Operational] = 2 };
    public Dictionary<Department, int> Department { get; init; } = new() { [Leads.Department.Marketing] = 10, [Leads.Department.Communications] = 8, [Leads.Department.Events] = 10, [Leads.Department.Executive] = 8 };
    public int ValidEmail { get; init; } = 5;
    public int Replied { get; init; } = 20;
    public int RepliedPositive { get; init; } = 10;
    public int MeetingBooked { get; init; } = 25;
}

/// <summary>Señales de interés que salen de las interacciones del contacto.</summary>
public sealed record LeadInterest(bool Replied, bool RepliedPositive, bool MeetingBooked)
{
    public static LeadInterest From(IEnumerable<Interaction> interactions)
    {
        var list = interactions as IReadOnlyCollection<Interaction> ?? interactions.ToList();
        return new(list.Any(x => x.IsReply), list.Any(x => x.Outcome == InteractionOutcome.RepliedPositive), list.Any(x => x.Outcome == InteractionOutcome.MeetingBooked));
    }
}

/// <summary>Lead score v1 = ajuste al ICP (empresa y cargo) + interés. Un contacto bloqueado vale 0.</summary>
public sealed class LeadScoringService(LeadScoreWeights weights)
{
    public int Calculate(Contact contact, Company? company, LeadInterest interest)
    {
        if (ContactRules.IsBlocked(contact)) return 0;
        static int Points<T>(Dictionary<T, int> table, T? key) where T : struct, Enum => key is { } value && table.TryGetValue(value, out var points) ? points : 0;
        var score = 0;
        if (company is not null) score += Points(weights.Industry, company.Industry) + Points(weights.SizeRange, company.SizeRange) + Points(weights.IcpFit, company.IcpFit);
        score += Points(weights.Seniority, contact.Seniority) + Points(weights.DecisionRole, contact.DecisionRole) + Points(weights.Department, contact.Department);
        if (contact.EmailStatus == EmailStatus.Valid) score += weights.ValidEmail;
        if (interest.Replied) score += weights.Replied;
        if (interest.RepliedPositive) score += weights.RepliedPositive;
        if (interest.MeetingBooked) score += weights.MeetingBooked;
        return Math.Clamp(score, 0, 100);
    }
}
