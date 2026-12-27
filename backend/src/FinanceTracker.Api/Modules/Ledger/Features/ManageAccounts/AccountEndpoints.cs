using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;

/// <summary>An account; BankBalance is set while a bank is connected, and is then its balance; Label is its name, with the last 4 digits when another account has the same name; the opening balance and its date are set only when it is tracked by transactions; one with history can only be archived, not deleted</summary>
public sealed record AccountResponse(
    Guid Id, string Name, string Label, AccountType Type, AccountClass Class, string? Institution, string Currency,
    bool CountsAsSaving, bool ManualOnly, TrackedBy TrackedBy, bool Archived, decimal? OpeningBalance, DateOnly? OpeningDate,
    string? LastFour, bool HasHistory, DateOnly? OldestTransactionDate, decimal? BankBalance = null)
{
    public static AccountResponse From(Account a, string label, Transaction? opening, bool hasHistory, DateOnly? oldest) =>
        new(a.Id, a.Name, label, a.Type, a.Class, a.Institution, a.Currency, a.CountsAsSaving, a.ManualOnly, a.TrackedBy, a.ArchivedAt is not null,
            opening?.Amount, opening?.Date, a.LastFour, hasHistory, oldest, a.BankBalance);
}

/// <summary>Id makes a retry safe; Balance is signed as stored, so what a card owes is negative</summary>
public sealed record AdjustBalanceRequest(Guid Id, decimal Balance);

public sealed record AdjustmentResponse(Guid Id, decimal Amount);

/// <summary>Every open account, first to last</summary>
public sealed record ReorderAccountsRequest(List<Guid> Ids);

public sealed record CreateAccountRequest(
    Guid Id, string Name, AccountType Type, AccountClass Class, string? Institution, string Currency,
    bool CountsAsSaving, bool ManualOnly, TrackedBy TrackedBy, decimal? OpeningBalance, DateOnly? OpeningDate, string? LastFour = null);

public sealed record UpdateAccountRequest(
    string Name, AccountType Type, AccountClass Class, string? Institution, bool CountsAsSaving, bool ManualOnly, TrackedBy TrackedBy,
    decimal? OpeningBalance, DateOnly? OpeningDate, string? LastFour = null);

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder api)
    {
        var accounts = api.MapGroup("/accounts").WithTags("Accounts");
        accounts.MapGet("", ListAccounts).WithName("ListAccounts");
        accounts.MapGet("/{id:guid}", GetAccount).WithName("GetAccount");
        accounts.MapPost("", CreateAccount).WithName("CreateAccount");
        accounts.MapPut("/{id:guid}", UpdateAccount).WithName("UpdateAccount");
        accounts.MapPut("/order", ReorderAccounts).WithName("ReorderAccounts");
        accounts.MapPost("/{id:guid}/archive", ArchiveAccount).WithName("ArchiveAccount");
        accounts.MapPost("/{id:guid}/restore", RestoreAccount).WithName("RestoreAccount");
        accounts.MapDelete("/{id:guid}", DeleteAccount).WithName("DeleteAccount");
        accounts.MapPost("/{id:guid}/start-before-history", StartBeforeHistory).WithName("StartBeforeHistory");
        accounts.MapPost("/{id:guid}/adjust", AdjustBalance).WithName("AdjustBalance");
    }

    private static async Task<Ok<List<AccountResponse>>> ListAccounts(AppDbContext db, bool includeArchived = false)
    {
        var accounts = await db.Set<Account>()
            .Where(a => includeArchived || a.ArchivedAt == null)
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Name)
            .ToListAsync();
        var ids = accounts.Select(a => a.Id).ToList();
        var openings = await LedgerQueries.OpeningBalancesAsync(db, ids);
        var withHistory = await LedgerQueries.AccountsWithHistoryAsync(db, ids);
        var oldest = await LedgerQueries.OldestTransactionDatesAsync(db, ids);
        var labels = await LedgerQueries.AccountLabelsAsync(db);
        return TypedResults.Ok(accounts.Select(a => AccountResponse.From(a, labels[a.Id], openings.GetValueOrDefault(a.Id), withHistory.Contains(a.Id),
            oldest.TryGetValue(a.Id, out var date) ? date : null)).ToList());
    }

    private static async Task<Results<Ok<AccountResponse>, NotFound>> GetAccount(Guid id, AppDbContext db) =>
        await db.Set<Account>().FindAsync(id) is { } account
            ? TypedResults.Ok(await ResponseAsync(db, account))
            : TypedResults.NotFound();

    /// <summary>Safe to retry: sending the same id again returns the account already created; an account tracked by transactions starts with its opening balance</summary>
    private static async Task<Results<Created<AccountResponse>, Ok<AccountResponse>>> CreateAccount(CreateAccountRequest request, AppDbContext db)
    {
        if (await ClientIds.FindExistingAsync(db.Set<Account>(), request.Id) is { } existing)
            return TypedResults.Ok(await ResponseAsync(db, existing));

        var account = Account.Create(request.Id, new AccountDetails(request.Name, request.Type, request.Class, request.Institution,
            request.CountsAsSaving, request.ManualOnly, request.TrackedBy, request.LastFour), request.Currency);
        var opening = Account.CheckOpeningBalance(account.TrackedBy, request.OpeningBalance, request.OpeningDate);
        account.MoveTo((await db.Set<Account>().MaxAsync(a => (int?)a.SortOrder) ?? -1) + 1);
        db.Add(account);
        if (opening is not null)
        {
            db.Add(Transaction.CreateOpeningBalance(Guid.CreateVersion7(), account, opening,
                await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.OpeningBalance), await LedgerQueries.NextDayOrderAsync(db, opening.Date)));
        }
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/accounts/{account.Id}", await ResponseAsync(db, account));
    }

    /// <summary>Switching to balance tracking removes the opening balance; switching to transaction tracking adds one</summary>
    private static async Task<Results<Ok<AccountResponse>, NotFound>> UpdateAccount(
        Guid id, UpdateAccountRequest request, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Account>().FindAsync(id) is not { } account)
            return TypedResults.NotFound();

        var current = (await LedgerQueries.OpeningBalancesAsync(db, [id])).GetValueOrDefault(id);
        var openingId = current?.Id ?? Guid.Empty;
        var hasTransactions = await db.Set<Transaction>().AnyAsync(t => t.AccountId == id && t.Id != openingId);
        var startsTracking = account.TrackedBy == TrackedBy.Balance && request.TrackedBy == TrackedBy.Transactions;
        account.Update(new AccountDetails(request.Name, request.Type, request.Class, request.Institution,
            request.CountsAsSaving, request.ManualOnly, request.TrackedBy, request.LastFour), hasTransactions);

        var opening = Account.CheckOpeningBalance(account.TrackedBy, request.OpeningBalance, request.OpeningDate);
        if (opening is null)
        {
            current?.DeleteOpeningBalance(clock.GetUtcNow());
            current = null;
        }
        else if (current is null)
        {
            current = Transaction.CreateOpeningBalance(Guid.CreateVersion7(), account, opening,
                await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.OpeningBalance),
                await LedgerQueries.NextDayOrderAsync(db, opening.Date));
            db.Add(current);
            if (startsTracking)
                await AddPastTransfersAsync(db, account, current);
        }
        else
        {
            current.UpdateOpeningBalance(account, opening, await LedgerQueries.NextDayOrderAsync(db, opening.Date));
        }
        await db.SaveChangesAsync();
        return TypedResults.Ok(await ResponseAsync(db, account));
    }

    // The entered balance already holds every transfer up to its date, so those come off the opening balance
    private static async Task AddPastTransfersAsync(AppDbContext db, Account account, Transaction opening)
    {
        var others = await db.Set<Transaction>().Where(t => t.TransferAccountId == account.Id && !t.IsWaiting)
            .OrderBy(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ToListAsync();
        var added = new List<Transaction>();
        foreach (var other in others)
            added.Add(await LedgerQueries.AddOtherSideAsync(db, other, account));

        var held = added.Where(t => t.Date <= opening.Date).ToList();
        if (held.Count == 0)
            return;
        var (oldest, sum) = (held.Min(t => t.Date), held.Sum(t => t.Amount));
        if (oldest < opening.Date)
            opening.StartBeforeHistory(account, oldest, sum, await LedgerQueries.NextDayOrderWithPendingAsync(db, oldest.AddDays(-1)));
        else
            opening.UpdateOpeningBalance(account, new OpeningBalance(opening.Amount - sum, opening.Date), opening.DayOrder);
    }

    /// <summary>Saves the order you put the open accounts in; a list that isn't exactly those accounts is refused, as it is out of date</summary>
    private static async Task<NoContent> ReorderAccounts(ReorderAccountsRequest request, AppDbContext db)
    {
        var open = await db.Set<Account>().Where(a => a.ArchivedAt == null).ToDictionaryAsync(a => a.Id);
        if (request.Ids is not { } ids || ids.Count != open.Count || !open.Keys.ToHashSet().SetEquals(ids))
            throw new LedgerRuleException("ids", "Your accounts changed since this page loaded; reload and try again");

        for (var i = 0; i < ids.Count; i++)
            open[ids[i]].MoveTo(i);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Only an account whose balance is zero can be archived; its history stays in reports</summary>
    /// <summary>Imports still waiting for review are removed with it</summary>
    private static async Task<Results<Ok<AccountResponse>, NotFound>> ArchiveAccount(
        Guid id, AppDbContext db, LedgerImports imports, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Set<Account>().FindAsync([id], ct) is not { } account)
            return TypedResults.NotFound();

        var now = clock.GetUtcNow();
        var waiting = await db.Set<Transaction>().Where(t => t.AccountId == id && t.IsWaiting).Select(t => t.Id).ToListAsync(ct);
        await imports.RemoveImportedAsync(waiting, now, ct);
        account.Archive(account.BankBalance ?? await db.Set<Transaction>().Where(t => t.AccountId == id && !t.IsWaiting).SumAsync(t => t.Amount, ct), now);
        await db.SaveChangesAsync();
        return TypedResults.Ok(await ResponseAsync(db, account));
    }

    /// <summary>The imports removed when it was archived come back to be reviewed</summary>
    private static async Task<Results<Ok<AccountResponse>, NotFound>> RestoreAccount(Guid id, AppDbContext db, LedgerImports imports, CancellationToken ct)
    {
        if (await db.Set<Account>().FindAsync([id], ct) is not { } account)
            return TypedResults.NotFound();

        if (account.ArchivedAt is { } archivedAt)
        {
            account.Restore();
            var removed = await db.Set<Transaction>().IgnoreQueryFilters()
                .Where(t => t.AccountId == id && t.IsWaiting && t.DeletedAt == archivedAt).Select(t => t.Id).ToListAsync(ct);
            await imports.RestoreImportedAsync(removed, archivedAt, ct);
        }
        await db.SaveChangesAsync();
        return TypedResults.Ok(await ResponseAsync(db, account));
    }

    /// <summary>Removes an account added by mistake; one with any transaction besides its opening balance can only be archived</summary>
    private static async Task<Results<NoContent, NotFound>> DeleteAccount(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Account>().FindAsync(id) is not { } account)
            return TypedResults.NotFound();

        var opening = (await LedgerQueries.OpeningBalancesAsync(db, [id])).GetValueOrDefault(id);
        var hasHistory = (await LedgerQueries.AccountsWithHistoryAsync(db, [id])).Contains(id);
        var now = clock.GetUtcNow();
        account.Delete(hasHistory, now);
        opening?.DeleteOpeningBalance(now);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Moves the start before the oldest confirmed transaction so imported history isn't counted twice</summary>
    private static async Task<Results<Ok<AccountResponse>, NotFound>> StartBeforeHistory(Guid id, AppDbContext db)
    {
        if (await db.Set<Account>().FindAsync(id) is not { } account)
            return TypedResults.NotFound();

        var opening = (await LedgerQueries.OpeningBalancesAsync(db, [id])).GetValueOrDefault(id)
            ?? throw new LedgerRuleException("id", "Only accounts tracked by transactions have a start");
        DateOnly? oldest = (await LedgerQueries.OldestTransactionDatesAsync(db, [id])).TryGetValue(id, out var date) ? date : null;
        var before = await db.Set<Transaction>()
            .Where(t => t.AccountId == id && !t.IsWaiting && t.Id != opening.Id && t.Date < opening.Date)
            .SumAsync(t => t.Amount);
        opening.StartBeforeHistory(account, oldest, before, await LedgerQueries.NextDayOrderAsync(db, (oldest ?? opening.Date).AddDays(-1)));
        await db.SaveChangesAsync();
        return TypedResults.Ok(await ResponseAsync(db, account));
    }

    /// <summary>Adds a balance adjustment dated today for the gap to the real balance; safe to retry with the same id</summary>
    private static async Task<Results<Ok<AdjustmentResponse>, NotFound>> AdjustBalance(
        Guid id, AdjustBalanceRequest request, AppDbContext db, TimeProvider clock)
    {
        if (await ClientIds.FindExistingAsync(db.Set<Transaction>(), request.Id) is { } existing)
            return TypedResults.Ok(new AdjustmentResponse(existing.Id, existing.Amount));
        if (await db.Set<Account>().FindAsync(id) is not { } account)
            return TypedResults.NotFound();
        if (account.BankBalance is not null)
            throw new LedgerRuleException("balance", "Your bank sets this balance");

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var balanceToday = await db.Set<Transaction>().Where(t => t.AccountId == id && !t.IsWaiting && t.Date <= today).SumAsync(t => t.Amount);
        var adjustment = Transaction.CreateBalanceAdjustment(request.Id, account, request.Balance, balanceToday, today,
            await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.BalanceAdjustment), await LedgerQueries.NextDayOrderAsync(db, today));
        db.Add(adjustment);
        await db.SaveChangesAsync();
        return TypedResults.Ok(new AdjustmentResponse(adjustment.Id, adjustment.Amount));
    }

    private static async Task<AccountResponse> ResponseAsync(AppDbContext db, Account account) =>
        AccountResponse.From(account, (await LedgerQueries.AccountLabelsAsync(db))[account.Id],
            (await LedgerQueries.OpeningBalancesAsync(db, [account.Id])).GetValueOrDefault(account.Id),
            (await LedgerQueries.AccountsWithHistoryAsync(db, [account.Id])).Contains(account.Id),
            (await LedgerQueries.OldestTransactionDatesAsync(db, [account.Id])).TryGetValue(account.Id, out var oldest) ? oldest : null);
}
