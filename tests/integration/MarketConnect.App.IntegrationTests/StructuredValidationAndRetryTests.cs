using System.Data.Common;
using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name)]
public sealed class StructuredValidationAndRetryTests(RequestSite site)
{
    private static string Token(IDocument doc) =>
        doc.QuerySelector("input[name='__RequestVerificationToken']")!.GetAttribute("value")!;

    private static void AssertFieldInvalid(IDocument doc, string controlSelector, string errorId, string? expectedSubstring = null)
    {
        IElement[] controls = doc.QuerySelectorAll(controlSelector).ToArray();
        Assert.NotEmpty(controls);
        Assert.All(controls, control =>
        {
            Assert.Equal("true", control.GetAttribute("aria-invalid"));
            Assert.Contains(errorId, control.GetAttribute("aria-describedby") ?? "");
        });

        IElement? span = doc.GetElementById(errorId);
        Assert.NotNull(span);
        Assert.False(string.IsNullOrWhiteSpace(span.TextContent));
        if (expectedSubstring != null)
            Assert.Contains(expectedSubstring, span.TextContent);
    }

    private static void AssertValidationAlertPresent(IDocument doc)
    {
        IElement? alert = doc.QuerySelector("div.validation-summary-errors[role='alert']");
        Assert.NotNull(alert);
        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
    }

    [Fact]
    public async Task ListingsEdit_InvalidDomainInputs_BindFieldErrorsAndAriaAttributes()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var client = site.Client(c.Sharer.Subject);
        string path = $"/Listings/Edit?kind={OfferKind.Produce}";

        using var getDoc = new HtmlParser().ParseDocument(await client.GetStringAsync(path));
        string token = Token(getDoc);
        string publicationId = getDoc.QuerySelector("input[name='PublicationId']")!.GetAttribute("value")!;
        string yesterday = ListingVisibility.Today(TimeProvider.System).AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using var post = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Kind"] = nameof(OfferKind.Produce),
            ["PublicationId"] = publicationId,
            ["Version"] = Guid.Empty.ToString(),
            ["Input.Title"] = "Call 0871234567",
            ["Input.Description"] = "Email me at test@example.com",
            ["Input.Pickup"] = "Nowhere Special",
            ["Input.Quantity"] = "-2",
            ["Input.Unit"] = "invalid-unit",
            ["Input.SpoilBy"] = yesterday,
            ["action"] = "save"
        }));
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);

        using var postDoc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(postDoc);
        AssertFieldInvalid(postDoc, "input[name='Input.Title']", "Input_Title-error", "email addresses");
        AssertFieldInvalid(postDoc, "textarea[name='Input.Description']", "Input_Description-error", "email addresses");
        AssertFieldInvalid(postDoc, "input[name='Input.Pickup']", "Input_Pickup-error", "recognised pickup");
        AssertFieldInvalid(postDoc, "input[name='Input.Quantity']", "Input_Quantity-error", "positive quantity");
        AssertFieldInvalid(postDoc, "select[name='Input.Unit']", "Input_Unit-error", "quantity unit");
        AssertFieldInvalid(postDoc, "input[name='Input.SpoilBy']", "Input_SpoilBy-error", "spoil-by date");
    }

    [Fact]
    public async Task ListingsRequest_InvalidInputs_BindFieldErrorsAriaAttributesAndSummaryAlert()
    {
        var maynooth = Localities.Find("Maynooth")!;
        await using var db = site.Database.Open();
        var owner = new SharingProfile { Issuer = site.Issuer, Subject = $"req-own-{Guid.NewGuid():N}", ProfileName = "Owner" };
        var seeker = new SharingProfile { Issuer = site.Issuer, Subject = $"req-seek-{Guid.NewGuid():N}", ProfileName = "Seeker" };
        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            OwnerId = owner.Id,
            Owner = owner,
            Kind = OfferKind.Item,
            Title = "Garden spade",
            Description = "Sturdy steel garden spade",
            PickupId = maynooth.Id
        };
        db.Profiles.AddRange(owner, seeker);
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        using var client = site.Client(seeker.Subject);
        string path = $"/Listings/Request/{listing.Id}";
        using var getDoc = new HtmlParser().ParseDocument(await client.GetStringAsync(path));
        string token = Token(getDoc);
        string version = getDoc.QuerySelector("input[name='ListingVersion']")!.GetAttribute("value")!;
        DateOnly today = ListingVisibility.Today(TimeProvider.System);

        using var post = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["ListingVersion"] = version,
            ["Purpose"] = "hi",
            ["From"] = today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Until"] = today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["WindowDays"] = "99"
        }));
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);

        using var postDoc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(postDoc);
        AssertFieldInvalid(postDoc, "textarea[name='Purpose']", "Purpose-error");
        AssertFieldInvalid(postDoc, "input[name='From']", "From-error");
        AssertFieldInvalid(postDoc, "input[name='Until']", "Until-error");
        AssertFieldInvalid(postDoc, "input[name='WindowDays']", "WindowDays-error");
    }

    [Fact]
    public async Task ExchangesDetails_InvalidProposeMessageEndAndExtend_BindFieldErrorsAndAriaAttributes()
    {
        var itemCase = await LoanCase.AgreeAsync(site, TimeProvider.System);
        using var sharer = site.Client(itemCase.Sharer.Subject);
        string itemPath = $"/Exchanges/Details/{itemCase.Exchange.Id}";
        DateOnly today = ListingVisibility.Today(TimeProvider.System);

        // 1. Propose invalid item terms
        using var proposeGet = new HtmlParser().ParseDocument(await sharer.GetStringAsync(itemPath + "?proposeOpen=true"));
        using var proposePost = await sharer.PostAsync(itemPath + "?handler=Propose", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(proposeGet),
            ["Version"] = itemCase.Exchange.Version.ToString(),
            ["HandoverOn"] = today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["ReturnBy"] = today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["InReturn"] = new string('x', ExchangeRules.InReturnMaxLength + 1)
        }));
        Assert.Equal(HttpStatusCode.OK, proposePost.StatusCode);
        using var proposeDoc = new HtmlParser().ParseDocument(await proposePost.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(proposeDoc);
        AssertFieldInvalid(proposeDoc, "input[name='HandoverOn']", "HandoverOn-error");
        AssertFieldInvalid(proposeDoc, "input[name='ReturnBy']", "ReturnBy-error");
        AssertFieldInvalid(proposeDoc, "input[name='InReturn']", "InReturn-error");

        // 2. Propose invalid produce quantity
        var produceCase = await HandoverCase.CreateAsync(site, TimeProvider.System, OfferKind.Produce, false);
        using var produceClient = site.Client(produceCase.Sharer.Subject);
        string producePath = $"/Exchanges/Details/{produceCase.Exchange.Id}";
        using var produceGet = new HtmlParser().ParseDocument(await produceClient.GetStringAsync(producePath + "?proposeOpen=true"));
        using var producePost = await produceClient.PostAsync(producePath + "?handler=Propose", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(produceGet),
            ["Version"] = produceCase.Exchange.Version.ToString(),
            ["HandoverOn"] = today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Quantity"] = "0"
        }));
        Assert.Equal(HttpStatusCode.OK, producePost.StatusCode);
        using var produceDoc = new HtmlParser().ParseDocument(await producePost.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(produceDoc);
        AssertFieldInvalid(produceDoc, "input[name='Quantity']", "Quantity-error");

        // 3. Invalid empty message
        using var msgPost = await sharer.PostAsync(itemPath + "?handler=Message", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(proposeGet),
            ["Body"] = "   "
        }));
        Assert.Equal(HttpStatusCode.OK, msgPost.StatusCode);
        using var msgDoc = new HtmlParser().ParseDocument(await msgPost.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(msgDoc);
        AssertFieldInvalid(msgDoc, "textarea[name='Body']", "Body-error");

        // 4. Invalid end on agreed exchange
        using var endPost = await sharer.PostAsync(itemPath + "?handler=End", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(proposeGet),
            ["Version"] = itemCase.Exchange.Version.ToString(),
            ["EndDetail"] = new string('d', ExchangeRules.EndDetailMaxLength + 1)
        }));
        Assert.Equal(HttpStatusCode.OK, endPost.StatusCode);
        using var endDoc = new HtmlParser().ParseDocument(await endPost.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(endDoc);
        AssertFieldInvalid(endDoc, "input[name='EndReason']", "EndReason-error");
        AssertFieldInvalid(endDoc, "textarea[name='EndDetail']", "EndDetail-error");

        // 5. Invalid loan extension
        var loanCase = await LoanCase.StartAsync(site, TimeProvider.System);
        using var lender = site.Client(loanCase.Sharer.Subject);
        string loanPath = $"/Exchanges/Details/{loanCase.Exchange.Id}";
        using var loanGet = new HtmlParser().ParseDocument(await lender.GetStringAsync(loanPath));
        using var extendPost = await lender.PostAsync(loanPath + "?handler=Extend", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(loanGet),
            ["Version"] = loanCase.Exchange.Version.ToString(),
            ["NewDueOn"] = loanCase.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        }));
        Assert.Equal(HttpStatusCode.OK, extendPost.StatusCode);
        using var extendDoc = new HtmlParser().ParseDocument(await extendPost.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(extendDoc);
        AssertFieldInvalid(extendDoc, "input[name='NewDueOn']", "NewDueOn-error");
    }

    [Fact]
    public async Task ExchangesReview_OptionalAspectRadios_BindAspForAndInlineValidationSpans()
    {
        var produce = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var seeker = site.Client(produce.Seeker.Subject);
        string producePath = $"/Exchanges/Review/{produce.Exchange.Id}";

        using var getDoc = new HtmlParser().ParseDocument(await seeker.GetStringAsync(producePath));
        Assert.NotNull(getDoc.GetElementById("Input_Communication-error"));
        Assert.NotNull(getDoc.GetElementById("Input_Punctuality-error"));
        Assert.NotNull(getDoc.GetElementById("Input_Respect-error"));
        Assert.NotNull(getDoc.GetElementById("Input_Accuracy-error"));
        Assert.NotNull(getDoc.GetElementById("Input_Quality-error"));

        using var post = await seeker.PostAsync(producePath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(getDoc),
            ["Input.Overall"] = "4",
            ["Input.Communication"] = "0",
            ["Input.Punctuality"] = "6",
            ["Input.Respect"] = "9",
            ["Input.Accuracy"] = "0",
            ["Input.Quality"] = "7",
            ["Input.Feedback"] = "Good produce"
        }));
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);

        using var postDoc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        AssertValidationAlertPresent(postDoc);
        AssertFieldInvalid(postDoc, "input[name='Input.Communication']", "Input_Communication-error", "between 1 and 5");
        AssertFieldInvalid(postDoc, "input[name='Input.Punctuality']", "Input_Punctuality-error", "between 1 and 5");
        AssertFieldInvalid(postDoc, "input[name='Input.Respect']", "Input_Respect-error", "between 1 and 5");
        AssertFieldInvalid(postDoc, "input[name='Input.Accuracy']", "Input_Accuracy-error", "between 1 and 5");
        AssertFieldInvalid(postDoc, "input[name='Input.Quality']", "Input_Quality-error", "between 1 and 5");

        // Also verify ItemCondition for an Item exchange
        var item = await LoanCase.ReturnAsync(site, TimeProvider.System);
        using var itemSeeker = site.Client(item.Seeker.Subject);
        string itemPath = $"/Exchanges/Review/{item.Exchange.Id}";
        using var itemGetDoc = new HtmlParser().ParseDocument(await itemSeeker.GetStringAsync(itemPath));
        Assert.NotNull(itemGetDoc.GetElementById("Input_ItemCondition-error"));

        using var itemPost = await itemSeeker.PostAsync(itemPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(itemGetDoc),
            ["Input.Overall"] = "5",
            ["Input.ItemCondition"] = "6",
            ["Input.Feedback"] = "Returned safely"
        }));
        Assert.Equal(HttpStatusCode.OK, itemPost.StatusCode);
        using var itemPostDoc = new HtmlParser().ParseDocument(await itemPost.Content.ReadAsStringAsync());
        AssertFieldInvalid(itemPostDoc, "input[name='Input.ItemCondition']", "Input_ItemCondition-error", "between 1 and 5");
    }

    private sealed class FailReviewReload(Guid exchangeId) : DbCommandInterceptor
    {
        private volatile bool saving;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            var sql = command.CommandText;
            var forExchange = command.Parameters.Cast<DbParameter>().Any(p => p.Value is Guid value && value == exchangeId);
            if (forExchange && sql.Contains("UPDLOCK", StringComparison.Ordinal)) saving = true;
            else if (saving && forExchange && sql.Contains("LEFT JOIN", StringComparison.Ordinal)
                     && sql.Contains("[SharingReviews]", StringComparison.Ordinal))
                throw new DbUpdateException("Injected reload failure");
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task ExchangesReview_FallbackRetryForm_IncludesDoubleSubmitGuardScript()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        var id = c.Exchange.Id;
        await using var host = site.WithInterceptor(new FailReviewReload(id));
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Seeker.Subject);
        string path = $"/Exchanges/Review/{id}";

        using var getDoc = new HtmlParser().ParseDocument(await client.GetStringAsync(path));
        using var failed = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(getDoc),
            ["Input.Overall"] = "4",
            ["Input.Feedback"] = new string('x', ExchangeRules.ReviewFeedbackMaxLength + 1)
        }));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);

        using var retry = new HtmlParser().ParseDocument(await failed.Content.ReadAsStringAsync());
        Assert.Single(retry.QuerySelectorAll("form[data-review-form]"));
        var script = Assert.Single(retry.QuerySelectorAll("script[src^='/js/review.js']"));
        string source = await client.GetStringAsync(script.GetAttribute("src")!);
        Assert.Contains("document.querySelector('[data-review-form]')?.addEventListener('submit'", source);
        Assert.Contains("window.announceStatus?.('Saving review...', 'polite')", source);
    }

    [Fact]
    public async Task Discover_InvalidFilters_BindFieldErrorsAndAriaAttributes()
    {
        using var visitor = site.Client(null);
        string longKeyword = new('k', 101);
        string html = await visitor.GetStringAsync($"/Discover?AreaName=UnknownPlace&Keyword={longKeyword}&Kind=NotAKind&Radius=999");
        using var doc = new HtmlParser().ParseDocument(html);

        Assert.Contains("recognised town", html);
        AssertFieldInvalid(doc, "input[name='AreaName']", "AreaName-error");
        AssertFieldInvalid(doc, "input[name='Keyword']", "Keyword-error");
        AssertFieldInvalid(doc, "select[name='Kind']", "Kind-error");
        AssertFieldInvalid(doc, "select[name='Radius']", "Radius-error");
    }

    [Fact]
    public async Task Report_InvalidEnumReasonWithEmptyDetail_BindsReasonFieldErrorAndAriaAttributes()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var client = site.Client(c.Seeker.Subject);
        string path = $"/report/profile/{c.Sharer.Id}";

        using var getDoc = new HtmlParser().ParseDocument(await client.GetStringAsync(path));
        string token = Token(getDoc);

        using var invalidReason = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Reason"] = "999",
            ["Detail"] = ""
        }));
        Assert.Equal(HttpStatusCode.OK, invalidReason.StatusCode);
        using var reasonDoc = new HtmlParser().ParseDocument(await invalidReason.Content.ReadAsStringAsync());
        AssertFieldInvalid(reasonDoc, "input[name='Reason']", "Reason-error", "Select a reason");

        await using var db = site.Database.Open();
        var workflow = new ModerationWorkflow(db, TimeProvider.System);
        var rejected = await workflow.SubmitReportAsync(c.Seeker.Id, ReportSubjectKind.Profile, c.Sharer.Id, (ReportReason)999, null);
        Assert.False(rejected.Accepted);
        Assert.Equal("Select a valid reason.", rejected.Error);
        Assert.Equal([new FieldError("Reason", "Select a valid reason.")], rejected.FieldErrors);

        using var missingOtherDetail = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Reason"] = nameof(ReportReason.Other),
            ["Detail"] = ""
        }));
        Assert.Equal(HttpStatusCode.OK, missingOtherDetail.StatusCode);
        using var detailDoc = new HtmlParser().ParseDocument(await missingOtherDetail.Content.ReadAsStringAsync());
        AssertFieldInvalid(detailDoc, "textarea[name='Detail']", "Detail-error", "Please explain your report");
    }

    private sealed class FailFirstExchangeActionOnce(Guid exchangeId) : DbCommandInterceptor
    {
        public bool Offline { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Offline &&
                command.CommandText.Contains("Exchanges", StringComparison.Ordinal) &&
                command.Parameters.Cast<DbParameter>().Any(p => p.Value is Guid value && value == exchangeId))
            {
                Offline = false;
                throw new DbUpdateException("Injected transient exchange failure");
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Theory]
    [InlineData("Handover")]
    [InlineData("ConfirmReturn")]
    [InlineData("ReportReturn")]
    public async Task ExchangesDetails_StorageFailureWithSuccessfulReload_KeepsConfirmationFormVisible(string handler)
    {
        Guid exchangeId;
        Guid version;
        string subject;
        if (handler == "Handover")
        {
            var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
            exchangeId = c.Exchange.Id;
            version = c.Exchange.Version;
            subject = c.Sharer.Subject;
        }
        else
        {
            var c = await LoanCase.StartAsync(site, TimeProvider.System);
            exchangeId = c.Exchange.Id;
            version = c.Exchange.Version;
            subject = handler == "ConfirmReturn" ? c.Sharer.Subject : c.Seeker.Subject;
        }

        var outage = new FailFirstExchangeActionOnce(exchangeId);
        await using var host = site.WithInterceptor(outage);

        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, subject);
        string path = $"/Exchanges/Details/{exchangeId}";
        using var getDoc = new HtmlParser().ParseDocument(await client.GetStringAsync(path));

        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(getDoc)
        };
        if (handler != "ReportReturn")
            form["Version"] = version.ToString();

        outage.Offline = true;
        using var failed = await client.PostAsync($"{path}?handler={handler}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);

        string html = await failed.Content.ReadAsStringAsync();
        using var doc = new HtmlParser().ParseDocument(html);
        Assert.NotNull(doc.QuerySelector("[role='alert']"));
        Assert.NotNull(doc.QuerySelector($"form[action*='handler={handler}']"));
    }
}
