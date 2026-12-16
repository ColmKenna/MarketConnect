using MarketConnect.Data;
using MarketConnect.Domain;

namespace MarketConnect.App;

// Exchange pages share one wording for states, and name a party whose profile has gone as a former member.
public static class ExchangeDisplay
{
    public const string FormerMember = "Former member";

    public static string Party(string? profileName) => profileName ?? FormerMember;

    public static string State(ExchangeState state) => state switch
    {
        ExchangeState.Negotiating => "Agreeing terms",
        ExchangeState.Agreed => "Agreed",
        ExchangeState.Abandoned => "Abandoned",
        ExchangeState.Cancelled => "Cancelled",
        ExchangeState.Closed => "No longer active",
        _ => state.ToString()
    };

    // The other party, from the viewer's side of the exchange.
    public static ExchangeParty Counterparty(ExchangeSummary exchange, Guid viewerId) =>
        exchange.SeekerId == viewerId
            ? new(exchange.SharerId, exchange.SharerName)
            : new(exchange.SeekerId, exchange.SeekerName);
}

// A party to an exchange. ProfileName is null when the profile no longer exists.
public sealed record ExchangeParty(Guid Id, string? ProfileName)
{
    public string Name => ExchangeDisplay.Party(ProfileName);
    public bool IsFormerMember => ProfileName == null;
}
