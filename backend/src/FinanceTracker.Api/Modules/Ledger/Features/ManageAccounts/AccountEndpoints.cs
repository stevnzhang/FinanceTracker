using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;

/// <summary>An account; the opening balance and its date are set only when it is tracked by transactions; one with history can only be archived, not deleted</summary>
public sealed record AccountResponse(
    Guid Id, string Name, AccountType Type, AccountClass Class, string? Institution, string Currency,
    bool CountsAsSaving, bool ManualOnly, TrackedBy TrackedBy, bool Archived, decimal? OpeningBalance, DateOnly? OpeningDate,
    string? LastFour, bool HasHistory)
{
    public static AccountResponse From(Account a, Transaction? opening, bool hasHistory) =>
        new(a.Id, a.Name, a.Type, a.Class, a.Institution, a.Currency, a.CountsAsSaving, a.ManualOnly, a.TrackedBy, a.ArchivedAt is not null,
            opening?.Amount, opening?.Date, a.LastFour, hasHistory);
}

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
        accounts.MapPost("/{id:guid}/archive", ArchiveAccount).WithName("ArchiveAccount");
        accounts.MapPost("/{id:guid}/restore", RestoreAccount).WithName("RestoreAccount");
        accounts.MapDelete("/{id:guid}", DeleteAccount).WithName("DeleteAccount");
    }

    private static async Task<Ok<List<AccountResponse>>> ListAccounts(AppDbContext db, bool includeArchived = false)
    {
        var accounts = await db.Set<Account>()
            .Where(a => includeArchived || a.ArchivedAt == null)
            .OrderBy(a => a.Name)
            .ToListAsync();
        var ids = accounts.Select(a => a.Id).ToList();
        var openings = await LedgerQueries.OpeningBalancesAsync(db, ids);
        var withHistory = await LedgerQueries.AccountsWithHistoryAsync(db, ids);
        return TypedResults.Ok(accounts.Select(a => AccountResponse.From(a, openings.GetValueOrDefault(a.Id), withHistory.Contains(a.Id))).ToList());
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
        db.Add(account);
        Transaction? openingTransaction = null;
        if (opening is not null)
        {
            openingTransaction = Transaction.CreateOpeningBalance(Guid.CreateVersion7(), account, opening,
                await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.OpeningBalance), await LedgerQueries.NextDayOrderAsync(db, opening.Date));
            db.Add(openingTransaction);
        }
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/accounts/{account.Id}", AccountResponse.From(account, openingTransaction, hasHistory: false));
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
        }
        else
        {
            current.UpdateOpeningBalance(account, opening, await LedgerQueries.NextDayOrderAsync(db, opening.Date));
        }
        await db.SaveChangesAsync();
        return TypedResults.Ok(await ResponseAsync(db, account));
    }

    /// <summary>Only an account whose balance is zero can be archived; its history stays in reports</summary>
    private static async Task<Results<Ok<AccountResponse>, NotFound>> ArchiveAccount(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Account>().FindAsync(id) is not { } account)
            return TypedResults.NotFound();

        account.Archive(await db.Set<Transaction>().Where(t => t.AccountId == id && !t.IsWaiting).SumAsync(t => t.Amount), clock.GetUtcNow());
        await db.SaveChangesAsync();
        return TypedResults.Ok(await ResponseAsync(db, account));
    }

    private static async Task<Results<Ok<AccountResponse>, NotFound>> RestoreAccount(Guid id, AppDbContext db)
    {
        if (await db.Set<Account>().FindAsync(id) is not { } account)
            return TypedResults.NotFound();

        account.Restore();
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

    private static async Task<AccountResponse> ResponseAsync(AppDbContext db, Account account) =>
        AccountResponse.From(account, (await LedgerQueries.OpeningBalancesAsync(db, [account.Id])).GetValueOrDefault(account.Id),
            (await LedgerQueries.AccountsWithHistoryAsync(db, [account.Id])).Contains(account.Id));
}
