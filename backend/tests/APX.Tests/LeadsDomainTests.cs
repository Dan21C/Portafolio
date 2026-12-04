using APX.Domain.Leads;
using Xunit;

namespace APX.Tests;

public sealed class LeadsDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 15, 0, 0, TimeSpan.Zero); // viernes 10:00 en Bogotá
    private static readonly Actor User = Actor.User(Guid.NewGuid());

    private static Contact NewContact(LifecycleStatus status = LifecycleStatus.New, EmailStatus emailStatus = EmailStatus.Valid) =>
        new() { Id = Guid.NewGuid(), FirstName = "Ana", Email = "ana@empresa.co", EmailStatus = emailStatus, LifecycleStatus = status };

    private static Interaction Touch(InteractionDirection direction, InteractionOutcome outcome, DateTimeOffset? at = null) =>
        new() { Id = Guid.NewGuid(), Channel = InteractionChannel.Email, Direction = direction, Outcome = outcome, OccurredAt = at ?? Now };

    // Normalización

    [Theory]
    [InlineData("  Ana.Perez@Empresa.CO ", "ana.perez@empresa.co")]
    [InlineData("ana perez@empresa.co", "anaperez@empresa.co")]
    [InlineData("no-es-correo", null)]
    [InlineData("", null)]
    public void Email_is_normalized(string input, string? expected) => Assert.Equal(expected, Normalize.Email(input));

    [Theory]
    [InlineData("https://www.Empresa.com.co/contacto?x=1", "empresa.com.co")]
    [InlineData("http://empresa.co:8080", "empresa.co")]
    [InlineData("WWW.empresa.co.", "empresa.co")]
    [InlineData("ana@sub.empresa.co", "sub.empresa.co")]
    [InlineData("empresa", null)]
    public void Domain_is_normalized(string input, string? expected) => Assert.Equal(expected, Normalize.Domain(input));

    [Theory]
    [InlineData("310 770 0619", "+573107700619")]
    [InlineData("(601) 555 1234", "+576015551234")]
    [InlineData("+57 310-770-0619", "+573107700619")]
    [InlineData("573107700619", "+573107700619")]
    [InlineData("+1 (415) 555-0100", "+14155550100")]
    [InlineData("0034 600 123 456", "+34600123456")]
    [InlineData("123", null)]
    public void Phone_is_normalized_to_E164_with_Colombia_default(string input, string? expected) => Assert.Equal(expected, Normalize.Phone(input));

    [Fact]
    public void Names_are_compared_without_accents_case_or_extra_spaces() =>
        Assert.Equal(Normalize.Name("Vitrina  Turística ANATO"), Normalize.Name("vitrina turistica anato"));

    // Máquina de estados

    [Fact]
    public void Valid_transition_writes_history_and_raises_event()
    {
        var contact = NewContact();
        var history = ContactLifecycle.ChangeStatus(contact, LifecycleStatus.Contacted, User, Now);
        Assert.Equal(LifecycleStatus.Contacted, contact.LifecycleStatus);
        Assert.Equal(LifecycleStatus.New, history.FromStatus);
        Assert.Equal(ActorType.User, history.ChangedByType);
        Assert.Single(contact.StatusHistory);
        Assert.IsType<ContactStatusChanged>(Assert.Single(contact.DomainEvents));
    }

    [Theory]
    [InlineData(LifecycleStatus.New, LifecycleStatus.Customer)]
    [InlineData(LifecycleStatus.Replied, LifecycleStatus.InSequence)]
    [InlineData(LifecycleStatus.Qualified, LifecycleStatus.Customer)]
    [InlineData(LifecycleStatus.Customer, LifecycleStatus.New)]
    public void Invalid_transitions_are_rejected(LifecycleStatus from, LifecycleStatus to)
    {
        var error = Assert.Throws<LeadRuleException>(() => ContactLifecycle.ChangeStatus(NewContact(from), to, User, Now));
        Assert.Equal("invalid_transition", error.Code);
    }

    [Fact]
    public void Discarding_requires_a_reason()
    {
        var contact = NewContact();
        Assert.Equal("discard_reason_required", Assert.Throws<LeadRuleException>(() => ContactLifecycle.ChangeStatus(contact, LifecycleStatus.Discarded, User, Now)).Code);
        ContactLifecycle.ChangeStatus(contact, LifecycleStatus.Discarded, User, Now, "No es el perfil");
        Assert.Equal("No es el perfil", contact.DiscardReason);
        Assert.Null(contact.NextStepAt);
    }

    [Fact]
    public void Do_not_contact_is_final()
    {
        var contact = NewContact(LifecycleStatus.DoNotContact);
        foreach (var status in Enum.GetValues<LifecycleStatus>().Where(x => x != LifecycleStatus.DoNotContact))
            Assert.False(ContactLifecycle.CanTransition(contact, status, out _));
    }

    [Fact]
    public void Opted_out_contact_never_returns_to_new_or_sequences()
    {
        var contact = NewContact(LifecycleStatus.Discarded);
        contact.ConsentStatus = ConsentStatus.OptedOut;
        Assert.False(ContactLifecycle.CanTransition(contact, LifecycleStatus.New, out var code));
        Assert.Equal("contact_blocked", code);
        Assert.False(ContactRules.IsEligibleForSequence(contact, new CadencePolicy()));
    }

    [Fact]
    public void Contact_with_invalid_email_cannot_enter_sequence()
    {
        Assert.False(ContactLifecycle.CanTransition(NewContact(emailStatus: EmailStatus.Invalid), LifecycleStatus.InSequence, out var code));
        Assert.Equal("email_invalid", code);
    }

    // Calidad del correo

    [Theory]
    [InlineData(EmailStatus.AcceptAll, 95, true)]
    [InlineData(EmailStatus.Unknown, 95, true)]
    [InlineData(EmailStatus.Valid, 60, true)]
    [InlineData(EmailStatus.Valid, 90, false)]
    [InlineData(EmailStatus.NotVerified, null, false)]
    public void Doubtful_email_needs_review(EmailStatus status, int? confidence, bool expected)
    {
        var contact = NewContact(emailStatus: status); contact.HunterConfidence = confidence;
        ContactRules.ApplyEmailQuality(contact, User, Now);
        Assert.Equal(expected, contact.NeedsReview);
    }

    [Fact]
    public void Invalid_email_without_phone_discards_the_contact()
    {
        var contact = NewContact(emailStatus: EmailStatus.Invalid);
        ContactRules.ApplyEmailQuality(contact, User, Now);
        Assert.Equal(LifecycleStatus.Discarded, contact.LifecycleStatus);
        Assert.Equal("Correo inválido", contact.DiscardReason);
    }

    [Fact]
    public void Identity_requires_email_or_phone_and_name_or_company()
    {
        Assert.Empty(ContactRules.ValidateIdentity(NewContact()));
        var errors = ContactRules.ValidateIdentity(new Contact { Id = Guid.NewGuid() });
        Assert.Contains("email", errors.Keys); Assert.Contains("firstName", errors.Keys);
        Assert.Empty(ContactRules.ValidateIdentity(new Contact { Id = Guid.NewGuid(), Phone = "+573107700619", CompanyId = Guid.NewGuid() }));
    }

    // Efectos de las interacciones

    [Fact]
    public void Outbound_touch_counts_attempt_and_moves_new_to_contacted()
    {
        var contact = NewContact();
        ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Outbound, InteractionOutcome.Sent), User, Now);
        Assert.Equal(1, contact.AttemptsCount);
        Assert.Equal(Now, contact.LastContactAt);
        Assert.Equal(Now, contact.FirstContactAt);
        Assert.Equal(LifecycleStatus.Contacted, contact.LifecycleStatus);
    }

    [Fact]
    public void Reply_leaves_sequence_and_moves_to_replied()
    {
        var contact = NewContact(LifecycleStatus.InSequence); contact.SequenceId = Guid.NewGuid(); contact.SequenceStep = 2;
        ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Inbound, InteractionOutcome.RepliedNeutral), Actor.Agent("n8n-inbox"), Now);
        Assert.Equal(LifecycleStatus.Replied, contact.LifecycleStatus);
        Assert.Null(contact.SequenceId); Assert.Null(contact.SequenceStep);
        Assert.Equal(Now, contact.LastReplyAt);
        Assert.NotNull(contact.NextStepAt);
        Assert.Contains(contact.DomainEvents, x => x is ContactRepliedEvent);
        Assert.Equal("n8n-inbox", contact.StatusHistory.Single().ChangedByAgent);
    }

    [Fact]
    public void Unsubscribe_blocks_the_contact_permanently()
    {
        var contact = NewContact(LifecycleStatus.InSequence); contact.WhatsappOptIn = true;
        ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Inbound, InteractionOutcome.UnsubscribeRequest), User, Now);
        Assert.Equal(LifecycleStatus.DoNotContact, contact.LifecycleStatus);
        Assert.Equal(ConsentStatus.OptedOut, contact.ConsentStatus);
        Assert.False(contact.WhatsappOptIn);
        Assert.True(ContactRules.IsBlocked(contact));
    }

    [Fact]
    public void Bounce_marks_email_invalid()
    {
        var contact = NewContact(LifecycleStatus.InSequence);
        ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Outbound, InteractionOutcome.Bounced), User, Now);
        Assert.Equal(EmailStatus.Invalid, contact.EmailStatus);
        Assert.Equal(LifecycleStatus.Discarded, contact.LifecycleStatus);
    }

    [Fact]
    public void Meeting_booked_asks_for_an_opportunity()
    {
        var contact = NewContact(LifecycleStatus.Contacted);
        Assert.True(ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Inbound, InteractionOutcome.MeetingBooked), User, Now));
        Assert.False(ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Inbound, InteractionOutcome.RepliedPositive), User, Now));
    }

    // Cadencia y elegibilidad

    [Fact]
    public void Five_attempts_without_reply_makes_contact_unresponsive()
    {
        var contact = NewContact(LifecycleStatus.InSequence);
        for (var i = 0; i < 4; i++) ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Outbound, InteractionOutcome.Sent, Now.AddDays(i)), User, Now);
        var cadence = new CadencePolicy();
        Assert.False(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now.AddDays(4)));
        ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Outbound, InteractionOutcome.Sent, Now.AddDays(4)), User, Now);
        Assert.True(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now.AddDays(4)));
        ContactRules.MarkUnresponsive(contact, cadence, Now.AddDays(4));
        Assert.Equal(LifecycleStatus.Unresponsive, contact.LifecycleStatus);
        Assert.False(ContactRules.IsEligibleForSequence(contact, cadence));
    }

    [Fact]
    public void Window_without_reply_makes_contact_unresponsive_and_reply_prevents_it()
    {
        var cadence = new CadencePolicy();
        var silent = NewContact(LifecycleStatus.Contacted); silent.AttemptsCount = 2; silent.FirstContactAt = Now.AddDays(-15);
        Assert.True(ContactRules.ShouldBecomeUnresponsive(silent, cadence, Now));
        var replied = NewContact(LifecycleStatus.Contacted); replied.AttemptsCount = 5; replied.FirstContactAt = Now.AddDays(-15); replied.LastReplyAt = Now.AddDays(-2);
        Assert.False(ContactRules.ShouldBecomeUnresponsive(replied, cadence, Now));
    }

    private static Sequence FourSteps()
    {
        var sequence = new Sequence { Id = Guid.NewGuid(), Name = "Prueba" };
        foreach (var (order, day) in new[] { (1, 1), (2, 3), (3, 7), (4, 14) })
            sequence.Steps.Add(new SequenceStep { Id = Guid.NewGuid(), SequenceId = sequence.Id, StepOrder = order, DayOffset = day });
        return sequence;
    }

    [Fact]
    public void Max_attempts_does_not_mark_unresponsive_while_sequence_has_pending_steps()
    {
        var cadence = new CadencePolicy();
        var sequence = FourSteps();
        var contact = NewContact(LifecycleStatus.InSequence);
        contact.SequenceId = sequence.Id; contact.Sequence = sequence; contact.SequenceStep = 3;
        contact.AttemptsCount = 5; contact.FirstContactAt = Now.AddDays(-3);
        Assert.False(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now));
        contact.SequenceStep = 4;
        Assert.True(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now));
    }

    [Fact]
    public void Window_elapsed_marks_unresponsive_only_when_sequence_is_finished()
    {
        var cadence = new CadencePolicy();
        var sequence = FourSteps();
        var contact = NewContact(LifecycleStatus.InSequence);
        contact.SequenceId = sequence.Id; contact.Sequence = sequence; contact.SequenceStep = 2;
        contact.AttemptsCount = 2; contact.FirstContactAt = Now.AddDays(-15);
        Assert.False(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now));
        contact.SequenceStep = 4;
        Assert.True(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now));
        // Sin la secuencia cargada se asume que quedan pasos: nunca se marca por error.
        contact.Sequence = null;
        Assert.False(ContactRules.ShouldBecomeUnresponsive(contact, cadence, Now));
    }

    [Fact]
    public void Whatsapp_requires_number_opt_in_and_not_blocked()
    {
        var contact = NewContact(); contact.Phone = "+573107700619"; contact.HasWhatsapp = true;
        Assert.False(ContactRules.IsEligibleForWhatsapp(contact));
        contact.WhatsappOptIn = true;
        Assert.True(ContactRules.IsEligibleForWhatsapp(contact));
        contact.ConsentStatus = ConsentStatus.OptedOut;
        Assert.False(ContactRules.IsEligibleForWhatsapp(contact));
    }

    // Próximo paso

    [Fact]
    public void Default_next_step_skips_weekend_in_Bogota()
    {
        var next = ContactRules.DefaultNextStep(Now); // viernes -> martes 9:00 Bogotá
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.FromHours(-5)), next);
    }

    [Fact]
    public void Overdue_only_applies_to_active_contacts()
    {
        var active = NewContact(LifecycleStatus.Contacted); active.NextStepAt = Now.AddHours(-1);
        Assert.True(ContactRules.IsOverdue(active, Now));
        var customer = NewContact(LifecycleStatus.Customer); customer.NextStepAt = Now.AddHours(-1);
        Assert.False(ContactRules.IsOverdue(customer, Now));
    }

    // Lead score

    [Fact]
    public void Lead_score_adds_icp_fit_and_interest()
    {
        var scoring = new LeadScoringService(new LeadScoreWeights());
        var company = new Company { Industry = Industry.Tourism, SizeRange = CompanySizeRange.From201To1000, IcpFit = IcpFit.A };
        var contact = NewContact(); contact.Seniority = Seniority.Director; contact.DecisionRole = DecisionRole.DecisionMaker; contact.Department = Department.Marketing;
        var cold = scoring.Calculate(contact, company, new LeadInterest(false, false, false));
        Assert.Equal(15 + 15 + 15 + 15 + 15 + 10 + 5, cold);
        Assert.Equal(100, scoring.Calculate(contact, company, new LeadInterest(true, true, true)));
    }

    [Fact]
    public void Lead_score_uses_configured_weights_and_is_zero_when_blocked()
    {
        var scoring = new LeadScoreWeights { ValidEmail = 0, Replied = 50, Seniority = new(), DecisionRole = new(), Department = new() };
        var contact = NewContact();
        Assert.Equal(50, new LeadScoringService(scoring).Calculate(contact, null, new LeadInterest(true, false, false)));
        contact.LifecycleStatus = LifecycleStatus.DoNotContact;
        Assert.Equal(0, new LeadScoringService(scoring).Calculate(contact, null, new LeadInterest(true, false, false)));
    }

    // Base legal para secuencias de correo

    [Fact]
    public void Sequences_require_marketing_consent_or_legitimate_interest()
    {
        var cadence = new CadencePolicy();
        var contact = NewContact();
        contact.ConsentStatus = ConsentStatus.OptedIn; // autorizó atender su solicitud, no correos comerciales
        Assert.False(ContactRules.IsEligibleForSequence(contact, cadence));

        contact.MarketingConsent = true;
        Assert.True(ContactRules.IsEligibleForSequence(contact, cadence));

        contact.MarketingConsent = false; contact.ConsentStatus = ConsentStatus.LegitimateInterest;
        Assert.True(ContactRules.IsEligibleForSequence(contact, cadence));

        contact.ConsentStatus = ConsentStatus.OptedOut; contact.MarketingConsent = true;
        Assert.False(ContactRules.IsEligibleForSequence(contact, cadence));
    }

    [Fact]
    public void Unsubscribe_clears_marketing_consent()
    {
        var contact = NewContact(LifecycleStatus.Contacted);
        contact.MarketingConsent = true; contact.MarketingConsentAt = Now;
        ContactRules.ApplyInteraction(contact, Touch(InteractionDirection.Inbound, InteractionOutcome.UnsubscribeRequest), User, Now);
        Assert.False(contact.MarketingConsent);
        Assert.Null(contact.MarketingConsentAt);
        Assert.False(ContactRules.HasMarketingBasis(contact));
    }
}
