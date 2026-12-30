using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageRules;

/// <summary>A rule's conditions and what it sets; a payee name none of yours has is created</summary>
public sealed record RuleRequest(
    string? Keyword, decimal? Amount, Guid? AccountId, DateOnly? After, Guid? CategoryId, string? PayeeName, IgnoredFrom Ignore, NameMatch NameMatch = NameMatch.Contains,
    AmountMatch AmountMatch = AmountMatch.Equal, decimal? AmountTo = null, MoneyDirection Direction = MoneyDirection.Any, List<Guid>? TagIds = null)
{
    public void ApplyTo(CategorizationRule rule) =>
        rule.SetConditions(Keyword, Amount, AccountId, After, NameMatch, AmountMatch, AmountTo, Direction);
}

public sealed record CreateRuleRequest(Guid Id, RuleRequest Rule);

public sealed record RuleResponse(
    Guid Id, string? Keyword, NameMatch NameMatch, decimal? Amount, AmountMatch AmountMatch, decimal? AmountTo, MoneyDirection Direction,
    Guid? AccountId, DateOnly? After, Guid? CategoryId, Guid? PayeeId, string? PayeeName, IgnoredFrom Ignore,
    IReadOnlyList<Guid> TagIds);

/// <summary>Matches is every past charge the conditions find, Changes those saving would change, First the newest matches</summary>
public sealed record RulePreview(int Matches, int Changes, List<TransactionResponse> First);

public static class RuleEndpoints
{
    private const int PreviewRows = 100;

    public static void MapRuleEndpoints(this IEndpointRouteBuilder api)
    {
        var rules = api.MapGroup("/rules").WithTags("Rules");
        rules.MapGet("", ListRules).WithName("ListRules");
        rules.MapGet("/preview", PreviewRule).WithName("PreviewRule");
        rules.MapPost("", CreateRule).WithName("CreateRule");
        rules.MapPut("/{id:guid}", UpdateRule).WithName("UpdateRule");
        rules.MapDelete("/{id:guid}", DeleteRule).WithName("DeleteRule");
        rules.MapPost("/{id:guid}/restore", RestoreRule).WithName("RestoreRule");
    }

    /// <summary>Newest first, the order in which they win</summary>
    private static async Task<Ok<List<RuleResponse>>> ListRules(AppDbContext db)
    {
        var rules = await db.Set<CategorizationRule>().OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).ToListAsync();
        var names = await PayeeNamesAsync(db, rules);
        return TypedResults.Ok(rules.Select(r => Response(r, names)).ToList());
    }

    /// <summary>What saving would change, without changing anything; a GET, so it is never announced as a save</summary>
    private static async Task<Ok<RulePreview>> PreviewRule(
        AppDbContext db, string? keyword = null, decimal? amount = null, Guid? accountId = null, DateOnly? after = null,
        Guid? categoryId = null, string? payeeName = null, IgnoredFrom ignore = IgnoredFrom.None,
        NameMatch nameMatch = NameMatch.Contains, AmountMatch amountMatch = AmountMatch.Equal, decimal? amountTo = null,
        MoneyDirection direction = MoneyDirection.Any, Guid[]? tagIds = null)
    {
        var request = new RuleRequest(keyword, amount, accountId, after, categoryId, payeeName, ignore, nameMatch, amountMatch, amountTo, direction);
        var rule = CategorizationRule.Create(Guid.Empty);
        request.ApplyTo(rule);
        var category = await FindCategoryAsync(db, request.CategoryId);
        var (payee, _) = await FindPayeeAsync(db, request.PayeeName);

        var tags = await LiveAsync(db, tagIds);

        // Nothing is saved, so applying it only counts
        var matches = await MatchesAsync(db, rule);
        var first = matches.Take(PreviewRows).Select(TransactionResponse.From).ToList();
        var changes = matches.Count(t => t.ApplyRule(category is { IsArchived: false } ? category : null, payee, request.Ignore, tags));
        return TypedResults.Ok(new RulePreview(matches.Count, changes, first));
    }

    /// <summary>Saves the rule and changes every past match at once; safe to retry with the same id</summary>
    private static async Task<Ok<RuleResponse>> CreateRule(CreateRuleRequest request, AppDbContext db)
    {
        if (await ClientIds.FindExistingAsync(db.Set<CategorizationRule>(), request.Id) is { } existing)
            return TypedResults.Ok(Response(existing, await PayeeNamesAsync(db, [existing])));

        var rule = CategorizationRule.Create(request.Id);
        return TypedResults.Ok(await SaveAsync(db, rule, request.Rule, isNew: true));
    }

    private static async Task<Results<Ok<RuleResponse>, NotFound>> UpdateRule(Guid id, RuleRequest request, AppDbContext db)
    {
        if (await db.Set<CategorizationRule>().SingleOrDefaultAsync(r => r.Id == id) is not { } rule)
            return TypedResults.NotFound();

        return TypedResults.Ok(await SaveAsync(db, rule, request, isNew: false));
    }

    /// <summary>Charges it changed stay as they are</summary>
    private static async Task<Results<NoContent, NotFound>> DeleteRule(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<CategorizationRule>().SingleOrDefaultAsync(r => r.Id == id) is not { } rule)
            return TypedResults.NotFound();

        rule.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Undoes a delete without changing any charge</summary>
    private static async Task<Results<NoContent, NotFound>> RestoreRule(Guid id, AppDbContext db)
    {
        if (await db.Set<CategorizationRule>().IgnoreQueryFilters().SingleOrDefaultAsync(r => r.Id == id) is not { } rule)
            return TypedResults.NotFound();

        rule.DeletedAt = null;
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<RuleResponse> SaveAsync(AppDbContext db, CategorizationRule rule, RuleRequest request, bool isNew)
    {
        request.ApplyTo(rule);
        if (request.AccountId is { } accountId && !await db.Set<Account>().AnyAsync(a => a.Id == accountId))
            throw new LedgerRuleException("accountId", "That account doesn't exist");

        var category = await FindCategoryAsync(db, request.CategoryId);
        var (payee, created) = await FindPayeeAsync(db, request.PayeeName);
        await LedgerQueries.RefuseUnknownTagsAsync(db, request.TagIds, rule.TagIds);
        rule.SetEffects(category, payee, request.Ignore, request.TagIds);
        var tags = await LiveAsync(db, rule.TagIds);

        var matches = await MatchesAsync(db, rule);
        if (isNew && matches.Count == 0)
            throw new LedgerRuleException("keyword", "No transaction matches");
        if (isNew)
            db.Add(rule);
        if (created)
            db.Add(payee!);
        // An archived category does nothing until you pick another
        foreach (var transaction in matches)
            transaction.ApplyRule(category is { IsArchived: false } ? category : null, payee, request.Ignore, tags);

        db.ChangeSource = "Rule";
        await db.SaveChangesAsync();
        return Response(rule, await PayeeNamesAsync(db, [rule]));
    }

    /// <summary>
    /// The past charges a rule's conditions find, newest first, for both the preview and the save. Transfers, opening balances,
    /// adjustments, imports still waiting and anything in an archived account never match
    /// </summary>
    private static async Task<List<Transaction>> MatchesAsync(AppDbContext db, CategorizationRule rule)
    {
        var plain = rule.Keyword?.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        var pattern = rule.NameMatch == NameMatch.Exactly ? plain ?? "" : $"%{plain}%";
        var payees = db.Set<Payee>().Where(p => EF.Functions.ILike(p.Name, pattern, "\\")).Select(p => p.Id);
        var transfers = db.Set<Category>().Where(c => c.Kind == CategoryKind.Transfer).Select(c => (Guid?)c.Id);
        var (amount, accountId, after) = (rule.Amount, rule.AccountId, rule.After);

        var charges = LedgerQueries.Charges(db)
            .Include(t => t.AllLines)
            .Where(t => !t.AllLines.Any(l => transfers.Contains(l.CategoryId)))
            .Where(t => accountId == null || t.AccountId == accountId)
            .Where(t => after == null || t.Date > after);
        if (plain is not null)
            charges = charges.Where(t => (t.BankName != null && EF.Functions.ILike(t.BankName, pattern, "\\"))
                || (t.PayeeId != null && payees.Contains(t.PayeeId.Value)));
        if (rule.Direction != MoneyDirection.Any)
            charges = rule.Direction == MoneyDirection.Out ? charges.Where(t => t.Amount < 0) : charges.Where(t => t.Amount > 0);
        if (amount is not null)
            charges = rule.AmountMatch switch
            {
                AmountMatch.Between => charges.Where(t => Math.Abs(t.Amount) >= amount && Math.Abs(t.Amount) <= rule.AmountTo),
                AmountMatch.Less => charges.Where(t => Math.Abs(t.Amount) < amount),
                AmountMatch.Greater => charges.Where(t => Math.Abs(t.Amount) > amount),
                _ => charges.Where(t => Math.Abs(t.Amount) == amount),
            };

        return await charges
            .OrderByDescending(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .AsSplitQuery()
            .ToListAsync();
    }

    // A rule's deleted tags do nothing
    private static async Task<List<Guid>> LiveAsync(AppDbContext db, Guid[]? ids) =>
        ids is null ? [] : (await db.Set<Tag>().Where(t => ids.Contains(t.Id)).Select(t => t.Id).ToListAsync()).OrderBy(id => Array.IndexOf(ids, id)).ToList();

    private static async Task<Category?> FindCategoryAsync(AppDbContext db, Guid? id) =>
        id is null
            ? null
            : await db.Set<Category>().FindAsync(id) ?? throw new LedgerRuleException("categoryId", "That category doesn't exist");

    // Names are unique ignoring case, so an archived one comes back and a merged one stands for the payee it went into
    private static async Task<(Payee? Payee, bool IsNew)> FindPayeeAsync(AppDbContext db, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (null, false);
        var cleaned = Names.Clean(name, "payeeName");
        var all = await db.Set<Payee>().ToListAsync();
        var payee = all.FirstOrDefault(p => string.Equals(p.Name, cleaned, StringComparison.OrdinalIgnoreCase));
        if (payee is null)
            return (Payee.Create(Guid.CreateVersion7(), cleaned, null), true);
        while (payee.MergedIntoId is { } into)
            payee = all.Single(p => p.Id == into);
        if (payee.IsArchived)
            payee.Restore();
        return (payee, false);
    }

    private static async Task<Dictionary<Guid, string>> PayeeNamesAsync(AppDbContext db, IReadOnlyCollection<CategorizationRule> rules)
    {
        var ids = rules.Select(r => r.PayeeId).OfType<Guid>().ToList();
        return await db.Set<Payee>().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name);
    }

    private static RuleResponse Response(CategorizationRule r, IReadOnlyDictionary<Guid, string> payees) =>
        new(r.Id, r.Keyword, r.NameMatch, r.Amount, r.AmountMatch, r.AmountTo, r.Direction, r.AccountId, r.After, r.CategoryId, r.PayeeId,
            r.PayeeId is { } id ? payees.GetValueOrDefault(id) : null, r.Ignore, r.TagIds);
}
