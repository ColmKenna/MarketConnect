using MarketConnect.Domain;

namespace MarketConnect.App.Tests;

// The review rule is checked again in M8, when Completed is added and becomes the only state that permits a review.
[Trait("Story", "US-0062")]
public sealed class ExchangeRulesTests
{
    public static TheoryData<ExchangeState> States() => [.. Enum.GetValues<ExchangeState>()];

    [Theory, Trait("AC", "AC-7")]
    [MemberData(nameof(States))]
    public void ReviewsPermittedOnlyWhenCompleted(ExchangeState state) =>
        Assert.Equal(state == ExchangeState.Completed, ExchangeRules.ReviewsPermitted(state));
}
