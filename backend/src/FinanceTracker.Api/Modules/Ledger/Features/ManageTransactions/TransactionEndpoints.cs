using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;

public sealed record LineResponse(Guid Id, Guid? CategoryId, decimal Amount);

public sealed record TransactionResponse(
    Guid Id, Guid AccountId, DateOnly Date, decimal Amount, Guid? PayeeId, string? Notes, decimal? OriginalAmount, string? OriginalCurrency,
    int DayOrder, Guid? TransferGroupId, Guid? TransferAccountId, List<LineResponse> Lines)
{
    public static TransactionResponse From(Transaction t) =>
        new(t.Id, t.AccountId, t.Date, t.Amount, t.PayeeId, t.Notes, t.OriginalAmount, t.OriginalCurrency,
            t.DayOrder, t.TransferGroupId, t.TransferAccountId, t.Lines.Select(l => new LineResponse(l.Id, l.CategoryId, l.Amount)).ToList());
}

public sealed record CreateTransactionRequest(
    Guid Id, Guid AccountId, DateOnly Date, decimal Amount, Guid? PayeeId, string? Notes, decimal? OriginalAmount, string? OriginalCurrency,
    List<LineInput> Lines);

public sealed record UpdateTransactionRequest(
    Guid AccountId, DateOnly Date, decimal Amount, Guid? PayeeId, string? Notes, decimal? OriginalAmount, string? OriginalCurrency,
    List<LineInput> Lines);

/// <summary>The transaction to go just before, or the one to go just after, on any day; with neither, the end of the given day</summary>
public sealed record MoveTransactionRequest(Guid? BeforeId, Guid? AfterId, DateOnly? Date = null);

/// <summary>The day it landed on, in its new order, and the move that puts it back where it was</summary>
public sealed record MoveTransactionResponse(List<TransactionResponse> Day, MoveTransactionRequest Undo);

public static class TransactionEndpoints
{
    public static void MapTransactionEndpoints(this IEndpointRouteBuilder api)
    {
        var transactions = api.MapGroup("/transactions").WithTags("Transactions");
        transactions.MapGet("", ListTransactions).WithName("ListTransactions");
        transactions.MapGet("/{id:guid}", GetTransaction).WithName("GetTransaction");
        transactions.MapPost("", CreateTransaction).WithName("CreateTransaction");
        transactions.MapPut("/{id:guid}", UpdateTransaction).WithName("UpdateTransaction");
        transactions.MapDelete("/{id:guid}", DeleteTransaction).WithName("DeleteTransaction");
        transactions.MapPost("/{id:guid}/restore", RestoreTransaction).WithName("RestoreTransaction");
        transactions.MapPost("/{id:guid}/move", MoveTransaction).WithName("MoveTransaction");
    }

    /// <summary>By date, then by the saved order within each day; from and to are inclusive</summary>
    private static async Task<Ok<List<TransactionResponse>>> ListTransactions(
        AppDbContext db, Guid? accountId = null, DateOnly? from = null, DateOnly? to = null)
    {
        var transactions = await db.Set<Transaction>()
            .Include(t => t.AllLines)
            .Where(t => !t.IsWaiting)
            .Where(t => accountId == null || t.AccountId == accountId)
            .Where(t => from == null || t.Date >= from)
            .Where(t => to == null || t.Date <= to)
            .OrderBy(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt)
            .AsSplitQuery()
            .ToListAsync();
        return TypedResults.Ok(transactions.Select(TransactionResponse.From).ToList());
    }

    private static async Task<Results<Ok<TransactionResponse>, NotFound>> GetTransaction(Guid id, AppDbContext db) =>
        await LedgerQueries.FindTransactionAsync(db, id) is { } transaction
            ? TypedResults.Ok(TransactionResponse.From(transaction))
            : TypedResults.NotFound();

    /// <summary>Safe to retry: sending the same id again returns the transaction already created; it goes to the end of its day</summary>
    private static async Task<Results<Created<TransactionResponse>, Ok<TransactionResponse>>> CreateTransaction(
        CreateTransactionRequest request, AppDbContext db)
    {
        if (await ClientIds.FindExistingAsync(db.Set<Transaction>(), request.Id) is { } existing)
            return TypedResults.Ok(TransactionResponse.From((await LedgerQueries.FindTransactionAsync(db, existing.Id))!));

        var details = await DetailsAsync(db, request.AccountId, request.Date, request.Amount, request.PayeeId, request.Notes,
            request.OriginalAmount, request.OriginalCurrency, request.Lines);
        var transaction = Transaction.CreateCategorized(request.Id, details, await LedgerQueries.CategoriesAsync(db),
            await LedgerQueries.NextDayOrderAsync(db, request.Date));
        db.Add(transaction);
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/transactions/{transaction.Id}", TransactionResponse.From(transaction));
    }

    private static async Task<Results<Ok<TransactionResponse>, NotFound>> UpdateTransaction(
        Guid id, UpdateTransactionRequest request, AppDbContext db, TimeProvider clock)
    {
        if (await LedgerQueries.FindTransactionAsync(db, id) is not { } transaction)
            return TypedResults.NotFound();

        var details = await DetailsAsync(db, request.AccountId, request.Date, request.Amount, request.PayeeId, request.Notes,
            request.OriginalAmount, request.OriginalCurrency, request.Lines);
        var currentAccount = await db.Set<Account>().SingleAsync(a => a.Id == transaction.AccountId);
        transaction.UpdateCategorized(currentAccount, details, await LedgerQueries.CategoriesAsync(db),
            await LedgerQueries.NextDayOrderAsync(db, request.Date), clock.GetUtcNow());
        await db.SaveChangesAsync();
        return TypedResults.Ok(TransactionResponse.From(transaction));
    }

    private static async Task<Results<NoContent, NotFound>> DeleteTransaction(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await LedgerQueries.FindTransactionAsync(db, id) is not { } transaction)
            return TypedResults.NotFound();

        var account = await db.Set<Account>().SingleAsync(a => a.Id == transaction.AccountId);
        transaction.Delete(account, await LedgerQueries.CategoriesAsync(db), clock.GetUtcNow());
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Undoes a delete: the same transaction comes back in its old place in its day; safe to repeat</summary>
    private static async Task<Results<Ok<TransactionResponse>, NotFound>> RestoreTransaction(Guid id, AppDbContext db)
    {
        if (await LedgerQueries.WithDeletedAsync(db, t => t.Id == id) is not [var transaction])
            return TypedResults.NotFound();

        var account = await db.Set<Account>().SingleOrDefaultAsync(a => a.Id == transaction.AccountId)
            ?? throw new LedgerRuleException("id", "Its account was deleted");
        if (transaction.DeletedAt is not null || transaction.IsTransfer)
        {
            transaction.Restore(account, await LedgerQueries.CategoriesAsync(db));
            await LedgerQueries.PutBackAsync(db, [transaction]);
            await db.SaveChangesAsync();
        }
        return TypedResults.Ok(TransactionResponse.From(transaction));
    }

    /// <summary>A drag and drop, even to another day, which changes the date; a transfer's two sides move as one</summary>
    private static async Task<Results<Ok<MoveTransactionResponse>, NotFound>> MoveTransaction(
        Guid id, MoveTransactionRequest request, AppDbContext db)
    {
        if (await LedgerQueries.FindTransactionAsync(db, id) is not { } dragged)
            return TypedResults.NotFound();

        // The side dragged goes first and the other side of a transfer right after it
        var moving = dragged.TransferGroupId is { } group
            ? (await db.Set<Transaction>().Include(t => t.AllLines).Where(t => t.TransferGroupId == group).ToListAsync()).OrderBy(t => t.Id != dragged.Id).ToList()
            : [dragged];
        var targetId = request.BeforeId ?? request.AfterId;
        var date = targetId is { } target
            ? (await db.Set<Transaction>().SingleOrDefaultAsync(t => t.Id == target && !t.IsWaiting))?.Date
                ?? throw new LedgerRuleException(request.BeforeId is null ? "afterId" : "beforeId", "That transaction doesn't exist")
            : request.Date ?? throw new LedgerRuleException("beforeId", "Send the transaction to go before or after, or a day");

        var undo = Transaction.PlaceOf(await db.Set<Transaction>().Where(t => t.Date == dragged.Date).ToListAsync(), moving);
        if (date != dragged.Date)
        {
            var accountIds = moving.Select(t => t.AccountId).ToList();
            var accounts = await db.Set<Account>().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
            var categories = await LedgerQueries.CategoriesAsync(db);
            foreach (var t in moving)
                t.MoveToDate(accounts[t.AccountId], categories, date);
        }
        var day = (await db.Set<Transaction>().Include(t => t.AllLines).Where(t => t.Date == date).ToListAsync()).Union(moving).ToList();
        Transaction.Move(day, moving, date, request.BeforeId, request.AfterId);
        await db.SaveChangesAsync();
        return TypedResults.Ok(new MoveTransactionResponse(
            day.Where(t => !t.IsWaiting).OrderBy(t => t.DayOrder).Select(TransactionResponse.From).ToList(),
            new MoveTransactionRequest(undo.BeforeId, undo.AfterId, undo.Date)));
    }

    private static async Task<TransactionDetails> DetailsAsync(
        AppDbContext db, Guid accountId, DateOnly date, decimal amount, Guid? payeeId, string? notes,
        decimal? originalAmount, string? originalCurrency, List<LineInput> lines)
    {
        var account = await db.Set<Account>().FindAsync(accountId)
            ?? throw new LedgerRuleException("accountId", "That account doesn't exist");
        var payee = payeeId is null
            ? null
            : await db.Set<Payee>().FindAsync(payeeId) ?? throw new LedgerRuleException("payeeId", "That payee doesn't exist");
        return new TransactionDetails(account, date, amount, payee, notes, OriginalAmount.From(originalAmount, originalCurrency), lines);
    }
}
