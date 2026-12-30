using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;

public sealed record LineResponse(Guid Id, Guid? CategoryId, decimal Amount, IReadOnlyList<Guid> TagIds);

/// <summary>BankName is set on a connected bank's own charge, whose amount and date can't be changed</summary>
public sealed record TransactionResponse(
    Guid Id, Guid AccountId, DateOnly Date, decimal Amount, Guid? PayeeId, string? Notes, decimal? OriginalAmount, string? OriginalCurrency,
    int DayOrder, Guid? TransferGroupId, Guid? TransferAccountId, List<LineResponse> Lines, ReviewStatus Review, string? BankName = null, IgnoredFrom Ignored = IgnoredFrom.None,
    bool IsPending = false)
{
    public static TransactionResponse From(Transaction t) =>
        new(t.Id, t.AccountId, t.Date, t.Amount, t.PayeeId, t.Notes, t.OriginalAmount, t.OriginalCurrency,
            t.DayOrder, t.TransferGroupId, t.TransferAccountId, t.Lines.Select(l => new LineResponse(l.Id, l.CategoryId, l.Amount, l.TagIds)).ToList(), t.Review, t.BankName, t.Ignored, t.IsPending);
}

public sealed record CreateTransactionRequest(
    Guid Id, Guid AccountId, DateOnly Date, decimal Amount, Guid? PayeeId, string? Notes, decimal? OriginalAmount, string? OriginalCurrency,
    List<LineInput> Lines);

public sealed record UpdateTransactionRequest(
    Guid AccountId, DateOnly Date, decimal Amount, Guid? PayeeId, string? Notes, decimal? OriginalAmount, string? OriginalCurrency,
    List<LineInput> Lines, IgnoredFrom? Ignored = null);

/// <summary>
/// The transaction to go just before, or the one to go just after, on any day; with neither, the end of the given day.
/// OtherSide is set only by an undo, for a transfer whose other side was on another day
/// </summary>
public sealed record MoveTransactionRequest(Guid? BeforeId, Guid? AfterId, DateOnly? Date = null, MovePlace? OtherSide = null);

/// <summary>The day it landed on, in its new order, and the move that puts it back where it was</summary>
public sealed record MoveTransactionResponse(List<TransactionResponse> Day, MoveTransactionRequest Undo);

public sealed record ReviewRequest(List<Guid> Ids, ReviewStatus Status);

/// <summary>The transactions that changed, by the status they had, so an undo can send them back</summary>
public sealed record ReviewResponse(List<PreviousReview> Previous);

public sealed record PreviousReview(ReviewStatus Status, List<Guid> Ids);

/// <summary>Tags to put on every part of the transactions</summary>
public sealed record AddTagsRequest(List<Guid> Ids, List<Guid> TagIds);

/// <summary>The lines that gained one tag</summary>
public sealed record TaggedLines(Guid TagId, List<Guid> LineIds);

/// <summary>What adding tags changed, sent back as it is to undo it</summary>
public sealed record TagsAdded(List<TaggedLines> Added);

public static class TransactionEndpoints
{
    private const int MaxReview = 20_000;

    public static void MapTransactionEndpoints(this IEndpointRouteBuilder api)
    {
        var transactions = api.MapGroup("/transactions").WithTags("Transactions");
        transactions.MapGet("", ListTransactions).WithName("ListTransactions");
        transactions.MapGet("/{id:guid}", GetTransaction).WithName("GetTransaction");
        transactions.MapPost("", CreateTransaction).WithName("CreateTransaction");
        transactions.MapPost("/review", ReviewTransactions).WithName("ReviewTransactions");
        transactions.MapPost("/tags", AddTags).WithName("AddTransactionTags");
        transactions.MapPost("/tags/undo", UndoAddTags).WithName("UndoAddTransactionTags");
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

        await RefuseUnknownTagsAsync(db, request.Lines, []);
        var details = await DetailsAsync(db, request.AccountId, request.Date, request.Amount, request.PayeeId, request.Notes,
            request.OriginalAmount, request.OriginalCurrency, request.Lines);
        var transaction = Transaction.CreateCategorized(request.Id, details, await LedgerQueries.CategoriesAsync(db),
            await LedgerQueries.NextDayOrderAsync(db, request.Date));
        db.Add(transaction);
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/transactions/{transaction.Id}", TransactionResponse.From(transaction));
    }

    /// <summary>A payee or category changed on a connected bank's charge is remembered for its next ones</summary>
    private static async Task<Results<Ok<TransactionResponse>, NotFound>> UpdateTransaction(
        Guid id, UpdateTransactionRequest request, AppDbContext db, LedgerMerges merges, TimeProvider clock, CancellationToken ct)
    {
        if (await LedgerQueries.FindTransactionAsync(db, id) is not { } transaction)
            return TypedResults.NotFound();

        await RefuseUnknownTagsAsync(db, request.Lines, transaction.Lines.SelectMany(l => l.TagIds));
        var details = await DetailsAsync(db, request.AccountId, request.Date, request.Amount, request.PayeeId, request.Notes,
            request.OriginalAmount, request.OriginalCurrency, request.Lines);
        var currentAccount = await db.Set<Account>().SingleAsync(a => a.Id == transaction.AccountId);
        var categories = await LedgerQueries.CategoriesAsync(db);
        var (payeeBefore, categoryBefore) = (transaction.PayeeId, transaction.Lines.Count() == 1 ? transaction.Lines.Single().CategoryId : null);
        transaction.UpdateCategorized(currentAccount, details, categories,
            await LedgerQueries.NextDayOrderAsync(db, request.Date), clock.GetUtcNow());
        if (request.Ignored is { } ignored)
            transaction.Ignore(ignored);
        if (transaction.IsSynced)
            await merges.RememberAsync(transaction, payeeBefore, categoryBefore, categories, ct);
        await db.SaveChangesAsync();
        return TypedResults.Ok(TransactionResponse.From(transaction));
    }

    /// <summary>Marks transactions reviewed, unreviewed or skipped; a transfer's two sides are marked together</summary>
    private static async Task<Ok<ReviewResponse>> ReviewTransactions(ReviewRequest request, AppDbContext db)
    {
        if (request.Ids is not { Count: > 0 and <= MaxReview } ids)
            throw new LedgerRuleException("ids", $"Choose 1 to {MaxReview} transactions");

        var chosen = db.Set<Transaction>().Where(t => ids.Contains(t.Id));
        var changing = await db.Set<Transaction>()
            .Where(t => !t.IsWaiting && t.Review != request.Status)
            .Where(t => ids.Contains(t.Id) || (t.TransferGroupId != null && chosen.Any(c => c.TransferGroupId == t.TransferGroupId)))
            .ToListAsync();
        var previous = changing.GroupBy(t => t.Review).Select(g => new PreviousReview(g.Key, g.Select(t => t.Id).ToList())).ToList();
        foreach (var transaction in changing)
            transaction.Mark(request.Status);
        await db.SaveChangesAsync();
        return TypedResults.Ok(new ReviewResponse(previous));
    }

    /// <summary>Adds the tags to every part of those that are charges; returns what each tag was added to</summary>
    private static async Task<Ok<TagsAdded>> AddTags(AddTagsRequest request, AppDbContext db)
    {
        if (request.Ids is not { Count: > 0 and <= MaxReview } ids)
            throw new LedgerRuleException("ids", $"Choose 1 to {MaxReview} transactions");
        if (request.TagIds is not { Count: > 0 })
            throw new LedgerRuleException("tagIds", "Pick a tag");
        await LedgerQueries.RefuseUnknownTagsAsync(db, request.TagIds, []);

        var lines = (await LedgerQueries.Charges(db).Include(t => t.AllLines).Where(t => ids.Contains(t.Id)).ToListAsync())
            .SelectMany(t => t.Lines).ToList();
        var added = request.TagIds.Distinct().Select(tag => new TaggedLines(tag, lines.Where(l => !l.TagIds.Contains(tag)).Select(l => l.Id).ToList())).ToList();
        foreach (var line in lines)
            line.SetTags(line.TagIds.Union(request.TagIds));
        await db.SaveChangesAsync();
        return TypedResults.Ok(new TagsAdded(added));
    }

    /// <summary>Takes each tag off exactly the lines that gained it</summary>
    private static async Task<NoContent> UndoAddTags(TagsAdded request, AppDbContext db)
    {
        var ids = (request.Added ?? []).SelectMany(a => a.LineIds ?? []).Distinct().ToList();
        if (ids.Count is 0 or > MaxReview * Transaction.MaxLines)
            throw new LedgerRuleException("added", "Send what was added");

        foreach (var line in await db.Set<TransactionLine>().Where(l => ids.Contains(l.Id)).ToListAsync())
            line.SetTags(line.TagIds.Except(request.Added!.Where(a => a.LineIds.Contains(line.Id)).Select(a => a.TagId)));
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static Task RefuseUnknownTagsAsync(AppDbContext db, List<LineInput>? lines, IEnumerable<Guid> already) =>
        LedgerQueries.RefuseUnknownTagsAsync(db, lines?.SelectMany(l => l?.TagIds ?? []), already);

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

    /// <summary>
    /// A drag and drop, even to another day, which changes the date of both sides of a transfer;
    /// a side on another day stays there while the dragged one moves within its own day or joins it
    /// </summary>
    private static async Task<Results<Ok<MoveTransactionResponse>, NotFound>> MoveTransaction(
        Guid id, MoveTransactionRequest request, AppDbContext db)
    {
        if (await LedgerQueries.FindTransactionAsync(db, id) is not { } dragged)
            return TypedResults.NotFound();

        var other = dragged.TransferGroupId is { } group
            ? await db.Set<Transaction>().Include(t => t.AllLines).SingleOrDefaultAsync(t => t.TransferGroupId == group && t.Id != dragged.Id)
            : null;
        var targetId = request.BeforeId ?? request.AfterId;
        var date = targetId is { } target
            ? (await db.Set<Transaction>().SingleOrDefaultAsync(t => t.Id == target && !t.IsWaiting))?.Date
                ?? throw new LedgerRuleException(request.BeforeId is null ? "afterId" : "beforeId", "That transaction doesn't exist")
            : request.Date ?? throw new LedgerRuleException("beforeId", "Send the transaction to go before or after, or a day");

        var apart = other is not null && other.Date != dragged.Date;
        var otherMoves = other is not null && (!apart || (date != dragged.Date && targetId != other.Id));
        // The side dragged goes first and the other side of a transfer right after it
        List<Transaction> moving = otherMoves ? [dragged, other!] : [dragged];
        var undo = Transaction.PlaceOf(await DayAsync(db, dragged.Date), moving);
        var otherUndo = apart && date != dragged.Date ? Transaction.PlaceOf(await DayAsync(db, other!.Date), [other]) : null;

        var ownPlace = otherMoves ? request.OtherSide : null;
        await MoveToDateAsync(db, dragged, date);
        if (otherMoves)
            await MoveToDateAsync(db, other!, ownPlace?.Date ?? date);
        var day = (await DayAsync(db, date)).Union([dragged]).ToList();
        if (ownPlace is null)
            Transaction.Move(day.Union(moving).ToList(), moving, date, request.BeforeId, request.AfterId);
        else
        {
            Transaction.Move(day, [dragged], date, request.BeforeId, request.AfterId);
            Transaction.Move((await DayAsync(db, ownPlace.Date)).Union([other!]).ToList(), [other!], ownPlace.Date, ownPlace.BeforeId, ownPlace.AfterId);
        }
        await db.SaveChangesAsync();
        return TypedResults.Ok(new MoveTransactionResponse(
            day.Union(moving).Where(t => t.Date == date && !t.IsWaiting).OrderBy(t => t.DayOrder).Select(TransactionResponse.From).ToList(),
            new MoveTransactionRequest(undo.BeforeId, undo.AfterId, undo.Date, otherUndo)));
    }

    // As saved: a transaction whose date changed since is still listed on its old day
    private static Task<List<Transaction>> DayAsync(AppDbContext db, DateOnly date) =>
        db.Set<Transaction>().Include(t => t.AllLines).Where(t => t.Date == date).ToListAsync();

    private static async Task MoveToDateAsync(AppDbContext db, Transaction transaction, DateOnly date)
    {
        if (date == transaction.Date)
            return;
        var account = await db.Set<Account>().SingleAsync(a => a.Id == transaction.AccountId);
        transaction.MoveToDate(account, await LedgerQueries.CategoriesAsync(db), date);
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
