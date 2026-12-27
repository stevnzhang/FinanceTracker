using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;

public sealed record BankAccountResponse(Guid Id, string Name, string? Mask, Guid? AccountId);
public sealed record BankConnectionResponse(
    Guid Id, string InstitutionName, DateTimeOffset? LastSyncedAt, bool NeedsSignIn, string? Problem, List<BankAccountResponse> Accounts);
public sealed record BankTarget(Guid Id, string Name);
public sealed record BankConnectionsResponse(bool Configured, List<BankConnectionResponse> Connections, List<BankTarget> Targets);
public sealed record LinkTokenResponse(string LinkToken);
public sealed record ConnectBankRequest(string PublicToken, string InstitutionName);
public sealed record MatchBankAccountRequest(Guid? AccountId);

public sealed record PendingCharge(Guid Id, DateOnly Date, decimal Amount, string Description, string AccountName);

/// <summary>A confirmed transaction the bank has since removed, or changed to an amount that couldn't be applied</summary>
public sealed record BankNotice(Guid TransactionId, BankChange Change, DateOnly Date, decimal Amount, decimal? NewAmount, string Description, string AccountName);
/// <summary>A synced transaction that counts already and hasn't been looked at</summary>
public sealed record ToReview(
    Guid TransactionId, DateOnly Date, decimal Amount, string PayeeName, Guid? CategoryId, string? CategoryName, string Description, string AccountName);
public sealed record ReviewRequest(Guid? CategoryId);
public sealed record BankInboxResponse(List<ToReview> Review, List<PendingCharge> Pending, List<BankNotice> Notices);
public sealed record BankRemovalResponse(DateTimeOffset RemovedAt);
public sealed record BankRestoreRequest(DateTimeOffset RemovedAt);

public static class BankConnectionEndpoints
{
    public static void MapBankConnectionEndpoints(this IEndpointRouteBuilder api)
    {
        var banks = api.MapGroup("/bank-connections").WithTags("Banks");
        banks.MapGet("", List).WithName("ListBankConnections");
        banks.MapPost("/link-token", CreateLinkToken).WithName("CreateBankLinkToken");
        banks.MapPost("", Connect).WithName("ConnectBank");
        banks.MapPost("/{id:guid}/link-token", CreateRepairToken).WithName("CreateBankRepairToken");
        banks.MapPost("/sync", Sync).WithName("SyncBanks");
        banks.MapPut("/accounts/{id:guid}", Match).WithName("MatchBankAccount");
        banks.MapGet("/inbox", Inbox).WithName("GetBankInbox");
        banks.MapPost("/review/{transactionId:guid}", Review).WithName("ReviewBankTransaction");
        banks.MapPost("/review/{transactionId:guid}/undo", UndoReview).WithName("UndoReviewBankTransaction");
        banks.MapPost("/notices/{transactionId:guid}/keep", Keep).WithName("KeepBankNotice");
        banks.MapPost("/notices/{transactionId:guid}/delete", Delete).WithName("DeleteBankNotice");
        banks.MapPost("/notices/{transactionId:guid}/delete/undo", UndoDelete).WithName("UndoDeleteBankNotice");
    }

    private static async Task<Ok<BankConnectionsResponse>> List(AppDbContext db, PlaidClient plaid, LedgerImports ledger, CancellationToken ct)
    {
        var accounts = (await db.Set<BankAccount>().OrderBy(a => a.Name).ToListAsync(ct)).ToLookup(a => a.ConnectionId);
        var connections = (await db.Set<BankConnection>().OrderBy(c => c.CreatedAt).ToListAsync(ct))
            .Select(c => new BankConnectionResponse(c.Id, c.InstitutionName, c.LastSyncedAt, c.Problem == BankConnection.SignInNeeded, c.Problem,
                accounts[c.Id].Select(a => new BankAccountResponse(a.Id, a.Name, a.Mask, a.AccountId)).ToList()))
            .ToList();
        var targets = (await ledger.ListTargetsAsync(ct)).Select(t => new BankTarget(t.Id, t.Name)).ToList();
        return TypedResults.Ok(new BankConnectionsResponse(plaid.Configured, connections, targets));
    }

    private static async Task<Results<Ok<LinkTokenResponse>, ValidationProblem>> CreateLinkToken(PlaidClient plaid, CancellationToken ct)
    {
        try
        {
            return TypedResults.Ok(new LinkTokenResponse(await plaid.CreateLinkTokenAsync(null, ct)));
        }
        catch (PlaidException error)
        {
            return Problem(error.Message);
        }
    }

    private static async Task<Results<Ok<LinkTokenResponse>, NotFound, ValidationProblem>> CreateRepairToken(
        Guid id, AppDbContext db, PlaidClient plaid, IDataProtectionProvider protection, CancellationToken ct)
    {
        if (await db.Set<BankConnection>().SingleOrDefaultAsync(c => c.Id == id, ct) is not { } connection)
            return TypedResults.NotFound();
        try
        {
            var token = BankSync.Protector(protection).Unprotect(connection.ProtectedAccessToken);
            return TypedResults.Ok(new LinkTokenResponse(await plaid.CreateLinkTokenAsync(token, ct)));
        }
        catch (PlaidException error)
        {
            return Problem(error.Message);
        }
    }

    private static async Task<Results<NoContent, ValidationProblem>> Connect(
        ConnectBankRequest request, AppDbContext db, PlaidClient plaid, IDataProtectionProvider protection, BankSync sync, CancellationToken ct)
    {
        var name = request.InstitutionName.Trim();
        if (name.Length is 0 or > BankConnection.MaxNameLength)
            return Problem("The bank needs a name");
        try
        {
            var item = await plaid.ExchangeAsync(request.PublicToken, ct);
            var connection = new BankConnection
            {
                Id = Guid.CreateVersion7(),
                PlaidItemId = item.ItemId,
                InstitutionName = name,
                ProtectedAccessToken = BankSync.Protector(protection).Protect(item.AccessToken),
            };
            db.Add(connection);
            await db.SaveChangesAsync(ct);
            // Lists its accounts so they can be matched; a failure shows on the connection
            await sync.RunAsync([connection.Id], ct);
            return TypedResults.NoContent();
        }
        catch (PlaidException error)
        {
            return Problem(error.Message);
        }
    }

    private static async Task<NoContent> Sync(BankSync sync, CancellationToken ct)
    {
        await sync.RunAsync(null, ct);
        return TypedResults.NoContent();
    }

    /// <summary>Matches a bank account with one of yours, or with none, and reads its history again</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> Match(
        Guid id, MatchBankAccountRequest request, AppDbContext db, LedgerImports ledger, LedgerBankAccounts banks, BankSync sync, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Set<BankAccount>().SingleOrDefaultAsync(a => a.Id == id, ct) is not { } account)
            return TypedResults.NotFound();
        if (request.AccountId is { } target)
        {
            if (await ledger.FindTargetAsync(target, ct) is not { CanImport: true })
                return Problem("That account can't take imports");
            if (await db.Set<BankAccount>().AnyAsync(a => a.AccountId == target && a.Id != id, ct))
                return Problem("Another bank account already goes there");
        }
        account.AccountId = request.AccountId;
        account.Decided = true;
        account.SyncAfter = request.AccountId is { } matched ? await banks.NewestDateAsync(matched, ct) : null;
        var connection = await db.Set<BankConnection>().SingleAsync(c => c.Id == account.ConnectionId, ct);
        connection.Cursor = null;
        connection.LastSyncedAt = null;
        foreach (var pending in await db.Set<BankPending>().Where(p => p.BankAccountId == id).ToListAsync(ct))
            pending.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await sync.RunAsync([connection.Id], ct);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<BankInboxResponse>> Inbox(AppDbContext db, LedgerImports ledger, LedgerInbox inbox, CancellationToken ct)
    {
        var names = new Dictionary<Guid, string>();
        var pending = new List<PendingCharge>();
        var waiting = await db.Set<BankPending>()
            .Join(db.Set<BankAccount>(), p => p.BankAccountId, a => a.Id, (p, a) => new { p, a.AccountId })
            .Where(x => x.AccountId != null)
            .OrderByDescending(x => x.p.Date).ThenByDescending(x => x.p.CreatedAt)
            .ToListAsync(ct);
        foreach (var x in waiting)
        {
            if (!names.TryGetValue(x.AccountId!.Value, out var name))
                names[x.AccountId.Value] = name = (await ledger.FindTargetAsync(x.AccountId.Value, ct))?.Name ?? "";
            pending.Add(new PendingCharge(x.p.Id, x.p.Date, x.p.Amount, x.p.Description, name));
        }

        var records = await Noticed(db).ToListAsync(ct);
        var live = (await inbox.DescribeAsync(records.Select(r => r.TransactionId!.Value).ToList(), ct)).ToDictionary(s => s.Id);
        var notices = records.Where(r => live.ContainsKey(r.TransactionId!.Value))
            .Select(r => (r, s: live[r.TransactionId!.Value]))
            .Select(x => new BankNotice(x.r.TransactionId!.Value, x.r.BankChange!.Value, x.s.Date, x.r.Amount, x.r.BankNewAmount, x.r.Description, x.s.AccountName))
            .OrderByDescending(n => n.Date).ToList();
        var unseen = await Unseen(db).ToListAsync(ct);
        var counted = (await inbox.DescribeAsync(unseen.Select(r => r.TransactionId!.Value).ToList(), ct)).Where(s => !s.IsWaiting).ToDictionary(s => s.Id);
        var review = unseen.Where(r => counted.ContainsKey(r.TransactionId!.Value))
            .Select(r => (r, s: counted[r.TransactionId!.Value]))
            .Select(x => new ToReview(x.s.Id, x.s.Date, x.s.Amount, x.s.PayeeName ?? "", x.s.CategoryId, x.s.CategoryName, x.r.Description, x.s.AccountName))
            .OrderByDescending(r => r.Date).ToList();
        return TypedResults.Ok(new BankInboxResponse(review, pending, notices));
    }

    private static async Task<Results<NoContent, NotFound>> Keep(Guid transactionId, AppDbContext db, CancellationToken ct)
    {
        if (await Noticed(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        record.BankChange = null;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<BankRemovalResponse>, NotFound>> Delete(
        Guid transactionId, AppDbContext db, LedgerImports ledger, TimeProvider clock, CancellationToken ct)
    {
        if (!await Noticed(db).AnyAsync(r => r.TransactionId == transactionId, ct))
            return TypedResults.NotFound();
        // The database keeps microseconds, and undo must send back the same time
        var now = clock.GetUtcNow();
        now = new DateTimeOffset(now.Ticks - now.Ticks % 10, TimeSpan.Zero);
        await ledger.RemoveImportedAsync([transactionId], now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new BankRemovalResponse(now));
    }

    private static async Task<NoContent> UndoDelete(
        Guid transactionId, BankRestoreRequest request, AppDbContext db, LedgerImports ledger, CancellationToken ct)
    {
        await ledger.RestoreImportedAsync([transactionId], request.RemovedAt, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Review(
        Guid transactionId, ReviewRequest request, AppDbContext db, LedgerInbox inbox, TimeProvider clock, CancellationToken ct)
    {
        if (await Unseen(db).SingleOrDefaultAsync(r => r.TransactionId == transactionId, ct) is not { } record)
            return TypedResults.NotFound();
        await inbox.ReviewAsync(transactionId, request.CategoryId, Descriptions.LearnedName(record.CleanedDescription), clock.GetUtcNow(), ct);
        record.NeedsReview = false;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> UndoReview(Guid transactionId, AppDbContext db, CancellationToken ct)
    {
        foreach (var record in await Live(db).Where(r => r.TransactionId == transactionId && r.ExternalId != null).ToListAsync(ct))
            record.NeedsReview = true;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static IQueryable<ImportRecord> Live(AppDbContext db) =>
        db.Set<ImportRecord>().Where(r => r.TransactionId != null)
            .Where(r => db.Set<ImportBatch>().Any(b => b.Id == r.BatchId && b.UndoneAt == null));

    private static IQueryable<ImportRecord> Unseen(AppDbContext db) => Live(db).Where(r => r.NeedsReview);

    private static IQueryable<ImportRecord> Noticed(AppDbContext db) =>
        Live(db).Where(r => r.BankChange != null);

    private static ValidationProblem Problem(string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["bank"] = [message] });
}
