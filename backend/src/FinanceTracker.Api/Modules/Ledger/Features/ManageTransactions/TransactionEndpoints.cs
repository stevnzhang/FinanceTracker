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

/// <summary>Exactly one of the two: the transaction to go just before, or the one to go just after</summary>
public sealed record MoveTransactionRequest(Guid? BeforeId, Guid? AfterId);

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
        transactions.MapPost("/{id:guid}/move", MoveTransaction).WithName("MoveTransaction");
    }

    /// <summary>By date, then by the saved order within each day; from and to are inclusive</summary>
    private static async Task<Ok<List<TransactionResponse>>> ListTransactions(
        AppDbContext db, Guid? accountId = null, DateOnly? from = null, DateOnly? to = null)
    {
        var transactions = await db.Set<Transaction>()
            .Include(t => t.AllLines)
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

    /// <summary>A drag and drop: puts the transaction just before or after the one it was dropped next to, even in a filtered list; returns the whole day in its new order</summary>
    private static async Task<Results<Ok<List<TransactionResponse>>, NotFound>> MoveTransaction(
        Guid id, MoveTransactionRequest request, AppDbContext db)
    {
        if (await db.Set<Transaction>().FindAsync(id) is not { } moving)
            return TypedResults.NotFound();

        var day = await db.Set<Transaction>().Include(t => t.AllLines).Where(t => t.Date == moving.Date).ToListAsync();
        Transaction.Move(day, moving, request.BeforeId, request.AfterId);
        await db.SaveChangesAsync();
        return TypedResults.Ok(day.OrderBy(t => t.DayOrder).Select(TransactionResponse.From).ToList());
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
