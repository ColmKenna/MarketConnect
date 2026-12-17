using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0058")]
public sealed class DiscoveryPageTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    [Fact, Trait("AC", "AC-2"), Trait("AC", "AC-10"), Trait("AC", "AC-11"), Trait("AC", "AC-12"), Trait("AC", "AC-14")]
    public async Task PublicResponsesExposeOnlyApprovedFieldsAndKeepSearchState()
    {
        await using var db = database.Open();
        var owner = new SharingProfile
        {
            ProfileName = "Local neighbour", Subject = "private-subject", Issuer = "https://private.test",
            LocalityId = Localities.Find("Dublin, Dublin City")!.Id, IsVerified = true
        };
        var pickup = Localities.Find("Maynooth")!;
        var listing = new Listing
        {
            Owner = owner, Title = "Early apples", Description = new string('a', 150) + " cooking fruit",
            PickupId = pickup.Id, Kind = OfferKind.Produce, Unit = "kg", Quantity = 1.5m,
            SpoilBy = new Discovery(db, TimeProvider.System).Today
        };
        db.Add(listing);
        await db.SaveChangesAsync();
        using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Identity:Authority", "https://identity.test");
            builder.UseSetting("Identity:ClientSecret", "discovery-host-test");
        });
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
            { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var suggestions = await client.GetStringAsync("/Suggestions?term=Mayno");
        Assert.Contains(pickup.Name, suggestions);
        Assert.DoesNotContain("Latitude", suggestions);
        var html = await client.GetStringAsync("/Discover?AreaName=Maynooth&Kind=Produce&Keyword=fruit");
        var parser = new HtmlParser();
        var document = await parser.ParseDocumentAsync(html);
        var card = document.QuerySelector("article")!;
        Assert.Contains("In your area", card.TextContent);
        Assert.Contains("Expires today", card.TextContent);
        Assert.Contains("No photograph", card.TextContent);
        Assert.DoesNotContain("cooking fruit", card.TextContent);
        var href = card.QuerySelector("a")!.GetAttribute("href")!;
        var detail = await client.GetStringAsync(href);
        Assert.Contains("cooking fruit", detail);
        foreach (var response in new[] { html, detail })
        {
            Assert.Contains("Local neighbour", response);
            Assert.DoesNotContain(owner.Id.ToString(), response);
            Assert.DoesNotContain(owner.Subject, response);
            Assert.DoesNotContain(owner.Issuer, response);
            Assert.DoesNotContain("Dublin City", response);
            Assert.DoesNotContain("Verified", response);
            Assert.DoesNotContain("vouches", response);
            Assert.DoesNotContain("/profiles/", response);
        }
        var link = document.QuerySelector("a[href*='radius=25' i]")!.GetAttribute("href")!;
        Assert.Contains("keyword=fruit", link, StringComparison.OrdinalIgnoreCase);
        listing.Paused = true;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(href)).StatusCode);
        var quiet = await client.GetStringAsync("/Discover?AreaName=Maynooth&Radius=100");
        Assert.DoesNotContain("Early apples", quiet);
        Assert.DoesNotContain("Expand search", quiet);
        Assert.Contains("quiet here", quiet);
        var invalid = await client.GetStringAsync("/Discover?AreaName=UnknownLocality");
        Assert.Contains("recognised town", invalid);
    }
}
