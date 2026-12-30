using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>What your rules set on one arriving charge; all empty when none matches</summary>
public sealed record RuleDecision(Guid? CategoryId = null, string? PayeeName = null, IgnoredFrom Ignore = IgnoredFrom.None,
    IReadOnlyList<Guid>? TagIds = null)
{
    public static readonly RuleDecision None = new();

    /// <summary>Compares the tags themselves, as a record would only compare the two lists by reference</summary>
    public bool SameAs(RuleDecision other) =>
        this with { TagIds = null } == other with { TagIds = null } && (TagIds ?? []).ToHashSet().SetEquals(other.TagIds ?? []);
}

/// <summary>Your rules, loaded once to run over arriving charges</summary>
public sealed class RuleBook(IReadOnlyList<(CategorizationRule Rule, Guid? CategoryId, string? PayeeName, Guid[] TagIds)> oldestFirst)
{
    /// <summary>Each part comes from the newest matching rule that sets it, except that the tags of all of them add up</summary>
    public RuleDecision Decide(string? bankName, string payeeName, decimal amount, Guid accountId, DateOnly date) =>
        oldestFirst.Where(r => r.Rule.Matches(bankName, payeeName, amount, accountId, date))
            .Aggregate(RuleDecision.None, (decided, r) => new RuleDecision(
                r.CategoryId ?? decided.CategoryId, r.PayeeName ?? decided.PayeeName,
                r.Rule.Ignore == IgnoredFrom.None ? decided.Ignore : r.Rule.Ignore,
                [.. (decided.TagIds ?? []).Union(r.TagIds)]));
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
        // A deleted tag does nothing
        var tags = (await db.Set<Tag>().Select(t => t.Id).ToListAsync(ct)).ToHashSet();
        return new RuleBook(rules.Select(r => (r,
            r.CategoryId is { } c && active.Contains(c) ? r.CategoryId : null,
            r.PayeeId is { } p ? payees.GetValueOrDefault(p) : null,
            r.TagIds.Where(tags.Contains).ToArray())).ToList());
    }
}
