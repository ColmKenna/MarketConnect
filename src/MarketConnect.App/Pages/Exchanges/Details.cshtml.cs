using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Exchanges;

public enum ExchangeAction { Message, Propose, Accept, Decline, Withdraw, End, Handover, Extend, ReportReturn, ConfirmReturn }

// One line of the conversation: a message with its author, or a proposal event told in words.
public sealed record ConversationLine(DateTimeOffset At, string? Author, string Text);

public sealed class DetailsModel(SharingProfiles profiles, ExchangeWorkflow exchanges, ILogger<DetailsModel> logger)
    : PageModel
{
    // Null only when a failed save is followed by a failed reload.
    public ExchangeSummary? Exchange { get; private set; }
    public Guid MemberId { get; private set; }
    public TermsProposal? Agreed { get; private set; }
    public TermsProposal? Pending { get; private set; }
    public IReadOnlyList<ConversationLine> Conversation { get; private set; } = [];
    // The action whose save failed, or whose input was refused, so the page offers it again.
    public ExchangeAction? FailedAction { get; private set; }
    public bool SaveFailed { get; private set; }
    public bool IsSharer => Exchange?.SharerId == MemberId;
    // The viewer is suspended and here through wind-down access, so the page hides the rest of the site.
    public bool ViewerSuspended { get; private set; }
    public bool CanAct => Exchange is { IsActive: true };
    public bool CanPropose => CanAct && Exchange!.FirstConfirmedById == null;
    public bool ShowProposalForm => CanPropose && (ProposeOpen || FailedAction == ExchangeAction.Propose);
    // Handover, loans and reviews stay on explicitly opted-in development hosts until the MVP is released.
    public bool HandoverEnabled => HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
        && HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Features:Handover");
    [BindProperty(SupportsGet = true)] public bool ConfirmHandover { get; set; }
    [BindProperty(SupportsGet = true)] public bool ConfirmReturn { get; set; }
    [BindProperty(SupportsGet = true)] public bool ReportReturn { get; set; }
    [BindProperty] public DateOnly? NewDueOn { get; set; }
    public bool LoanActionFailed => FailedAction is ExchangeAction.Extend or ExchangeAction.ReportReturn or ExchangeAction.ConfirmReturn;
    // Agreed terms are cancelled. A negotiation without them is abandoned. A loan can't be ended: it is returned.
    public bool Cancelling => Exchange?.State == ExchangeState.Agreed;
    public bool OnLoan => Exchange?.State == ExchangeState.OnLoan;
    public bool CanEnd => CanAct && !OnLoan;
    public bool Overdue => Exchange is { } e && ExchangeRules.Overdue(e.State, e.DueOn, Today);
    // Produce is collected. An item is handed over.
    public string HandoverWord => Exchange?.Kind == OfferKind.Item ? "handover" : "collection";

    [BindProperty(SupportsGet = true)] public bool ProposeOpen { get; set; }
    [BindProperty(SupportsGet = true)] public bool ConfirmEnd { get; set; }
    [BindProperty] public ExchangeEndReason? EndReason { get; set; }
    [BindProperty] public string? EndDetail { get; set; }
    // The exchange version the party proposed against. After a failed save it stays the one they submitted.
    [BindProperty] public Guid Version { get; set; }
    [BindProperty] public Guid ProposalId { get; set; }
    [BindProperty] public string? Body { get; set; }
    [BindProperty] public DateOnly? HandoverOn { get; set; }
    [BindProperty] public DateOnly? ReturnBy { get; set; }
    [BindProperty] public decimal? Quantity { get; set; }
    [BindProperty] public string? InReturn { get; set; }

    public DateOnly Today => exchanges.Today;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        ViewerSuspended = member.Suspended;
        // Anyone other than the two parties sees the same 404 as an exchange that doesn't exist.
        if (!await LoadAsync(member.Id, id, ct, markRead: true)) return NotFound();
        Version = Exchange!.Version;
        if (ProposeOpen) Prefill();
        ConfirmEnd &= CanEnd;
        return Page();
    }

    public Task<IActionResult> OnPostHandoverAsync(Guid id, CancellationToken ct) =>
        HandoverEnabled
            ? ActAsync(id, ExchangeAction.Handover, member => exchanges.ConfirmHandoverAsync(member, id, Version, ct), ct)
            : Task.FromResult<IActionResult>(NotFound());

    public Task<IActionResult> OnPostExtendAsync(Guid id, CancellationToken ct) =>
        Gated(id, ExchangeAction.Extend, member => exchanges.ExtendLoanAsync(member, id, Version, NewDueOn, ct), ct);

    public Task<IActionResult> OnPostReportReturnAsync(Guid id, CancellationToken ct) =>
        Gated(id, ExchangeAction.ReportReturn, member => exchanges.ReportReturnAsync(member, id, ct), ct);

    public Task<IActionResult> OnPostConfirmReturnAsync(Guid id, CancellationToken ct) =>
        Gated(id, ExchangeAction.ConfirmReturn, member => exchanges.ConfirmReturnAsync(member, id, Version, ct), ct);

    // Loan actions sit behind the same development switch as the handover that starts a loan.
    private Task<IActionResult> Gated(Guid id, ExchangeAction action, Func<Guid, Task<ExchangeActionResult>> act,
        CancellationToken ct) =>
        HandoverEnabled ? ActAsync(id, action, act, ct) : Task.FromResult<IActionResult>(NotFound());

    public Task<IActionResult> OnPostMessageAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, ExchangeAction.Message, member => exchanges.SendMessageAsync(member, id, Body, ct), ct);

    public Task<IActionResult> OnPostProposeAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, ExchangeAction.Propose, member => exchanges.ProposeAsync(member, id, Version,
            new TermsInput(HandoverOn, ReturnBy, Quantity, InReturn), ct), ct);

    public Task<IActionResult> OnPostRespondAsync(Guid id, bool accept, CancellationToken ct) =>
        ActAsync(id, accept ? ExchangeAction.Accept : ExchangeAction.Decline,
            member => exchanges.RespondAsync(member, ProposalId, accept, ct), ct);

    public Task<IActionResult> OnPostWithdrawAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, ExchangeAction.Withdraw, member => exchanges.WithdrawAsync(member, ProposalId, ct), ct);

    public Task<IActionResult> OnPostEndAsync(Guid id, CancellationToken ct) =>
        ActAsync(id, ExchangeAction.End, member => exchanges.EndAsync(member, id, Version, EndReason, EndDetail, ct), ct);

    private async Task<IActionResult> ActAsync(Guid id, ExchangeAction action,
        Func<Guid, Task<ExchangeActionResult>> act, CancellationToken ct)
    {
        SharingProfile? member = null;
        ExchangeActionResult result;
        try
        {
            member = await profiles.EnsureAsync(User, ct);
            if (member == null) return Forbid();
            ViewerSuspended = member.Suspended;
            result = await act(member.Id);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            logger.LogError(ex, "Could not save an exchange action {Action}", action);
            return await SaveFailureAsync(member, id, action, ct);
        }

        switch (result.Outcome)
        {
            case ExchangeActionOutcome.NotFound:
                return NotFound();
            case ExchangeActionOutcome.Invalid:
                if (!await LoadAsync(member.Id, id, ct)) return NotFound();
                ModelState.AddFieldErrors(result.FieldErrors.Count > 0
                    ? result.FieldErrors
                    : result.Errors.Select(error => new FieldError("", error)));
                RestoreFailedAction(action);
                return Page();
        }
        TempData["Notice"] = Notice(result.Outcome, action);
        return RedirectToPage("/Exchanges/Details", null, new { id }, action switch
        {
            ExchangeAction.Handover => "handover",
            ExchangeAction.Extend or ExchangeAction.ReportReturn or ExchangeAction.ConfirmReturn => "loan",
            ExchangeAction.Message => "latest",
            ExchangeAction.End => null,
            _ => "terms"
        });
    }

    // The proposal form starts from the pending proposal, then the agreed terms, then the request's dates.
    private void Prefill()
    {
        var from = Pending ?? Agreed;
        HandoverOn = from?.HandoverOn ?? Exchange!.RequestFrom;
        ReturnBy = from is null ? Exchange!.RequestUntil : from.ReturnBy;
        Quantity = from?.Quantity;
        InReturn = from?.InReturn;
    }

    private async Task<bool> LoadAsync(Guid memberId, Guid id, CancellationToken ct, bool markRead = false)
    {
        if (await exchanges.LoadForPartyAsync(memberId, id, ct) is not { } exchange) return false;
        Exchange = exchange;
        MemberId = memberId;
        // A message arriving after the history query replaces the alert. Leave its new ID unseen.
        var alert = markRead ? await exchanges.UnseenMessageIdAsync(memberId, id, ct) : null;
        var history = await exchanges.HistoryAsync(id, ct);
        if (alert != null)
        {
            try { await exchanges.MarkMessageSeenAsync(memberId, id, alert.Value, ct); }
            catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
            {
                logger.LogWarning(ex, "Could not mark messages seen for exchange {ExchangeId}", id);
            }
        }
        Agreed = history.Proposals.SingleOrDefault(p => p.Id == exchange.AgreedProposalId);
        Pending = history.Proposals.SingleOrDefault(p => p.State == ProposalState.Pending);
        Conversation = Lines(exchange, history);
        return true;
    }

    public string NameOf(Guid partyId) =>
        ExchangeDisplay.Party(partyId == Exchange!.SeekerId ? Exchange.SeekerName : Exchange.SharerName);

    // Messages and proposal events, oldest first. A replaced proposal needs no line: the proposal that replaced it has one.
    private IReadOnlyList<ConversationLine> Lines(ExchangeSummary exchange, ExchangeHistory history)
    {
        List<ConversationLine> lines = [.. history.Messages.Select(m => new ConversationLine(m.SentAt, NameOf(m.AuthorId), m.Body))];
        AddProposalLines(lines, exchange, history);
        if (exchange.LoanStartedAt is { } started)
            lines.Add(new(started, null, "Both parties confirmed the handover. The loan started."));
        if (exchange.ReturnReportedAt is { } reported)
            lines.Add(new(reported, null, $"{NameOf(exchange.SeekerId)} reported giving the item back."));
        AddClosingLine(lines, exchange);
        return [.. lines.OrderBy(l => l.At)];
    }

    // A closed exchange says no more than this to either party: no reason, suspension or moderation is mentioned.
    public const string ClosedText = "The exchange is no longer active";

    // "Niamh cancelled the exchange: Plans changed", or that a party ended the negotiation.
    public static string EndedText(ExchangeSummary exchange, string by) => exchange.State == ExchangeState.Cancelled
        ? $"{by} cancelled the exchange: {ExchangeWorkflow.ReasonText(exchange.EndReason!.Value)}"
        : $"{by} ended the negotiation{(exchange.EndReason is { } reason ? $": {ExchangeWorkflow.ReasonText(reason)}" : "")}";

    private void AddClosingLine(List<ConversationLine> lines, ExchangeSummary exchange)
    {
        if (exchange is { State: ExchangeState.Completed, Kind: OfferKind.Item, EndedAt: { } returned })
            lines.Add(new(returned, null, $"{NameOf(exchange.SharerId)} confirmed the return. The loan is closed."));
        else if (exchange is { State: ExchangeState.Completed, EndedAt: { } completed })
            lines.Add(new(completed, null, "Both parties confirmed collection."));
        else if (exchange.EndedAt is { } ended)
            lines.Add(new(ended, null, exchange.EndedById is { } by ? EndedText(exchange, NameOf(by)) : ClosedText));
    }

    private void AddProposalLines(List<ConversationLine> lines, ExchangeSummary exchange, ExchangeHistory history)
    {
        foreach (var p in history.Proposals)
        {
            var proposer = NameOf(p.ProposedById);
            var responder = NameOf(p.ProposedById == exchange.SeekerId ? exchange.SharerId : exchange.SeekerId);
            var terms = ExchangeDisplay.Line(p, exchange.Kind, exchange.ListingUnit);
            lines.Add(new(p.CreatedAt, null, $"{proposer} proposed {(p.IsChange ? "a change to the terms" : "terms")}: {terms}"));
            if (p.RespondedAt is not { } at) continue;
            var what = p.IsChange ? "the change" : "the terms";
            string? said = p.State switch
            {
                ProposalState.Accepted => $"{responder} {(p.IsChange ? "accepted the change" : "agreed the terms")}",
                ProposalState.Declined => $"{responder} declined {what}",
                // Ending the exchange withdraws a pending proposal at the same moment. The end has its own line.
                ProposalState.Withdrawn when at == exchange.EndedAt => null,
                ProposalState.Withdrawn => $"{proposer} withdrew {(p.IsChange ? "the change" : "the proposal")}",
                _ => null
            };
            if (said != null) lines.Add(new(at, null, said));
        }
    }

    private async Task<IActionResult> SaveFailureAsync(SharingProfile? member, Guid id, ExchangeAction action, CancellationToken ct)
    {
        try { if (member != null) await LoadAsync(member.Id, id, ct); }
        catch (Exception reload) when (ProfilePrivacy.IsStorageFailure(reload)) { Exchange = null; }
        RestoreFailedAction(action, saveFailed: true);
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return Page();
    }

    private void RestoreFailedAction(ExchangeAction action, bool saveFailed = false)
    {
        FailedAction = action;
        SaveFailed = saveFailed;
        ConfirmHandover = action == ExchangeAction.Handover;
        ConfirmReturn = action == ExchangeAction.ConfirmReturn;
        ReportReturn = action == ExchangeAction.ReportReturn;
        ConfirmEnd = action == ExchangeAction.End;
    }

    private static string? Notice(ExchangeActionOutcome outcome, ExchangeAction action) =>
        (outcome, action) switch
        {
            (ExchangeActionOutcome.Done, ExchangeAction.Message) => null,
            (ExchangeActionOutcome.Done, ExchangeAction.Propose) => "Terms proposed.",
            (ExchangeActionOutcome.Done, ExchangeAction.Accept) => "Terms agreed.",
            (ExchangeActionOutcome.Done, ExchangeAction.Decline) => "Proposal declined.",
            (ExchangeActionOutcome.Done, ExchangeAction.Withdraw) => "Proposal withdrawn.",
            (ExchangeActionOutcome.Done, ExchangeAction.Handover) => "Confirmation recorded.",
            (ExchangeActionOutcome.Done, ExchangeAction.Extend) => "Loan extended.",
            (ExchangeActionOutcome.Done, ExchangeAction.ReportReturn) => "Return reported.",
            (ExchangeActionOutcome.Done, ExchangeAction.ConfirmReturn) => "Return confirmed. The loan is closed.",
            (ExchangeActionOutcome.Done, _) => "Exchange ended.",
            (ExchangeActionOutcome.Ended, _) => "This exchange has ended.",
            (ExchangeActionOutcome.NoLongerActive, _) => "This exchange is no longer active.",
            (ExchangeActionOutcome.Replaced, _) => "This proposal was replaced. Check the latest terms.",
            (ExchangeActionOutcome.OnLoan, _) => "The item is on loan, so the exchange can't be cancelled. It ends when the Sharer confirms the return.",
            (_, ExchangeAction.Handover) => "The exchange changed. Check the current agreement before confirming.",
            (_, ExchangeAction.Extend or ExchangeAction.ConfirmReturn) => "The loan changed. Check it before trying again.",
            (_, ExchangeAction.End) => "The exchange changed. Check it before ending it.",
            _ => "The terms changed. Check the latest terms before proposing."
        };
}
