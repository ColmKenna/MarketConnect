using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace MarketConnect.Domain;

// Negotiating, Agreed and OnLoan are active and hold the listing. An item is OnLoan from the second handover
// confirmation until the Sharer confirms its return, which completes the exchange.
public enum ExchangeState { Negotiating = 0, Agreed = 1, Abandoned = 2, Cancelled = 3, Closed = 4, Completed = 5, OnLoan = 6 }

public enum ExchangeEndReason { PlansChanged = 0, NoLongerAvailable = 1, CouldNotAgree = 2, Other = 3 }

public enum ExchangeCloseCause { ListingUnavailable = 0, SeekerSuspended = 1, SharerSuspended = 2 }

public enum ProposalState { Pending = 0, Accepted = 1, Declined = 2, Withdrawn = 3, Replaced = 4 }

// The private arrangement a Sharer opens by accepting one request.
public sealed class Exchange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid ListingId { get; set; }
    // Keep historical quantities in the original unit after the listing becomes editable again.
    public string? ListingUnit { get; set; }
    public Guid SeekerId { get; set; }
    public Guid SharerId { get; set; }
    public ExchangeState State { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    public Guid? AgreedProposalId { get; set; }
    public DateTimeOffset? AgreedAt { get; set; }
    public Guid? FirstConfirmedById { get; set; }
    public DateTimeOffset? FirstConfirmedAt { get; set; }
    public DateTimeOffset? HandoverReminderAt { get; set; }
    // The loan of an item. DueOn is an Irish calendar date: the item is due by the end of that day.
    public DateTimeOffset? LoanStartedAt { get; set; }
    public DateOnly? DueOn { get; set; }
    // Set once per due date, so the clock reminds and flags each loan once. An extension clears both.
    public DateTimeOffset? DueReminderAt { get; set; }
    public DateTimeOffset? OverdueAt { get; set; }
    // The Seeker's statement that the item was given back. It closes nothing.
    public DateTimeOffset? ReturnReportedAt { get; set; }
    public DateTimeOffset? ReviewReminderAt { get; set; }
    public DateTimeOffset? ReviewsReleasedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public Guid? EndedById { get; set; }
    public ExchangeEndReason? EndReason { get; set; }
    [MaxLength(ExchangeRules.EndDetailMaxLength)] public string? EndDetail { get; set; }
    public ExchangeCloseCause? CloseCause { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

// One party's offered terms. Agreed terms are the last proposal the counterparty accepted.
public sealed class TermsProposal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExchangeId { get; set; }
    public Guid ProposedById { get; set; }
    public DateOnly HandoverOn { get; set; }
    public DateOnly? ReturnBy { get; set; }
    public decimal? Quantity { get; set; }
    [MaxLength(ExchangeRules.InReturnMaxLength)] public string? InReturn { get; set; }
    // True when proposed after agreement, so it changes terms already in force.
    public bool IsChange { get; set; }
    public ProposalState State { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
}

public sealed class ExchangeMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExchangeId { get; set; }
    public Guid AuthorId { get; set; }
    [MaxLength(ExchangeRules.MessageMaxLength)] public required string Body { get; set; }
    public DateTimeOffset SentAt { get; set; }
}

// Product rules agreed for M7. They don't vary by environment, so they aren't options.
public static class ExchangeRules
{
    public const decimal MaxQuantity = 999_999_999.999m;
    public static bool WholeUnits(string? unit) => unit is "individual items" or "bunches";
    public static bool ValidQuantity(decimal quantity, string? unit) =>
        quantity is > 0 and <= MaxQuantity && decimal.Round(quantity, 3) == quantity &&
        (!WholeUnits(unit) || quantity % 1 == 0);

    public const int MessageMaxLength = 2000;
    public const int InReturnMaxLength = 200;
    public const int EndDetailMaxLength = 300;
    // A handover date may be set up to this many days ahead, on the Irish calendar.
    public const int HandoverLatestDays = 90;
    // Shown for a party whose profile was erased, on the exchange page and to Moderators.
    public const string FormerMember = "Former member";

    // An active exchange holds its listing. The filtered unique index on Exchanges.ListingId must use the same states.
    public static IReadOnlyCollection<ExchangeState> ActiveStates { get; } =
        [ExchangeState.Negotiating, ExchangeState.Agreed, ExchangeState.OnLoan];

    public static Expression<Func<Exchange, bool>> IsActive { get; } = e => ActiveStates.Contains(e.State);

    // An item that may already be with the Seeker: on loan, or with one handover confirmation. It is tracked back to
    // its Sharer, so suspension and listing removal don't close the exchange.
    public static bool TrackedToReturn(ExchangeState state, Guid? firstConfirmedById, OfferKind kind) =>
        state == ExchangeState.OnLoan || (state == ExchangeState.Agreed && firstConfirmedById != null && kind == OfferKind.Item);

    // A loan is overdue from midnight Irish time after its due date until it is returned or extended.
    public static bool Overdue(ExchangeState state, DateOnly? dueOn, DateOnly today) =>
        state == ExchangeState.OnLoan && dueOn < today;

    public static Expression<Func<Exchange, bool>> IsOverdue(DateOnly today) =>
        e => e.State == ExchangeState.OnLoan && e.DueOn < today;

    public const int ReviewFeedbackMaxLength = 500;
    public const int ReviewMinScore = 1;
    public const int ReviewMaxScore = 5;
    public static readonly TimeSpan ReviewWindow = TimeSpan.FromDays(14);
    public static readonly TimeSpan ReviewReminderDelay = TimeSpan.FromDays(12);

    public static bool ReviewsPermitted(ExchangeState state) => state == ExchangeState.Completed;

    // Collected produce and returned items. Only those two paths complete an exchange, so a loan still open or an
    // exchange cancelled before handover never qualifies.
    public static bool ReviewEligible(ExchangeState state, DateTimeOffset? endedAt) =>
        ReviewsPermitted(state) && endedAt != null;
}
