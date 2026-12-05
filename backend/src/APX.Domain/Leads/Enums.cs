using System.Text.Json.Serialization;

namespace APX.Domain.Leads;

// Los valores se guardan en la base y viajan por la API en snake_case (p. ej. NotVerified -> "not_verified").
// Cuando el nombre no se puede derivar (empiezan por número) se fija con JsonStringEnumMemberName.

public enum Industry { Tourism, Retail, BankingInsurance, BtlAgency, GovernmentGuild, Education, Technology, ConsumerGoods, Other }

public enum CompanySizeRange
{
    [JsonStringEnumMemberName("1_10")] From1To10,
    [JsonStringEnumMemberName("11_50")] From11To50,
    [JsonStringEnumMemberName("51_200")] From51To200,
    [JsonStringEnumMemberName("201_1000")] From201To1000,
    [JsonStringEnumMemberName("1000_plus")] Over1000,
}

public enum IcpFit { A, B, C, Unknown }
public enum Department { Marketing, Communications, Executive, Events, Purchasing, It, Other }
public enum Seniority { Executive, Director, Manager, Senior, Junior, Unknown }
public enum DecisionRole { DecisionMaker, Influencer, Operational, Unknown }
public enum EmailStatus { Valid, AcceptAll, Unknown, Invalid, NotVerified }

public enum LifecycleStatus { New, InSequence, Contacted, Replied, Qualified, Opportunity, Customer, Unresponsive, Discarded, DoNotContact }

public enum ConsentStatus { Unknown, LegitimateInterest, OptedIn, OptedOut }

public enum InteractionChannel { Email, Call, Whatsapp, Linkedin, Meeting, Event, Other }
public enum InteractionDirection { Outbound, Inbound }
public enum InteractionOutcome { Sent, NoAnswer, Bounced, RepliedPositive, RepliedNeutral, RepliedNegative, UnsubscribeRequest, MeetingBooked, Other }

/// <summary>Quién creó o cambió un registro: una persona del CRM, un agente externo por API o el propio sistema.</summary>
public enum ActorType { User, Agent, System }

public enum ServiceType { InteractiveScreen, Kiosk, BrandGame, Robot, CustomSoftware, Other }
public enum OpportunityStage { Meeting, ProposalSent, Negotiation, Won, Lost }

public enum LeadSourceType { Hunter, Manual, Referral, Event, WebForm, MetaAds, GoogleAds, Agent, Other }

public enum EventCategory { TradeFair, Congress, Launch, Festival, Corporate, Other }
public enum EventFormat { InPerson, Hybrid, Virtual }
public enum AudienceType { B2b, B2c, Mixed }
public enum Confidence { High, Medium, Low }
/// <summary>Prospecto: se está evaluando. En campaña: se está contactando a sus leads. Cerrado: terminó la campaña. Descartado: no se trabajará.</summary>
public enum EventStatus { Prospect, InCampaign, Closed, Discarded }
public enum EventImpact { Low, Medium, High }

public enum SegmentStatus { Draft, Approved, Running, Paused, Archived }

public enum ImportBatchStatus { Pending, Processing, Completed, Failed }
