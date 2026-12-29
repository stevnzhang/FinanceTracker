using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>What your rules set on one arriving charge; all empty when none matches</summary>
public sealed record RuleDecision(Guid? CategoryId = null, string? PayeeName = null, IgnoredFrom Ignore = IgnoredFrom.None)
{
    public static readonly RuleDecision None = new();
}

/// <summary>Your rules, loaded once to run over arriving charges</summary>
public sealed class RuleBook(IReadOnlyList<(CategorizationRule Rule, Guid? CategoryId, string? PayeeName)> oldestFirst)
{
    /// <summary>Each part comes from the newest matching rule that sets it</summary>
    public RuleDecision Decide(string? bankName, string payeeName, decimal amount, Guid accountId, DateOnly date) =>
        oldestFirst.Where(r => r.Rule.Matches(bankName, payeeName, amount, accountId, date))
            .Aggregate(RuleDecision.None, (decided, r) => new RuleDecision(
                r.CategoryId ?? decided.CategoryId, r.PayeeName ?? decided.PayeeName,
                r.Rule.Ignore == IgnoredFrom.None ? decided.Ignore : r.Rule.Ignore));
}

/// <summary>What the Ingestion module may ask of the ledger about your rules</summary>
public sealed class LedgerRules(AppDbContext db)
{
    public async Task<RuleBook> LoadAsync(CancellationToken ct)
    {
        var rules = await db.Set<CategorizationRule>().OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).ToListAsync(ct);
        // An archived category does nothing until you pick another
        var active = (await db.Set<Category>().Where(c => c.ArchivedAt == null).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
        var payeeIds = rules.Select(r => r.PayeeId).OfType<Guid>().ToList();
        var payees = await db.Set<Payee>().Where(p => payeeIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        return new RuleBook(rules.Select(r => (r,
            r.CategoryId is { } c && active.Contains(c) ? r.CategoryId : null,
            r.PayeeId is { } p ? payees.GetValueOrDefault(p) : null)).ToList());
    }
}
