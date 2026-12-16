using System.Net;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.App.Tests;

// Shares the request site's host and database, so the suite starts no extra SQL Server container.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062")]
public sealed class ExchangePageTests(RequestSite site)
{
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // The host runs on its own clock, so seeded times come from the same TimeProvider.
    private TimeProvider Clock => site.Services.GetRequiredService<TimeProvider>();

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Eoin, Listing Ladder,
        Exchange Exchange);

    // A listing held by Dara and Niamh's exchange, written directly: these tests are about what the page shows.
    private async Task<Seeded> SeedHeldAsync(OfferKind kind = OfferKind.Item, DateOnly? agreedReturnBy = null,
        bool paused = false)
    {
        await using var db = site.Database.Open();
        var now = Clock.GetUtcNow();
        var today = ListingVisibility.Today(Clock);
        SharingProfile Member(string name) =>
            new() { Issuer = site.Issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var eoin = Member("Eoin");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = kind,
            Title = $"Ladder {Guid.NewGuid():N}"[..14], Description = "Aluminium extension ladder", PickupId = Maynooth.Id,
            Paused = paused };
        var request = new ListingRequest { ListingId = ladder.Id, SeekerId = niamh.Id, SharerId = dara.Id,
            Purpose = "Clearing gutters on a bungalow", From = today.AddDays(4), WindowDays = 7,
            CreatedAt = now, ExpiresAt = now.AddDays(7), State = RequestState.Accepted,
            ListingVersion = ladder.Version };
        var exchange = new Exchange { RequestId = request.Id, ListingId = ladder.Id, SeekerId = niamh.Id,
            SharerId = dara.Id, State = ExchangeState.Negotiating, OpenedAt = now };
        db.Profiles.AddRange(dara, niamh, eoin);
        db.Listings.Add(ladder);
        db.ListingRequests.Add(request);
        db.Exchanges.Add(exchange);
        await db.SaveChangesAsync();
        if (agreedReturnBy is { } returnBy)
        {
            var terms = new TermsProposal { ExchangeId = exchange.Id, ProposedById = niamh.Id,
                HandoverOn = today.AddDays(4), ReturnBy = returnBy, State = ProposalState.Accepted,
                CreatedAt = now };
            db.TermsProposals.Add(terms);
            await db.SaveChangesAsync();
            exchange.State = ExchangeState.Agreed;
            exchange.AgreedProposalId = terms.Id;
            await db.SaveChangesAsync();
        }
        return new Seeded(dara, niamh, eoin, ladder, exchange);
    }

    private async Task<(HttpStatusCode Status, string Html)> DetailsAsync(Seeded s, string? subject)
    {
        using var client = site.Client(subject);
        using var response = await client.GetAsync($"/Listings/Details/{s.Ladder.Id}");
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory, Trait("AC", "AC-10")]
    [InlineData("visitor")]
    [InlineData("seeker")]
    [InlineData("sharer")]
    [InlineData("other member")]
    public async Task HeldListingDetailsShowNoticeWithoutRequestAction(string viewer)
    {
        var s = await SeedHeldAsync();
        var subject = viewer switch
        {
            "seeker" => s.Niamh.Subject,
            "sharer" => s.Dara.Subject,
            "other member" => s.Eoin.Subject,
            _ => null
        };

        var (status, html) = await DetailsAsync(s, subject);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(s.Ladder.Title, html);
        Assert.Contains("Held for an exchange.", html);
        Assert.Contains("It can&#x27;t be requested at the moment.", html);
        Assert.DoesNotContain("Request this listing", html);
        Assert.DoesNotContain("Expected back by", html);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HeldItemDetailsShowAgreedReturnDate()
    {
        var s = await SeedHeldAsync(agreedReturnBy: new DateOnly(2026, 12, 21));

        var (status, html) = await DetailsAsync(s, s.Eoin.Subject);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Held for an exchange.", html);
        Assert.Contains("Expected back by 21 Dec 2026.", html);
        Assert.DoesNotContain("Request this listing", html);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task PausedListingDetailsStayUnavailableEvenWhenHeld()
    {
        var s = await SeedHeldAsync(paused: true);

        var (status, html) = await DetailsAsync(s, s.Niamh.Subject);

        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Contains("This offer is no longer available.", html);
        Assert.DoesNotContain("Held for an exchange", html);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HeldListingRequestFormSaysNoLongerAvailable()
    {
        var s = await SeedHeldAsync();
        using var client = site.Client(s.Eoin.Subject);

        using var response = await client.GetAsync($"/Listings/Request/{s.Ladder.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
