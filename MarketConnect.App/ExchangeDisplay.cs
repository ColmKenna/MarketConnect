using System.Globalization;
using MarketConnect.Data;
using MarketConnect.Domain;

namespace MarketConnect.App;

// Exchange pages share one wording for states, and name a party whose profile has gone as a former member.
public static class ExchangeDisplay
{
    public const string FormerMember = ExchangeRules.FormerMember;

    public static string Party(string? profileName) => profileName ?? FormerMember;

    public static string State(ExchangeState state) => state switch
    {
        ExchangeState.Negotiating => "Agreeing terms",
        ExchangeState.Agreed => "Agreed",
        ExchangeState.Abandoned => "Abandoned",
        ExchangeState.Cancelled => "Cancelled",
        ExchangeState.Closed => "No longer active",
        ExchangeState.Completed => "Completed",
        ExchangeState.OnLoan => "On loan",
        _ => state.ToString()
    };

    // Each term as a label and its wording. Fields that don't apply to the listing's kind are left out.
    public static IReadOnlyList<(string Label, string Value)> Terms(TermsProposal terms, OfferKind kind, string? unit)
    {
        List<(string, string)> fields = [("Handover on", RequestDisplay.Date(terms.HandoverOn))];
        if (kind == OfferKind.Item && terms.ReturnBy is { } returnBy) fields.Add(("Return by", RequestDisplay.Date(returnBy)));
        if (kind == OfferKind.Produce && terms.Quantity is { } quantity) fields.Add(("Quantity", Quantity(quantity, unit)));
        fields.Add(("In return", terms.InReturn ?? "Nothing in return"));
        return fields;
    }

    // The terms in one line, such as "Handover on 20 Dec 2026 · Return by 21 Dec 2026 · In return: a dozen eggs".
    public static string Line(TermsProposal terms, OfferKind kind, string? unit) =>
        string.Join(" · ", Terms(terms, kind, unit).Select(t => t switch
        {
            ("In return", _) when terms.InReturn is null => t.Value,
            ("Handover on" or "Return by", _) => $"{t.Label} {t.Value}",
            _ => $"{t.Label}: {t.Value}"
        }));

    // What a proposed change alters, such as "Return by: 21 Dec → 23 Dec".
    public static IReadOnlyList<string> Changes(TermsProposal agreed, TermsProposal proposed, OfferKind kind, string? unit)
    {
        List<string> changes = [];
        if (agreed.HandoverOn != proposed.HandoverOn)
            changes.Add($"Handover on: {Short(agreed.HandoverOn)} → {Short(proposed.HandoverOn)}");
        if (kind == OfferKind.Item && agreed.ReturnBy != proposed.ReturnBy)
            changes.Add($"Return by: {Short(agreed.ReturnBy)} → {Short(proposed.ReturnBy)}");
        if (kind == OfferKind.Produce && agreed.Quantity != proposed.Quantity)
            changes.Add($"Quantity: {Quantity(agreed.Quantity, unit)} → {Quantity(proposed.Quantity, unit)}");
        if (agreed.InReturn != proposed.InReturn)
            changes.Add($"In return: {agreed.InReturn ?? "nothing"} → {proposed.InReturn ?? "nothing"}");
        return changes.Count > 0 ? changes : ["No changes to the terms"];
    }

    private static string Short(DateOnly? date) =>
        date?.ToString("d MMM", CultureInfo.InvariantCulture) ?? "none";

    private static string Quantity(decimal? quantity, string? unit) =>
        quantity is { } q ? $"{q.ToString("0.###", CultureInfo.InvariantCulture)} {unit}".TrimEnd() : "none";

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
