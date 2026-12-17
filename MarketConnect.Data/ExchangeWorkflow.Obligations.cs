using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

// What M2's account deletion must refuse on: obligations to another Member that are still open.
public enum ObligationKind { Exchange }

public sealed record MemberObligation(ObligationKind Kind, Guid Id, string ListingTitle, string Counterparty, string Path);

public sealed partial class ExchangeWorkflow
{
    // Each active exchange (Negotiating, Agreed or OnLoan) in which the Member is either party, oldest first. Ended exchanges
    // and open requests don't block deletion. A read without locks: M2 owns the interlock that stops an exchange
    // opening while a deletion is being accepted.
    public async Task<IReadOnlyList<MemberObligation>> ObligationsForMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var rows = await (from e in db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive)
                          where e.SeekerId == memberId || e.SharerId == memberId
                          join l in db.Listings on e.ListingId equals l.Id
                          join p in db.Profiles on (e.SeekerId == memberId ? e.SharerId : e.SeekerId) equals p.Id into others
                          from other in others.DefaultIfEmpty()
                          orderby e.OpenedAt, e.Id
                          select new { e.Id, l.Title, Counterparty = other == null ? null : other.ProfileName })
            .ToListAsync(ct);
        return rows.Select(r => new MemberObligation(ObligationKind.Exchange, r.Id, r.Title,
            r.Counterparty ?? ExchangeRules.FormerMember, $"/Exchanges/Details/{r.Id}")).ToList();
    }
}
