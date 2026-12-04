namespace APX.Domain.Leads;

/// <summary>Eventos de dominio. Más adelante un handler los publicará como webhooks de salida.</summary>
public interface IDomainEvent { DateTimeOffset OccurredAt { get; } }

public sealed record ContactStatusChanged(Guid ContactId, LifecycleStatus? From, LifecycleStatus To, string? Reason, Actor Actor, DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record InteractionRegistered(Guid ContactId, Guid InteractionId, InteractionChannel Channel, InteractionDirection Direction, InteractionOutcome Outcome, DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record ContactRepliedEvent(Guid ContactId, Guid InteractionId, InteractionOutcome Outcome, DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>Quién hace un cambio. Usuario del CRM, agente (nombre del api_client) o sistema (jobs).</summary>
public sealed record Actor(ActorType Type, Guid? UserId = null, string? AgentName = null)
{
    public static Actor User(Guid userId) => new(ActorType.User, userId);
    public static Actor Agent(string name) => new(ActorType.Agent, null, name);
    public static readonly Actor System = new(ActorType.System, null, "system");
}
