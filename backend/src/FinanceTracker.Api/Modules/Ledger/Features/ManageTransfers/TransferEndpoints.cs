using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;

/// <summary>A transfer as entered, plus its legs: one in each account tracked by transactions</summary>
public sealed record TransferResponse(
    Guid Id, Guid FromAccountId, Guid ToAccountId, DateOnly Date, decimal Amount, string? Notes, List<TransactionResponse> Legs)
{
    public static TransferResponse From(Guid id, IReadOnlyList<Transaction> legs)
    {
        var leg = legs.OrderBy(l => l.Amount).First();
        var (from, to) = leg.Amount < 0 ? (leg.AccountId, leg.TransferAccountId!.Value) : (leg.TransferAccountId!.Value, leg.AccountId);
        return new(id, from, to, leg.Date, Math.Abs(leg.Amount), leg.Notes,
            legs.OrderBy(l => l.Amount).Select(TransactionResponse.From).ToList());
    }
}

public sealed record CreateTransferRequest(Guid Id, Guid FromAccountId, Guid ToAccountId, DateOnly Date, decimal Amount, string? Notes);

/// <summary>A date moves both sides to it, unless ToDate gives the side money goes to its own; without a date each side keeps the one it has</summary>
public sealed record UpdateTransferRequest(
    Guid FromAccountId, Guid ToAccountId, DateOnly? Date, decimal Amount, string? Notes, DateOnly? ToDate = null);

/// <summary>The transfer as saved, and the update that puts back what it was, each side on its own date</summary>
public sealed record UpdateTransferResponse(TransferResponse Transfer, UpdateTransferRequest Undo);

public static class TransferEndpoints
{
    public static void MapTransferEndpoints(this IEndpointRouteBuilder api)
    {
        var transfers = api.MapGroup("/transfers").WithTags("Transfers");
        transfers.MapGet("/{id:guid}", GetTransfer).WithName("GetTransfer");
        transfers.MapPost("", CreateTransfer).WithName("CreateTransfer");
        transfers.MapPut("/{id:guid}", UpdateTransfer).WithName("UpdateTransfer");
        transfers.MapDelete("/{id:guid}", DeleteTransfer).WithName("DeleteTransfer");
        transfers.MapPost("/{id:guid}/restore", RestoreTransfer).WithName("RestoreTransfer");
    }

    private static async Task<Results<Ok<TransferResponse>, NotFound>> GetTransfer(Guid id, AppDbContext db) =>
        await LegsAsync(db, id) is { Count: > 0 } legs
            ? TypedResults.Ok(TransferResponse.From(id, legs))
            : TypedResults.NotFound();

    /// <summary>Safe to retry: sending the same id again returns the transfer already created</summary>
    private static async Task<Results<Created<TransferResponse>, Ok<TransferResponse>>> CreateTransfer(
        CreateTransferRequest request, AppDbContext db, TimeProvider clock)
    {
        if (request.Id == Guid.Empty)
            throw new LedgerRuleException("id", "Send a new id for the record");
        var earlier = await db.Set<Transaction>().IgnoreQueryFilters().Where(t => t.TransferGroupId == request.Id).ToListAsync();
        if (earlier.Any(t => t.DeletedAt is null))
            return TypedResults.Ok(TransferResponse.From(request.Id, await LegsAsync(db, request.Id)));
        if (earlier.Count > 0)
            throw new LedgerRuleException("id", "That id belonged to a deleted record; send a new one");

        var details = await DetailsAsync(db, request.FromAccountId, request.ToAccountId, request.Date, request.Date, request.Amount, request.Notes);
        var legs = Transfer.Apply(request.Id, [], new Dictionary<Guid, Account>(), details,
            await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.Transfer),
            await LedgerQueries.NextDayOrderAsync(db, request.Date), clock.GetUtcNow());
        db.AddRange(legs);
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/transfers/{request.Id}", TransferResponse.From(request.Id, legs));
    }

    /// <summary>Changing an account can add or remove a leg, since only accounts tracked by transactions have one</summary>
    private static async Task<Results<Ok<UpdateTransferResponse>, NotFound>> UpdateTransfer(
        Guid id, UpdateTransferRequest request, AppDbContext db, TimeProvider clock)
    {
        if (await LegsAsync(db, id) is not { Count: > 0 } legs)
            return TypedResults.NotFound();

        var before = TransferResponse.From(id, legs);
        var undo = new UpdateTransferRequest(before.FromAccountId, before.ToAccountId, before.Date, before.Amount, before.Notes, before.Legs[^1].Date);
        var details = await DetailsAsync(db, request.FromAccountId, request.ToAccountId, request.Date, request.ToDate ?? request.Date, request.Amount, request.Notes);
        // After everything on any day a side can land on, so a side that changes day goes to the end of it
        var nextDayOrder = 0;
        foreach (var day in legs.Select(l => (DateOnly?)l.Date).Append(details.FromDate).Append(details.ToDate).OfType<DateOnly>().Distinct())
            nextDayOrder = Math.Max(nextDayOrder, await LedgerQueries.NextDayOrderAsync(db, day));
        var added = Transfer.Apply(id, legs, await LegAccountsAsync(db, legs), details,
            await LedgerQueries.BuiltInCategoryAsync(db, CategoryRole.Transfer),
            nextDayOrder, clock.GetUtcNow());
        db.AddRange(added);
        await db.SaveChangesAsync();
        return TypedResults.Ok(new UpdateTransferResponse(
            TransferResponse.From(id, legs.Concat(added).Where(l => l.DeletedAt is null).ToList()), undo));
    }

    /// <summary>Deletes every leg, so a transfer never ends up half recorded</summary>
    private static async Task<Results<NoContent, NotFound>> DeleteTransfer(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await LegsAsync(db, id) is not { Count: > 0 } legs)
            return TypedResults.NotFound();

        var accounts = await LegAccountsAsync(db, legs);
        // One time for both legs, so undoing the delete knows they went together
        var now = clock.GetUtcNow();
        foreach (var leg in legs)
            leg.DeleteLeg(accounts[leg.AccountId], now);
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Undoes a delete: both legs come back together in their old place; safe to repeat</summary>
    private static async Task<Results<Ok<TransferResponse>, NotFound>> RestoreTransfer(Guid id, AppDbContext db)
    {
        var all = await LedgerQueries.WithDeletedAsync(db, t => t.TransferGroupId == id);
        if (all.Count == 0)
            return TypedResults.NotFound();
        if (all.Any(l => l.DeletedAt is null))
            return TypedResults.Ok(TransferResponse.From(id, all.Where(l => l.DeletedAt is null).ToList()));

        // Legs removed earlier by an edit stay removed; only those deleted with the transfer come back
        var deletedAt = all.Max(l => l.DeletedAt);
        var legs = all.Where(l => l.DeletedAt == deletedAt).ToList();
        var accounts = await LegAccountsAsync(db, legs);
        foreach (var leg in legs)
            leg.RestoreLeg(accounts.GetValueOrDefault(leg.AccountId) ?? throw new LedgerRuleException("id", "Its account was deleted"));
        foreach (var day in legs.GroupBy(l => l.Date))
            await LedgerQueries.PutBackAsync(db, day.ToList());
        // The other account may have started being tracked since the delete
        if (legs is [var only] && await db.Set<Account>().FindAsync(only.TransferAccountId) is { TrackedBy: TrackedBy.Transactions } other)
            legs.Add(await LedgerQueries.AddOtherSideAsync(db, only, other));
        await db.SaveChangesAsync();
        return TypedResults.Ok(TransferResponse.From(id, legs));
    }

    private static Task<List<Transaction>> LegsAsync(AppDbContext db, Guid id) =>
        db.Set<Transaction>().Include(t => t.AllLines).Where(t => t.TransferGroupId == id).ToListAsync();

    private static Task<Dictionary<Guid, Account>> LegAccountsAsync(AppDbContext db, List<Transaction> legs)
    {
        var accountIds = legs.Select(l => l.AccountId).ToList();
        return db.Set<Account>().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
    }

    private static async Task<TransferDetails> DetailsAsync(
        AppDbContext db, Guid fromAccountId, Guid toAccountId, DateOnly? fromDate, DateOnly? toDate, decimal amount, string? notes)
    {
        var from = await db.Set<Account>().FindAsync(fromAccountId)
            ?? throw new LedgerRuleException("fromAccountId", "That account doesn't exist");
        var to = await db.Set<Account>().FindAsync(toAccountId)
            ?? throw new LedgerRuleException("toAccountId", "That account doesn't exist");
        return new TransferDetails(from, to, fromDate, toDate, amount, notes);
    }

}
