using System.Data.Common;
using System.Globalization;
using System.Net;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using ExchangeDetailsModel = MarketConnect.App.Pages.Exchanges.DetailsModel;
using ExchangeAction = MarketConnect.App.Pages.Exchanges.ExchangeAction;

namespace MarketConnect.App.Tests;

// The exchange page's conversation, terms panel and actions (T-2).
public sealed partial class ExchangePageTests
{
    private sealed record Negotiation(SharingProfile Dara, SharingProfile Niamh, SharingProfile Eoin, Guid ExchangeId,
        DateOnly From, DateOnly Until);

    // Dara accepts Niamh's request for 4 to 5 days from now, through the same workflows the pages use.
    private async Task<Negotiation> NegotiationAsync(OfferKind kind = OfferKind.Item)
    {
        await using var db = site.Database.Open();
        var today = ListingVisibility.Today(Clock);
        SharingProfile Member(string name) =>
            new() { Issuer = site.Issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var eoin = Member("Eoin");
        var listing = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = kind,
            Title = kind == OfferKind.Item ? "Ladder" : "Potatoes", Description = "Shared with neighbours",
            PickupId = Maynooth.Id };
        if (kind == OfferKind.Produce) (listing.Quantity, listing.Unit, listing.SpoilBy) = (5, "kg", today.AddDays(30));
        db.Profiles.AddRange(dara, niamh, eoin);
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        var requests = new RequestWorkflow(db, Clock);
        var (from, until) = (today.AddDays(4), today.AddDays(5));
        var submitted = await requests.SubmitAsync(niamh.Id, listing.Id, listing.Version,
            new RequestInput("Clearing gutters on a bungalow", from, kind == OfferKind.Item ? until : null, 7));
        var version = await db.ListingRequests.Where(r => r.Id == submitted.RequestId).Select(r => r.Version).SingleAsync();
        var accepted = await requests.AcceptAsync(dara.Id, submitted.RequestId!.Value, version);
        return new Negotiation(dara, niamh, eoin, accepted.ExchangeId!.Value, from, until);
    }

    private ExchangeWorkflow Exchanges(MarketConnectDbContext db) => new(db, Clock);

    private async Task<TermsProposal> ProposeAsync(Negotiation n, SharingProfile by, TermsInput terms)
    {
        await using var db = site.Database.Open();
        var version = await db.Exchanges.Where(e => e.Id == n.ExchangeId).Select(e => e.Version).SingleAsync();
        Assert.Equal(ExchangeActionOutcome.Done, (await Exchanges(db).ProposeAsync(by.Id, n.ExchangeId, version, terms)).Outcome);
        return await db.TermsProposals.AsNoTracking()
            .SingleAsync(p => p.ExchangeId == n.ExchangeId && p.State == ProposalState.Pending);
    }

    private async Task AgreeAsync(Negotiation n, TermsInput terms)
    {
        var proposal = await ProposeAsync(n, n.Niamh, terms);
        await using var db = site.Database.Open();
        Assert.Equal(ExchangeActionOutcome.Done, (await Exchanges(db).RespondAsync(n.Dara.Id, proposal.Id, accept: true)).Outcome);
    }

    // The page as text, with entities decoded, so assertions can use "·" and "→".
    private static async Task<string> PageAsync(HttpClient client, string path) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(path));

    private static Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string tokenPage,
        params (string Name, string Value)[] fields) =>
        client.PostAsync(path, new FormUrlEncodedContent(
            [new("__RequestVerificationToken", AntiforgeryToken().Match(tokenPage).Groups[1].Value),
             .. fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value))]));

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Short(DateOnly date) => date.ToString("d MMM", CultureInfo.InvariantCulture);

    // The section of the page between two markers, so an assertion can't match text elsewhere on the page.
    private static string Between(string html, string start, string end)
    {
        var from = html.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"'{start}' not found");
        var to = html.IndexOf(end, from, StringComparison.Ordinal);
        return to < 0 ? html[from..] : html[from..to];
    }

    private static string TermsPanel(string html) => Between(html, "<section id=\"terms\"", "</section>");

    [Fact, Trait("AC", "AC-2")]
    public async Task ConversationRendersOrderedWithAuthorAndTime()
    {
        var n = await NegotiationAsync();
        using var niamh = site.Client(n.Niamh.Subject);
        using var dara = site.Client(n.Dara.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        Assert.Contains("No messages yet. Messages are only seen by you and Dara.", await PageAsync(niamh, path));

        var sent = await PostFormAsync(niamh, $"{path}?handler=Message", await niamh.GetStringAsync(path), ("Body", "Is 10am ok?"));
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
        Assert.Equal($"{path}#latest", sent.Headers.Location!.OriginalString);
        await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        await PostFormAsync(dara, $"{path}?handler=Message", await dara.GetStringAsync(path), ("Body", "Yes, see you then"));

        var conversation = Between(await PageAsync(dara, path), "<h2 id=\"conversation-heading\"", "</ol>");
        var lines = new[]
        {
            "<strong>Niamh</strong>", "Is 10am ok?",
            $"<em>Niamh proposed terms: Handover on {RequestDisplay.Date(n.From)} · Return by {RequestDisplay.Date(n.Until)} · Nothing in return</em>",
            "<strong>Dara</strong>", "Yes, see you then"
        };
        var positions = lines.Select(l => conversation.IndexOf(l, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
        Assert.Contains("<li id=\"latest\">", conversation);
        Assert.Equal(3, conversation.Split("<time datetime=").Length - 1);
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task ContactDetailsAllowedInMessages()
    {
        var n = await NegotiationAsync();
        using var niamh = site.Client(n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";

        await PostFormAsync(niamh, $"{path}?handler=Message", await niamh.GetStringAsync(path),
            ("Body", "Call me on 087 123 4567 or email niamh@example.ie <b>today</b>"));

        using var dara = site.Client(n.Dara.Subject);
        var html = await dara.GetStringAsync(path);
        Assert.Contains("Call me on 087 123 4567 or email niamh@example.ie &lt;b&gt;today&lt;/b&gt;", html);
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task ProposalFormPrefilledFromRequest()
    {
        var item = await NegotiationAsync();
        using var niamh = site.Client(item.Niamh.Subject);
        var itemPath = $"/Exchanges/Details/{item.ExchangeId}";
        var closed = await PageAsync(niamh, itemPath);
        Assert.Contains($"href=\"{itemPath}?proposeOpen=true#propose\">Propose terms</a>", closed);
        Assert.DoesNotContain("<form id=\"propose\"", closed);

        var form = Between(await PageAsync(niamh, $"{itemPath}?proposeOpen=true"), "<form id=\"propose\"", "</form>");
        Assert.Contains($"name=\"HandoverOn\" value=\"{Iso(item.From)}\"", form);
        Assert.Contains($"name=\"ReturnBy\" value=\"{Iso(item.Until)}\"", form);
        Assert.Contains($"min=\"{Iso(ListingVisibility.Today(Clock))}\"", form);
        Assert.DoesNotContain("name=\"Quantity\"", form);

        // A change starts from the agreed terms, and sets no date minimum because agreed dates may be past.
        await AgreeAsync(item, new TermsInput(item.From, item.Until.AddDays(1), null, "a dozen eggs"));
        var change = Between(await PageAsync(niamh, $"{itemPath}?proposeOpen=true"), "<form id=\"propose\"", "</form>");
        Assert.Contains("<h3>Propose a change</h3>", change);
        Assert.Contains($"name=\"ReturnBy\" value=\"{Iso(item.Until.AddDays(1))}\"", change);
        Assert.Contains("name=\"InReturn\" value=\"a dozen eggs\"", change);
        Assert.DoesNotContain("min=\"", change);

        var produce = await NegotiationAsync(OfferKind.Produce);
        using var produceSeeker = site.Client(produce.Niamh.Subject);
        var produceForm = Between(await PageAsync(produceSeeker, $"/Exchanges/Details/{produce.ExchangeId}?proposeOpen=true"),
            "<form id=\"propose\"", "</form>");
        Assert.Contains($"name=\"HandoverOn\" value=\"{Iso(produce.From)}\"", produceForm);
        Assert.DoesNotContain("name=\"ReturnBy\"", produceForm);
        Assert.Contains("Quantity (kg)", produceForm);
        Assert.Contains("step=\"0.001\"", produceForm);
        Assert.Contains("min=\"0.001\"", produceForm);
        Assert.Contains("max=\"5\"", produceForm);
    }

    [Fact, Trait("AC", "AC-3")]
    public async Task ProposalPostedThroughFormAndInvalidInputKept()
    {
        var n = await NegotiationAsync();
        using var niamh = site.Client(n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        var form = await niamh.GetStringAsync($"{path}?proposeOpen=true");

        var invalid = await PostFormAsync(niamh, $"{path}?handler=Propose", form, ("Version", VersionField().Match(form).Groups[1].Value),
            ("HandoverOn", Iso(n.From)), ("ReturnBy", Iso(n.From.AddDays(-1))), ("InReturn", "a dozen eggs"));
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        var shown = WebUtility.HtmlDecode(await invalid.Content.ReadAsStringAsync());
        Assert.Contains("The return-by date must be on or after the handover date.", shown);
        Assert.Contains("name=\"InReturn\" value=\"a dozen eggs\"", shown);

        var proposed = await PostFormAsync(niamh, $"{path}?handler=Propose", form, ("Version", VersionField().Match(form).Groups[1].Value),
            ("HandoverOn", Iso(n.From)), ("ReturnBy", Iso(n.Until)), ("InReturn", "a dozen eggs"));
        Assert.Equal($"{path}#terms", proposed.Headers.Location!.OriginalString);
        Assert.Contains("Terms proposed.", await PageAsync(niamh, path));

        // The form was opened before that proposal, so its version is stale.
        var stale = await PostFormAsync(niamh, $"{path}?handler=Propose", form, ("Version", VersionField().Match(form).Groups[1].Value),
            ("HandoverOn", Iso(n.From)), ("ReturnBy", Iso(n.Until)));
        Assert.Contains("The terms changed. Check the latest terms before proposing.",
            await PageAsync(niamh, stale.Headers.Location!.OriginalString));
        await using var db = site.Database.Open();
        Assert.Equal(1, await db.TermsProposals.CountAsync(p => p.ExchangeId == n.ExchangeId));
    }

    [Fact, Trait("AC", "AC-4")]
    public async Task TermsPanelShowsAgreedTermsAndProposedChangeInText()
    {
        var n = await NegotiationAsync();
        using var dara = site.Client(n.Dara.Subject);
        using var niamh = site.Client(n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        Assert.Contains("No terms agreed yet.", TermsPanel(await PageAsync(dara, path)));

        await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        var negotiating = TermsPanel(await PageAsync(dara, path));
        Assert.Contains("No terms agreed yet.", negotiating);
        Assert.Contains("<h3>Proposed terms</h3>", negotiating);
        Assert.Contains("<dt>In return</dt>", negotiating);
        Assert.Contains("<dd>Nothing in return</dd>", negotiating);
        Assert.Contains("Proposed by Niamh · ", negotiating);

        await AgreeAsync(n, new TermsInput(n.From, n.Until, null, "a dozen eggs"));
        var agreed = TermsPanel(await PageAsync(niamh, path));
        Assert.Contains("<h2 id=\"terms-heading\">Agreed terms</h2>", agreed);
        Assert.Contains("<dt>Return by</dt>", agreed);
        Assert.Contains($"<dd>{RequestDisplay.Date(n.Until)}</dd>", agreed);
        Assert.Contains("<dd>a dozen eggs</dd>", agreed);
        Assert.Contains("Proposed by Niamh · agreed ", agreed);
        Assert.DoesNotContain("No terms agreed yet.", agreed);
        Assert.DoesNotContain("Proposed change", agreed);

        var later = n.Until.AddDays(2);
        await ProposeAsync(n, n.Dara, new TermsInput(n.From, later, null, "a dozen eggs"));
        foreach (var client in new[] { dara, niamh })
        {
            var changed = TermsPanel(await PageAsync(client, path));
            Assert.Contains($"<dd>{RequestDisplay.Date(n.Until)}</dd>", changed);
            Assert.Contains("<h3>Proposed change</h3>", changed);
            Assert.Contains($"<li>Return by: {Short(n.Until)} → {Short(later)}</li>", changed);
            Assert.DoesNotContain("In return:", changed);
        }
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task OnlyCounterpartySeesAcceptAndDecline()
    {
        var n = await NegotiationAsync();
        var proposal = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        using var dara = site.Client(n.Dara.Subject);
        using var niamh = site.Client(n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";

        var sharer = TermsPanel(await PageAsync(dara, path));
        Assert.Contains("<button type=\"submit\" name=\"accept\" value=\"true\">Accept terms</button>", sharer);
        Assert.Contains("<button type=\"submit\" name=\"accept\" value=\"false\">Decline</button>", sharer);
        Assert.DoesNotContain("Withdraw", sharer);
        var proposer = TermsPanel(await PageAsync(niamh, path));
        Assert.Contains("waiting for Dara", proposer);
        Assert.Contains("<button type=\"submit\">Withdraw proposal</button>", proposer);
        Assert.DoesNotContain("name=\"accept\"", proposer);

        // A crafted answer to one's own proposal is treated as not found and changes nothing.
        var own = await PostFormAsync(niamh, $"{path}?handler=Respond", await niamh.GetStringAsync(path),
            ("ProposalId", proposal.Id.ToString()), ("accept", "true"));
        Assert.Equal(HttpStatusCode.NotFound, own.StatusCode);

        var accepted = await PostFormAsync(dara, $"{path}?handler=Respond", await dara.GetStringAsync(path),
            ("ProposalId", proposal.Id.ToString()), ("accept", "true"));
        Assert.Equal($"{path}#terms", accepted.Headers.Location!.OriginalString);
        var after = await PageAsync(dara, path);
        Assert.Contains("Terms agreed.", after);
        Assert.Contains("<strong>Agreed</strong>", after);
        Assert.Contains("<em>Dara agreed the terms</em>", after);
    }

    [Fact, Trait("AC", "AC-4")]
    public async Task DeclinedAndWithdrawnProposalsStayInConversation()
    {
        var n = await NegotiationAsync();
        using var dara = site.Client(n.Dara.Subject);
        using var niamh = site.Client(n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        var first = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        var daraTab = await dara.GetStringAsync(path);

        var declined = await PostFormAsync(dara, $"{path}?handler=Respond", daraTab, ("ProposalId", first.Id.ToString()), ("accept", "false"));
        Assert.Contains("Proposal declined.", await PageAsync(dara, declined.Headers.Location!.OriginalString));

        var second = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, "a dozen eggs"));
        var withdrawn = await PostFormAsync(niamh, $"{path}?handler=Withdraw", await niamh.GetStringAsync(path),
            ("ProposalId", second.Id.ToString()));
        Assert.Contains("Proposal withdrawn.", await PageAsync(niamh, withdrawn.Headers.Location!.OriginalString));

        // Dara's tab still shows the first proposal, which has since been declined.
        var stale = await PostFormAsync(dara, $"{path}?handler=Respond", daraTab, ("ProposalId", first.Id.ToString()), ("accept", "true"));
        var page = await PageAsync(dara, stale.Headers.Location!.OriginalString);
        Assert.Contains("This proposal was replaced. Check the latest terms.", page);
        Assert.Contains("<em>Dara declined the terms</em>", page);
        Assert.Contains("<em>Niamh withdrew the proposal</em>", page);
        Assert.Contains("No terms agreed yet.", TermsPanel(page));
        Assert.DoesNotContain("Proposed terms</h3>", TermsPanel(page));
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task InvalidMessageShowsErrorInMessageForm()
    {
        var n = await NegotiationAsync();
        using var niamh = site.Client(n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";

        var posted = await PostFormAsync(niamh, $"{path}?handler=Message", await niamh.GetStringAsync(path), ("Body", "   "));

        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        var form = Between(WebUtility.HtmlDecode(await posted.Content.ReadAsStringAsync()), "handler=Message", "</form>");
        Assert.Contains("Write a message.", form);
        Assert.Contains(">Send</button>", form);
    }

    [Fact, Trait("AC", "AC-4")]
    public void ChangesDescribeEachAlteredTerm()
    {
        var agreed = new TermsProposal { HandoverOn = new DateOnly(2026, 12, 20), ReturnBy = new DateOnly(2026, 12, 21),
            Quantity = 2, InReturn = "a dozen eggs" };

        Assert.Equal(["Handover on: 20 Dec → 19 Dec", "Return by: 21 Dec → 23 Dec", "In return: a dozen eggs → nothing"],
            ExchangeDisplay.Changes(agreed, new TermsProposal { HandoverOn = new DateOnly(2026, 12, 19),
                ReturnBy = new DateOnly(2026, 12, 23), Quantity = 3 }, OfferKind.Item, null));
        Assert.Equal(["Quantity: 2 kg → 3.5 kg"],
            ExchangeDisplay.Changes(agreed, new TermsProposal { HandoverOn = agreed.HandoverOn, ReturnBy = agreed.ReturnBy,
                Quantity = 3.5m, InReturn = agreed.InReturn }, OfferKind.Produce, "kg"));
        Assert.Equal(["No changes to the terms"], ExchangeDisplay.Changes(agreed, agreed, OfferKind.Item, null));
        Assert.Equal("Handover on 20 Dec 2026 · Quantity: 2 kg · In return: a dozen eggs",
            ExchangeDisplay.Line(agreed, OfferKind.Produce, "kg"));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task NonPartyActionsGet404()
    {
        var n = await NegotiationAsync();
        var proposal = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        using var eoin = site.Client(n.Eoin.Subject);
        var token = await eoin.GetStringAsync("/Exchanges");
        var path = $"/Exchanges/Details/{n.ExchangeId}";

        var responses = new[]
        {
            await PostFormAsync(eoin, $"{path}?handler=Message", token, ("Body", "Hello")),
            await PostFormAsync(eoin, $"{path}?handler=Propose", token, ("Version", Guid.NewGuid().ToString()), ("HandoverOn", Iso(n.From)), ("ReturnBy", Iso(n.Until))),
            await PostFormAsync(eoin, $"{path}?handler=Respond", token, ("ProposalId", proposal.Id.ToString()), ("accept", "true")),
            await PostFormAsync(eoin, $"{path}?handler=Withdraw", token, ("ProposalId", proposal.Id.ToString())),
            await PostFormAsync(eoin, $"{path}?handler=End", token, ("Version", Guid.NewGuid().ToString()), ("EndReason", "Other"))
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        await using var db = site.Database.Open();
        Assert.False(await db.ExchangeMessages.AnyAsync(m => m.ExchangeId == n.ExchangeId));
        Assert.Equal(ProposalState.Pending, (await db.TermsProposals.SingleAsync(p => p.Id == proposal.Id)).State);
        Assert.Equal(ExchangeState.Negotiating, (await db.Exchanges.SingleAsync(e => e.Id == n.ExchangeId)).State);
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task EndedExchangeIsReadOnly()
    {
        var n = await NegotiationAsync();
        var proposal = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        using var dara = site.Client(n.Dara.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        var open = await dara.GetStringAsync(path);
        await using (var db = site.Database.Open())
            await db.Exchanges.Where(e => e.Id == n.ExchangeId).ExecuteUpdateAsync(set => set
                .SetProperty(e => e.State, ExchangeState.Abandoned).SetProperty(e => e.EndedAt, Clock.GetUtcNow()));

        var page = await PageAsync(dara, $"{path}?proposeOpen=true");
        Assert.Contains("<h2 id=\"ended-heading\">This exchange has ended</h2>", page);
        Assert.Contains("The conversation and terms are kept for reference.", page);
        Assert.Contains("<h3>Proposed terms</h3>", page);
        Assert.DoesNotContain("<form method=\"post\" action=\"/Exchanges", page);
        Assert.DoesNotContain("Propose terms", page);

        // A tab opened before the exchange ended gets a clear answer.
        var posted = await PostFormAsync(dara, $"{path}?handler=Respond", open, ("ProposalId", proposal.Id.ToString()), ("accept", "true"));
        Assert.Contains("This exchange has ended.", await PageAsync(dara, posted.Headers.Location!.OriginalString));
    }

    [Fact]
    public async Task OpeningExchangeMarksOnlyCurrentViewersMessageAlertSeen()
    {
        var n = await NegotiationAsync();
        await using var db = site.Database.Open();
        var flow = Exchanges(db);
        await flow.SendMessageAsync(n.Niamh.Id, n.ExchangeId, "First");
        var old = await flow.UnseenMessageIdAsync(n.Dara.Id, n.ExchangeId, default);
        await flow.SendMessageAsync(n.Niamh.Id, n.ExchangeId, "Second");
        await flow.MarkMessageSeenAsync(n.Dara.Id, n.ExchangeId, old!.Value, default);
        Assert.NotNull(await flow.UnseenMessageIdAsync(n.Dara.Id, n.ExchangeId, default));
        await flow.SendMessageAsync(n.Dara.Id, n.ExchangeId, "Reply");
        await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        using var client = site.Client(n.Dara.Subject);
        await client.GetStringAsync($"/Exchanges/Details/{n.ExchangeId}");
        Assert.Null(await flow.UnseenMessageIdAsync(n.Dara.Id, n.ExchangeId, default));
        Assert.NotNull(await flow.UnseenMessageIdAsync(n.Niamh.Id, n.ExchangeId, default));
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == n.Dara.Id &&
            a.TargetId == n.ExchangeId && !a.Seen && a.Summary!.Contains("proposed terms")));
    }

    private sealed class ExchangeOutage : DbCommandInterceptor
    {
        public bool Offline { get; set; }
        public bool FailSeenUpdate { get; init; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (FailSeenUpdate && command.CommandText.Contains("[Seen]", StringComparison.Ordinal))
                throw new DbUpdateException("Alert update failed");
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Offline && command.CommandText.Contains("Exchanges", StringComparison.Ordinal))
                throw new DbUpdateException("Exchange storage unavailable");
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task FailedAlertUpdateDoesNotBlockReadingMessages()
    {
        var n = await NegotiationAsync();
        await using var db = site.Database.Open();
        var flow = Exchanges(db);
        await flow.SendMessageAsync(n.Niamh.Id, n.ExchangeId, "Still readable");
        await using var host = site.WithInterceptor(new ExchangeOutage { FailSeenUpdate = true });
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, n.Dara.Subject);
        Assert.Contains("Still readable", await client.GetStringAsync($"/Exchanges/Details/{n.ExchangeId}"));
        Assert.NotNull(await flow.UnseenMessageIdAsync(n.Dara.Id, n.ExchangeId, default));
    }

    [Theory, Trait("AC", "AC-13")]
    [InlineData("Message", "")]
    [InlineData("Propose", "")]
    [InlineData("Propose", "", OfferKind.Produce)]
    [InlineData("Respond", "true")]
    [InlineData("Respond", "false")]
    [InlineData("Withdraw", "")]
    [InlineData("End", "")]
    public async Task OutagePreservesRetryFormWhenReloadAlsoFails(string handler, string accept, OfferKind kind = OfferKind.Item)
    {
        var n = await NegotiationAsync(kind);
        var proposal = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, 2, null));
        var outage = new ExchangeOutage();
        await using var host = site.WithInterceptor(outage);
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, handler == "Respond" ? n.Dara.Subject : n.Niamh.Subject);
        var path = $"/Exchanges/Details/{n.ExchangeId}";
        var page = await client.GetStringAsync(path);
        await using var db = site.Database.Open();
        var version = (await db.Exchanges.SingleAsync(e => e.Id == n.ExchangeId)).Version.ToString();
        outage.Offline = true;
        using var response = await PostFormAsync(client, $"{path}?handler={handler}", page,
            ("Body", "Keep this message"), ("Version", version), ("HandoverOn", Iso(n.From)),
            ("ReturnBy", kind == OfferKind.Item ? Iso(n.Until) : ""), ("Quantity", kind == OfferKind.Produce ? "2.5" : ""),
            ("InReturn", "a dozen eggs"), ("ProposalId", proposal.Id.ToString()),
            ("accept", accept), ("EndReason", "PlansChanged"), ("EndDetail", "Changed my plans"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var form = Between(html, $"action=\"{path}?handler={handler}\"", "</form>");
        Assert.Contains("Try again", form);
        Assert.Contains("__RequestVerificationToken", form);
        if (handler == "Message") Assert.Contains("Keep this message", form);
        if (handler is "Propose" or "End") Assert.Contains(version, form);
        if (handler == "Propose")
        {
            Assert.Contains(Iso(n.From), form);
            Assert.Contains(kind == OfferKind.Item ? Iso(n.Until) : "value=\"2.5\"", form);
            Assert.Contains("a dozen eggs", form);
        }
        if (handler == "End")
        {
            Assert.Contains("Changed my plans", form);
            Assert.Contains("value=\"PlansChanged\" checked", form);
        }
        if (handler is "Respond" or "Withdraw") Assert.Contains(proposal.Id.ToString(), form);
        if (handler == "Respond") Assert.Contains($"name=\"accept\" value=\"{accept}\"", form);
    }

    private sealed class FailExchangeContentSaves : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var tracker = eventData.Context!.ChangeTracker;
            if (tracker.Entries<ExchangeMessage>().Any() ||
                tracker.Entries<TermsProposal>().Any(e => e.State is EntityState.Added or EntityState.Modified))
                throw new DbUpdateException("Injected failure");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Theory, Trait("AC", "AC-13")]
    [InlineData(ExchangeAction.Message)]
    [InlineData(ExchangeAction.Propose)]
    [InlineData(ExchangeAction.Accept)]
    [InlineData(ExchangeAction.Decline)]
    [InlineData(ExchangeAction.Withdraw)]
    public async Task ActionsShowRetryAndKeepInputWhenStorageFails(ExchangeAction action)
    {
        var n = await NegotiationAsync();
        var proposal = await ProposeAsync(n, n.Niamh, new TermsInput(n.From, n.Until, null, null));
        await using var db = site.Database.Open();
        var before = await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == n.ExchangeId);
        var alertsBefore = await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == n.Dara.Id || a.OwnerId == n.Niamh.Id);
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(site.Database.Options())
            .AddInterceptors(new FailExchangeContentSaves()).Options;
        await using var failing = new MarketConnectDbContext(options);
        var actor = action is ExchangeAction.Accept or ExchangeAction.Decline ? n.Dara : n.Niamh;
        var page = new ExchangeDetailsModel(new SharingProfiles(failing), Exchanges(failing),
            NullLogger<ExchangeDetailsModel>.Instance)
        {
            PageContext = MemberContext(actor.Subject),
            Body = "Is 10am ok?",
            Version = before.Version,
            ProposalId = proposal.Id,
            HandoverOn = n.From,
            ReturnBy = n.Until.AddDays(1),
            InReturn = "a dozen eggs"
        };

        var result = action switch
        {
            ExchangeAction.Message => await page.OnPostMessageAsync(n.ExchangeId, CancellationToken.None),
            ExchangeAction.Propose => await page.OnPostProposeAsync(n.ExchangeId, CancellationToken.None),
            ExchangeAction.Accept => await page.OnPostRespondAsync(n.ExchangeId, accept: true, CancellationToken.None),
            ExchangeAction.Decline => await page.OnPostRespondAsync(n.ExchangeId, accept: false, CancellationToken.None),
            _ => await page.OnPostWithdrawAsync(n.ExchangeId, CancellationToken.None)
        };

        Assert.IsType<PageResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, page.Response.StatusCode);
        Assert.True(page.SaveFailed);
        Assert.Equal(action, page.FailedAction);
        Assert.NotNull(page.Exchange);
        Assert.Equal((before.Version, "Is 10am ok?", (DateOnly?)n.Until.AddDays(1)), (page.Version, page.Body, page.ReturnBy));
        Assert.Equivalent(before, await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == n.ExchangeId), strict: true);
        Assert.False(await db.ExchangeMessages.AnyAsync(m => m.ExchangeId == n.ExchangeId));
        Assert.Equal([ProposalState.Pending],
            await db.TermsProposals.Where(p => p.ExchangeId == n.ExchangeId).Select(p => p.State).ToListAsync());
        Assert.Equal(alertsBefore, await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == n.Dara.Id || a.OwnerId == n.Niamh.Id));
    }
}
