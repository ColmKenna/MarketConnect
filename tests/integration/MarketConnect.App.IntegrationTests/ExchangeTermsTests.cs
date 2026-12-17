using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Messages, proposals and agreed terms, against the real provider for the locks and the one-pending index.
// Uses the request site's database, so the suite starts no extra SQL Server container. Every test seeds its own Members.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062")]
public sealed class ExchangeTermsTests(RequestSite site)
{
    private readonly ProfileDatabase database = site.Database;
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // 11:00 UTC on 16 Dec 2026 is 16 Dec in Ireland. Requests ask for 20 to 21 Dec.
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateOnly Dec20 = new(2026, 12, 20);
    private static readonly DateOnly Dec21 = new(2026, 12, 21);
    private static readonly DateOnly Dec23 = new(2026, 12, 23);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private static readonly TermsInput Eggs = new(Dec20, Dec21, null, "a dozen eggs");

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Eoin, Guid ExchangeId);

    // Dara accepts Niamh's request, so the exchange opens the way it does in the app.
    private async Task<Seeded> OpenExchangeAsync(MarketConnectDbContext db, OfferKind kind = OfferKind.Item)
    {
        SharingProfile Member(string name) =>
            new() { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var eoin = Member("Eoin");
        var listing = kind == OfferKind.Item
            ? new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = kind, Title = "Ladder",
                Description = "Aluminium extension ladder", PickupId = Maynooth.Id }
            : new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = kind, Title = "Potatoes",
                Description = "Early potatoes", PickupId = Maynooth.Id, Quantity = 5, Unit = "kg",
                SpoilBy = Today.AddDays(30) };
        db.Profiles.AddRange(dara, niamh, eoin);
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var requests = new RequestWorkflow(db, clock);
        var submitted = await requests.SubmitAsync(niamh.Id, listing.Id, listing.Version,
            new RequestInput("Clearing gutters on a bungalow", Dec20, kind == OfferKind.Item ? Dec21 : null, 7));
        Assert.Equal(SubmitOutcome.Created, submitted.Outcome);
        var version = await db.ListingRequests.Where(r => r.Id == submitted.RequestId).Select(r => r.Version).SingleAsync();
        var accepted = await requests.AcceptAsync(dara.Id, submitted.RequestId!.Value, version);
        Assert.Equal(RequestActionOutcome.Done, accepted.Outcome);
        return new Seeded(dara, niamh, eoin, accepted.ExchangeId!.Value);
    }

    private ExchangeWorkflow Exchanges(MarketConnectDbContext db) => new(db, clock);

    [Theory]
    [InlineData("kg", "0.0001")]
    [InlineData("litres", "1.2345")]
    [InlineData("bunches", "1.5")]
    [InlineData("individual items", "1.5")]
    [InlineData("kg", "1000000000")]
    public void RejectsUnrepresentableProduceQuantities(string unit, string value)
    {
        var amount = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var terms = new TermsInput(Dec20, null, amount, null);
        Assert.Single(ExchangeWorkflow.ValidateTerms(terms, OfferKind.Produce, null, unit, Today, null));
        Assert.Single(ExchangeWorkflow.ValidateTerms(terms, OfferKind.Produce, 5, unit, Today, null));
        Assert.Empty(ExchangeWorkflow.ValidateTerms(terms with { Quantity = 1 }, OfferKind.Produce, 5, unit, Today, null));
    }

    [Theory]
    [InlineData(ListingModerationStatus.ModerationRemoved)]
    [InlineData(ListingModerationStatus.SoftRemoved)]
    [InlineData(ListingModerationStatus.None)]
    public async Task UnavailableListingBlocksAllActionsBeforeSweep(ListingModerationStatus status)
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var id = s.ExchangeId;
        var flow = Exchanges(db);
        await ProposeAsync(db, s.Niamh, id, Eggs);
        var proposal = Assert.Single(await ProposalsAsync(db, id));
        var exchange = await ExchangeAsync(db, id);
        await db.Listings.Where(l => l.Id == exchange.ListingId).ExecuteUpdateAsync(set => set
            .SetProperty(l => l.ModerationStatus, status)
            .SetProperty(l => l.SuspensionHidden, status == ListingModerationStatus.None));

        const ExchangeActionOutcome refused = ExchangeActionOutcome.NoLongerActive;
        Assert.Equal(refused, (await flow.SendMessageAsync(s.Dara.Id, id, "Hello")).Outcome);
        Assert.Equal(refused, (await flow.ProposeAsync(s.Dara.Id, id, exchange.Version, Eggs)).Outcome);
        Assert.Equal(refused, (await flow.RespondAsync(s.Dara.Id, proposal.Id, true)).Outcome);
        Assert.Equal(refused, (await flow.WithdrawAsync(s.Niamh.Id, proposal.Id)).Outcome);
        Assert.Equal(refused, (await flow.EndAsync(s.Niamh.Id, id, exchange.Version, null, null)).Outcome);
        Assert.Equal(ExchangeActionOutcome.NotFound, (await flow.SendMessageAsync(s.Eoin.Id, id, "")).Outcome);
        await flow.SweepAsync();
        Assert.Equal(ExchangeActionOutcome.Ended, (await flow.SendMessageAsync(s.Dara.Id, id, "")).Outcome);
    }

    private static Task<Exchange> ExchangeAsync(MarketConnectDbContext db, Guid id) =>
        db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == id);

    private static Task<List<TermsProposal>> ProposalsAsync(MarketConnectDbContext db, Guid exchangeId) =>
        db.TermsProposals.AsNoTracking().Where(p => p.ExchangeId == exchangeId).OrderBy(p => p.CreatedAt).ToListAsync();

    // Alerts about terms: not the acceptance alerts every test starts with, and not message alerts.
    private static Task<List<ActivityEntry>> TermsAlertsAsync(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.OwnerId == owner && a.Target == ActivityTarget.Exchange &&
                        !a.Summary!.Contains("request for") && !a.Summary.StartsWith(ExchangeWorkflow.MessageAlertPrefix))
            .OrderBy(a => a.Id).ToListAsync();

    private async Task<ExchangeActionResult> ProposeAsync(MarketConnectDbContext db, SharingProfile by, Guid exchangeId,
        TermsInput terms)
    {
        var version = (await ExchangeAsync(db, exchangeId)).Version;
        return await Exchanges(db).ProposeAsync(by.Id, exchangeId, version, terms);
    }

    private async Task<TermsProposal> ProposedAsync(MarketConnectDbContext db, SharingProfile by, Guid exchangeId,
        TermsInput terms)
    {
        Assert.Equal(ExchangeActionOutcome.Done, (await ProposeAsync(db, by, exchangeId, terms)).Outcome);
        // A new proposal is the only pending one. The clock moves on so later proposals sort after it.
        var proposed = await db.TermsProposals.AsNoTracking()
            .SingleAsync(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending);
        clock.Advance(TimeSpan.FromMinutes(1));
        return proposed;
    }

    private static Task<List<ActivityEntry>> MessageAlertsAsync(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.OwnerId == owner && a.Summary!.StartsWith(ExchangeWorkflow.MessageAlertPrefix))
            .OrderBy(a => a.Id).ToListAsync();

    [Fact, Trait("AC", "AC-2")]
    public async Task MessageStoredAndCounterpartyAlertedOncePerExchange()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var exchanges = Exchanges(db);
        var version = (await ExchangeAsync(db, s.ExchangeId)).Version;

        Assert.Equal(ExchangeActionOutcome.Done, (await exchanges.SendMessageAsync(s.Niamh.Id, s.ExchangeId, "  Is 10am ok?  ")).Outcome);
        clock.Advance(TimeSpan.FromMinutes(5));
        await exchanges.SendMessageAsync(s.Niamh.Id, s.ExchangeId, "Call me on 087 123 4567 or niamh@example.ie");

        var messages = await db.ExchangeMessages.AsNoTracking().Where(m => m.ExchangeId == s.ExchangeId)
            .OrderBy(m => m.SentAt).ToListAsync();
        Assert.Equal(["Is 10am ok?", "Call me on 087 123 4567 or niamh@example.ie"], messages.Select(m => m.Body));
        Assert.All(messages, m => Assert.Equal(s.Niamh.Id, m.AuthorId));
        var alert = Assert.Single(await MessageAlertsAsync(db, s.Dara.Id));
        Assert.Equal("New messages from Niamh", alert.Summary);
        Assert.Equal(clock.GetUtcNow(), alert.At);
        Assert.False(alert.Seen);
        Assert.Empty(await MessageAlertsAsync(db, s.Niamh.Id));
        // Messages leave the exchange version alone, so an open proposal form stays current.
        Assert.Equal(version, (await ExchangeAsync(db, s.ExchangeId)).Version);

        await db.Set<ActivityEntry>().Where(a => a.Id == alert.Id).ExecuteUpdateAsync(set => set.SetProperty(a => a.Seen, true));
        await exchanges.SendMessageAsync(s.Niamh.Id, s.ExchangeId, "Any news?");
        await exchanges.SendMessageAsync(s.Dara.Id, s.ExchangeId, "Yes, 10am is fine");

        var daras = await MessageAlertsAsync(db, s.Dara.Id);
        Assert.Equal([true, false], daras.Select(a => a.Seen));
        Assert.Equal("New messages from Dara", Assert.Single(await MessageAlertsAsync(db, s.Niamh.Id)).Summary);
    }

    [Theory, Trait("AC", "AC-2")]
    [InlineData("", "Write a message.")]
    [InlineData("   ", "Write a message.")]
    [InlineData("2001", "Keep your message to 2,000 characters or fewer.")]
    public async Task MessageLengthEnforced(string body, string error)
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var exchanges = Exchanges(db);

        var result = await exchanges.SendMessageAsync(s.Niamh.Id, s.ExchangeId, body == "2001" ? new string('a', 2001) : body);

        Assert.Equal(ExchangeActionOutcome.Invalid, result.Outcome);
        Assert.Equal([error], result.Errors);
        Assert.False(await db.ExchangeMessages.AnyAsync(m => m.ExchangeId == s.ExchangeId));
        Assert.Empty(await MessageAlertsAsync(db, s.Dara.Id));
        Assert.Equal(ExchangeActionOutcome.Done,
            (await exchanges.SendMessageAsync(s.Niamh.Id, s.ExchangeId, new string('a', 2000))).Outcome);
    }

    [Theory, Trait("AC", "AC-3")]
    [InlineData("item without return by", null)]
    [InlineData("return by before handover", "The return-by date must be on or after the handover date.")]
    [InlineData("handover in the past", "Choose today or a later handover date.")]
    [InlineData("handover after 90 days", "Choose a handover date within the next 90 days.")]
    [InlineData("handover on day 90", "")]
    [InlineData("produce quantity 0", "Enter a quantity more than 0 and no more than 5 kg.")]
    [InlineData("produce quantity above listed", "Enter a quantity more than 0 and no more than 5 kg.")]
    [InlineData("produce quantity equal to listed", "")]
    [InlineData("in return over 200", "Keep what you offer in return to 200 characters or fewer.")]
    public async Task ProposalValidation(string terms, string? error)
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db, terms.StartsWith("produce") ? OfferKind.Produce : OfferKind.Item);
        var input = terms switch
        {
            "item without return by" => Eggs with { ReturnBy = null },
            "return by before handover" => Eggs with { ReturnBy = new DateOnly(2026, 12, 19) },
            "handover in the past" => Eggs with { HandoverOn = new DateOnly(2026, 12, 15) },
            "handover after 90 days" => Eggs with { HandoverOn = new DateOnly(2027, 3, 17), ReturnBy = new DateOnly(2027, 3, 18) },
            "handover on day 90" => Eggs with { HandoverOn = new DateOnly(2027, 3, 16), ReturnBy = new DateOnly(2027, 3, 18) },
            "produce quantity 0" => new TermsInput(Dec20, null, 0, null),
            "produce quantity above listed" => new TermsInput(Dec20, null, 5.5m, null),
            "produce quantity equal to listed" => new TermsInput(Dec20, null, 5, null),
            _ => Eggs with { InReturn = new string('a', 201) }
        };
        error ??= "Choose a return-by date.";

        var result = await ProposeAsync(db, s.Niamh, s.ExchangeId, input);

        if (error == "")
        {
            Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
            return;
        }
        Assert.Equal(ExchangeActionOutcome.Invalid, result.Outcome);
        Assert.Equal([error], result.Errors);
        Assert.Empty(await ProposalsAsync(db, s.ExchangeId));
        Assert.Empty(await TermsAlertsAsync(db, s.Dara.Id));
    }

    [Fact]
    public void Should_KeepAnAgreedPastHandover_When_OnlyTheReturnChanges()
    {
        var revised = Eggs with { ReturnBy = Dec23 };
        Assert.Empty(ExchangeWorkflow.ValidateTerms(revised, OfferKind.Item, null, null, Dec21, Dec20));

        var changed = ExchangeWorkflow.ValidateTerms(revised, OfferKind.Item, null, null, Dec21, Today);
        Assert.Equal("Choose today or a later handover date.", Assert.Single(changed));
    }

    [Fact]
    public void Should_AcceptInclusiveLimitsAndListErrorsInFieldOrder_When_ValidatingItemTerms()
    {
        string padded = "  " + new string('a', 200) + "  ";
        var sameDay = new TermsInput(Today, Today, null, padded);
        Assert.Empty(ExchangeWorkflow.ValidateTerms(sameDay, OfferKind.Item, null, null, Today, null));

        DateOnly farAgreed = Today.AddDays(120);
        var keptFar = new TermsInput(farAgreed, farAgreed, null, null);
        Assert.Empty(ExchangeWorkflow.ValidateTerms(keptFar, OfferKind.Item, null, null, Today, farAgreed));

        var blank = new TermsInput(null, null, null, new string('a', 201));
        Assert.Equal(
            ["Choose a handover date.", "Choose a return-by date.",
                "Keep what you offer in return to 200 characters or fewer."],
            ExchangeWorkflow.ValidateTerms(blank, OfferKind.Item, null, null, Today, null));
    }

    [Fact, Trait("AC", "AC-3")]
    public void ProduceWithoutListedQuantityTakesBlankOrPositiveQuantity()
    {
        IReadOnlyList<string> Errors(decimal? quantity) => ExchangeWorkflow.ValidateTerms(
            new TermsInput(Dec20, null, quantity, null), OfferKind.Produce, listedQuantity: null, unit: null, Today, null);

        Assert.Empty(Errors(null));
        Assert.Empty(Errors(12));
        Assert.Equal(["Enter a quantity more than 0, or leave it blank."], Errors(0));
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task CounterProposalReplacesPending()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);

        var first = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        clock.Advance(TimeSpan.FromMinutes(1));
        var counter = await ProposedAsync(db, s.Dara, s.ExchangeId, Eggs with { ReturnBy = new DateOnly(2026, 12, 22) });

        var proposals = await ProposalsAsync(db, s.ExchangeId);
        Assert.Equal([ProposalState.Replaced, ProposalState.Pending], proposals.Select(p => p.State));
        Assert.Equal([first.Id, counter.Id], proposals.Select(p => p.Id));
        Assert.All(proposals, p => Assert.False(p.IsChange));
        Assert.Equal(ExchangeState.Negotiating, (await ExchangeAsync(db, s.ExchangeId)).State);
        Assert.Equal("Niamh proposed terms for “Ladder”", Assert.Single(await TermsAlertsAsync(db, s.Dara.Id)).Summary);
        Assert.Equal("Dara proposed terms for “Ladder”", Assert.Single(await TermsAlertsAsync(db, s.Niamh.Id)).Summary);
    }

    [Fact, Trait("AC", "AC-3")]
    public async Task AcceptingProposalRecordsAgreedTerms()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var proposal = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        clock.Advance(TimeSpan.FromMinutes(10));

        var result = await Exchanges(db).RespondAsync(s.Dara.Id, proposal.Id, accept: true);

        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        var exchange = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal(ExchangeState.Agreed, exchange.State);
        Assert.Equal(proposal.Id, exchange.AgreedProposalId);
        Assert.Equal(clock.GetUtcNow(), exchange.AgreedAt);
        var agreed = Assert.Single(await ProposalsAsync(db, s.ExchangeId));
        Assert.Equal((ProposalState.Accepted, Dec20, (DateOnly?)Dec21, "a dozen eggs"),
            (agreed.State, agreed.HandoverOn, agreed.ReturnBy, agreed.InReturn));
        Assert.Equal("Dara agreed the terms for “Ladder”", Assert.Single(await TermsAlertsAsync(db, s.Niamh.Id)).Summary);
        var listingId = exchange.ListingId;
        Assert.Equal(new ListingHold(Dec21), await Exchanges(db).HoldAsync(listingId));
    }

    [Fact, Trait("AC", "AC-4")]
    public async Task ChangeToAgreedTermsPendingUntilAccepted()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var original = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        await Exchanges(db).RespondAsync(s.Dara.Id, original.Id, accept: true);
        var listingId = (await ExchangeAsync(db, s.ExchangeId)).ListingId;
        // After the handover the agreed handover date is in the past, and a change may still keep it.
        clock.SetUtcNow(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero));
        Assert.Equal(["Choose today or a later handover date."],
            (await ProposeAsync(db, s.Dara, s.ExchangeId, Eggs with { HandoverOn = new DateOnly(2026, 12, 19) })).Errors);

        var change = await ProposedAsync(db, s.Dara, s.ExchangeId, Eggs with { ReturnBy = Dec23 });

        Assert.True(change.IsChange);
        var pending = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal((ExchangeState.Agreed, (Guid?)original.Id), (pending.State, pending.AgreedProposalId));
        Assert.Equal(new ListingHold(Dec21), await Exchanges(db).HoldAsync(listingId));
        Assert.Equal("Dara proposed a change to the terms for “Ladder”",
            (await TermsAlertsAsync(db, s.Niamh.Id)).Last().Summary);

        Assert.Equal(ExchangeActionOutcome.Done, (await Exchanges(db).RespondAsync(s.Niamh.Id, change.Id, accept: true)).Outcome);

        var changed = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal((ExchangeState.Agreed, (Guid?)change.Id), (changed.State, changed.AgreedProposalId));
        Assert.Equal(new ListingHold(Dec23), await Exchanges(db).HoldAsync(listingId));
        Assert.Equal([ProposalState.Accepted, ProposalState.Accepted], (await ProposalsAsync(db, s.ExchangeId)).Select(p => p.State));
        Assert.Equal("Niamh accepted your change to the terms for “Ladder”", (await TermsAlertsAsync(db, s.Dara.Id)).Last().Summary);
    }

    [Theory, Trait("AC", "AC-4")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeclinedOrWithdrawnChangeLeavesAgreedTerms(bool declined)
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var original = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        await Exchanges(db).RespondAsync(s.Dara.Id, original.Id, accept: true);
        var change = await ProposedAsync(db, s.Dara, s.ExchangeId, Eggs with { ReturnBy = Dec23 });
        var alertsBefore = (await TermsAlertsAsync(db, s.Dara.Id)).Count;

        var result = declined
            ? await Exchanges(db).RespondAsync(s.Niamh.Id, change.Id, accept: false)
            : await Exchanges(db).WithdrawAsync(s.Dara.Id, change.Id);

        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        var exchange = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal((ExchangeState.Agreed, (Guid?)original.Id), (exchange.State, exchange.AgreedProposalId));
        Assert.Equal(new ListingHold(Dec21), await Exchanges(db).HoldAsync(exchange.ListingId));
        Assert.Equal(declined ? ProposalState.Declined : ProposalState.Withdrawn,
            (await ProposalsAsync(db, s.ExchangeId)).Single(p => p.Id == change.Id).State);
        var alerts = await TermsAlertsAsync(db, s.Dara.Id);
        if (declined)
            Assert.Equal("Niamh declined your proposed change to the terms for “Ladder”", alerts.Last().Summary);
        else
            Assert.Equal(alertsBefore, alerts.Count);
    }

    [Theory, Trait("AC", "AC-11")]
    [InlineData("replaced")]
    [InlineData("withdrawn")]
    public async Task ReplacedProposalCannotBeAccepted(string how)
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var first = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        if (how == "replaced") await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs with { InReturn = "two dozen eggs" });
        else await Exchanges(db).WithdrawAsync(s.Niamh.Id, first.Id);

        var result = await Exchanges(db).RespondAsync(s.Dara.Id, first.Id, accept: true);

        Assert.Equal(ExchangeActionOutcome.Replaced, result.Outcome);
        var exchange = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal((ExchangeState.Negotiating, (Guid?)null), (exchange.State, exchange.AgreedProposalId));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ProposerCannotRespondToOwnProposal()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var proposal = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        var exchanges = Exchanges(db);

        Assert.Equal(ExchangeActionOutcome.NotFound, (await exchanges.RespondAsync(s.Niamh.Id, proposal.Id, accept: true)).Outcome);
        Assert.Equal(ExchangeActionOutcome.NotFound, (await exchanges.RespondAsync(s.Niamh.Id, proposal.Id, accept: false)).Outcome);
        Assert.Equal(ExchangeActionOutcome.NotFound, (await exchanges.WithdrawAsync(s.Dara.Id, proposal.Id)).Outcome);

        Assert.Equal(ProposalState.Pending, Assert.Single(await ProposalsAsync(db, s.ExchangeId)).State);
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ConcurrentAcceptAndCounterResolveToOne()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var first = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        var version = (await ExchangeAsync(db, s.ExchangeId)).Version;
        await using var a = database.Open();
        await using var b = database.Open();

        var results = await Task.WhenAll(
            Exchanges(a).RespondAsync(s.Dara.Id, first.Id, accept: true),
            Exchanges(b).ProposeAsync(s.Niamh.Id, s.ExchangeId, version, Eggs with { InReturn = "two dozen eggs" }));

        var (accept, counter) = (results[0].Outcome, results[1].Outcome);
        var exchange = await ExchangeAsync(db, s.ExchangeId);
        var proposals = await ProposalsAsync(db, s.ExchangeId);
        if (accept == ExchangeActionOutcome.Done)
        {
            Assert.Equal(ExchangeActionOutcome.Changed, counter);
            Assert.Equal((ExchangeState.Agreed, (Guid?)first.Id), (exchange.State, exchange.AgreedProposalId));
            Assert.Equal([ProposalState.Accepted], proposals.Select(p => p.State));
        }
        else
        {
            Assert.Equal((ExchangeActionOutcome.Replaced, ExchangeActionOutcome.Done), (accept, counter));
            Assert.Equal((ExchangeState.Negotiating, (Guid?)null), (exchange.State, exchange.AgreedProposalId));
            Assert.Equal([ProposalState.Replaced, ProposalState.Pending], proposals.Select(p => p.State));
        }
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task EndedExchangeRefusesActions()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var proposal = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        var version = (await ExchangeAsync(db, s.ExchangeId)).Version;
        await db.Exchanges.Where(e => e.Id == s.ExchangeId).ExecuteUpdateAsync(set => set
            .SetProperty(e => e.State, ExchangeState.Abandoned).SetProperty(e => e.EndedAt, clock.GetUtcNow()));
        var exchanges = Exchanges(db);

        var outcomes = new[]
        {
            (await exchanges.SendMessageAsync(s.Dara.Id, s.ExchangeId, "Still on?")).Outcome,
            (await exchanges.ProposeAsync(s.Dara.Id, s.ExchangeId, version, Eggs)).Outcome,
            (await exchanges.RespondAsync(s.Dara.Id, proposal.Id, accept: true)).Outcome,
            (await exchanges.WithdrawAsync(s.Niamh.Id, proposal.Id)).Outcome
        };

        Assert.All(outcomes, o => Assert.Equal(ExchangeActionOutcome.Ended, o));
        Assert.False(await db.ExchangeMessages.AnyAsync(m => m.ExchangeId == s.ExchangeId));
        Assert.Equal(ProposalState.Pending, Assert.Single(await ProposalsAsync(db, s.ExchangeId)).State);
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task NonPartyAndSuspendedPartyRefused()
    {
        await using var db = database.Open();
        var s = await OpenExchangeAsync(db);
        var proposal = await ProposedAsync(db, s.Niamh, s.ExchangeId, Eggs);
        var version = (await ExchangeAsync(db, s.ExchangeId)).Version;
        var exchanges = Exchanges(db);

        Assert.All(new[]
        {
            (await exchanges.SendMessageAsync(s.Eoin.Id, s.ExchangeId, "Hello")).Outcome,
            (await exchanges.ProposeAsync(s.Eoin.Id, s.ExchangeId, version, Eggs)).Outcome,
            (await exchanges.RespondAsync(s.Eoin.Id, proposal.Id, accept: true)).Outcome,
            (await exchanges.WithdrawAsync(s.Eoin.Id, proposal.Id)).Outcome,
            (await exchanges.RespondAsync(s.Dara.Id, Guid.NewGuid(), accept: true)).Outcome
        }, o => Assert.Equal(ExchangeActionOutcome.NotFound, o));
        Assert.Null(await exchanges.LoadForPartyAsync(s.Eoin.Id, s.ExchangeId));

        await db.Profiles.Where(p => p.Id == s.Niamh.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));

        Assert.All(new[]
        {
            (await exchanges.SendMessageAsync(s.Dara.Id, s.ExchangeId, "Hello")).Outcome,
            (await exchanges.RespondAsync(s.Dara.Id, proposal.Id, accept: true)).Outcome,
            (await exchanges.WithdrawAsync(s.Niamh.Id, proposal.Id)).Outcome
        }, o => Assert.Equal(ExchangeActionOutcome.NoLongerActive, o));
        Assert.Equal(ProposalState.Pending, Assert.Single(await ProposalsAsync(db, s.ExchangeId)).State);
        Assert.False(await db.ExchangeMessages.AnyAsync(m => m.ExchangeId == s.ExchangeId));
    }
}
