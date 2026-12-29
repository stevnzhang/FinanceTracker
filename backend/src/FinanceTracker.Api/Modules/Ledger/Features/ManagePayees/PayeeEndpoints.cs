using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;

/// <summary>BankNames are the statement names it matches, filled in only by the list</summary>
public sealed record PayeeResponse(
    Guid Id, string Name, Guid? DefaultCategoryId, bool Archived, Guid? MergedIntoId, Guid? TransferAccountId, IReadOnlyList<string> BankNames)
{
    public static PayeeResponse From(Payee p) => From(p, []);

    public static PayeeResponse From(Payee p, IReadOnlyList<string> bankNames) =>
        new(p.Id, p.Name, p.DefaultCategoryId, p.IsArchived, p.MergedIntoId, p.TransferAccountId, bankNames);
}

public sealed record CreatePayeeRequest(Guid Id, string Name, Guid? DefaultCategoryId);

public sealed record UpdatePayeeRequest(string Name, Guid? DefaultCategoryId);

public sealed record MergePayeeRequest(Guid IntoId);

public static class PayeeEndpoints
{
    public static void MapPayeeEndpoints(this IEndpointRouteBuilder api)
    {
        var payees = api.MapGroup("/payees").WithTags("Payees");
        payees.MapGet("", ListPayees).WithName("ListPayees");
        payees.MapGet("/frequent", ListFrequentPayees).WithName("ListFrequentPayees");
        payees.MapPost("", CreatePayee).WithName("CreatePayee");
        payees.MapPut("/{id:guid}", UpdatePayee).WithName("UpdatePayee");
        payees.MapPost("/{id:guid}/archive", ArchivePayee).WithName("ArchivePayee");
        payees.MapPost("/{id:guid}/restore", RestorePayee).WithName("RestorePayee");
        payees.MapPost("/{id:guid}/merge", MergePayee).WithName("MergePayee");
    }

    private static async Task<Ok<List<PayeeResponse>>> ListPayees(AppDbContext db, bool includeArchived = false)
    {
        var payees = await db.Set<Payee>().Where(p => includeArchived || p.ArchivedAt == null).ToListAsync();
        var bankNames = (await db.Set<PayeeBankName>().Select(b => new { b.PayeeId, b.Name }).ToListAsync())
            .ToLookup(b => b.PayeeId, b => b.Name);
        return TypedResults.Ok(payees.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => PayeeResponse.From(p, bankNames[p.Id].Order(StringComparer.Ordinal).ToList())).ToList());
    }

    private const int FrequentWindowDays = 60;
    private const int MaxFrequent = 20;

    /// <summary>Active payees used most in the last 60 days up to today, most used first, then most recent</summary>
    private static async Task<Ok<List<PayeeResponse>>> ListFrequentPayees(AppDbContext db, TimeProvider clock, int limit = 5)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var since = today.AddDays(-FrequentWindowDays);
        var recent = db.Set<Transaction>().Where(t => t.Date >= since && t.Date <= today);

        var payees = await db.Set<Payee>()
            .Where(p => p.ArchivedAt == null)
            .Select(p => new
            {
                Payee = p,
                Uses = recent.Count(t => t.PayeeId == p.Id),
                LastUsed = recent.Where(t => t.PayeeId == p.Id).Max(t => (DateOnly?)t.Date),
            })
            .Where(x => x.Uses > 0)
            .OrderByDescending(x => x.Uses).ThenByDescending(x => x.LastUsed).ThenBy(x => x.Payee.Name)
            .Take(Math.Clamp(limit, 1, MaxFrequent))
            .Select(x => x.Payee)
            .ToListAsync();
        return TypedResults.Ok(payees.Select(PayeeResponse.From).ToList());
    }

    /// <summary>Safe to retry: sending the same id again returns the payee already created. An archived payee's name brings that payee back</summary>
    private static async Task<Results<Created<PayeeResponse>, Ok<PayeeResponse>>> CreatePayee(CreatePayeeRequest request, AppDbContext db)
    {
        if (await ClientIds.FindExistingAsync(db.Set<Payee>(), request.Id) is { } existing)
            return TypedResults.Ok(PayeeResponse.From(existing));

        var category = await FindCategoryAsync(db, request.DefaultCategoryId);
        var name = Names.Clean(request.Name).ToLowerInvariant();
        if (await db.Set<Payee>().SingleOrDefaultAsync(p => p.ArchivedAt != null && p.MergedIntoId == null && p.Name.ToLower() == name) is { } archived)
        {
            archived.BringBack(request.Name, category);
            await db.SaveChangesAsync();
            return TypedResults.Ok(PayeeResponse.From(archived));
        }

        var payee = Payee.Create(request.Id, request.Name, category);
        db.Add(payee);
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/payees/{payee.Id}", PayeeResponse.From(payee));
    }

    private static async Task<Results<Ok<PayeeResponse>, NotFound>> UpdatePayee(Guid id, UpdatePayeeRequest request, AppDbContext db)
    {
        if (await db.Set<Payee>().FindAsync(id) is not { } payee)
            return TypedResults.NotFound();

        payee.Update(request.Name, await FindCategoryAsync(db, request.DefaultCategoryId));
        await db.SaveChangesAsync();
        return TypedResults.Ok(PayeeResponse.From(payee));
    }

    private static async Task<Results<Ok<PayeeResponse>, NotFound>> ArchivePayee(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Payee>().FindAsync(id) is not { } payee)
            return TypedResults.NotFound();

        payee.Archive(clock.GetUtcNow());
        await db.SaveChangesAsync();
        return TypedResults.Ok(PayeeResponse.From(payee));
    }

    private static async Task<Results<Ok<PayeeResponse>, NotFound>> RestorePayee(Guid id, AppDbContext db)
    {
        if (await db.Set<Payee>().FindAsync(id) is not { } payee)
            return TypedResults.NotFound();

        payee.Restore();
        await db.SaveChangesAsync();
        return TypedResults.Ok(PayeeResponse.From(payee));
    }

    /// <summary>Moves this payee's transactions to the target, which keeps its own usual category if it has one; returns the target</summary>
    private static async Task<Results<Ok<PayeeResponse>, NotFound>> MergePayee(Guid id, MergePayeeRequest request, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Payee>().FindAsync(id) is not { } payee)
            return TypedResults.NotFound();
        var target = await db.Set<Payee>().FindAsync(request.IntoId)
            ?? throw new LedgerRuleException("intoId", "That payee doesn't exist");

        payee.MergeInto(target, clock.GetUtcNow());
        foreach (var transaction in await db.Set<Transaction>().Where(t => t.PayeeId == id).ToListAsync())
            transaction.MoveToPayee(target);
        foreach (var bankName in await db.Set<PayeeBankName>().Where(b => b.PayeeId == id).ToListAsync())
            bankName.PayeeId = target.Id;
        foreach (var rule in await db.Set<CategorizationRule>().Where(r => r.PayeeId == id).ToListAsync())
            rule.MoveToPayee(target);
        await db.SaveChangesAsync();
        return TypedResults.Ok(PayeeResponse.From(target));
    }

    private static async Task<Category?> FindCategoryAsync(AppDbContext db, Guid? id) =>
        id is null
            ? null
            : await db.Set<Category>().FindAsync(id) ?? throw new LedgerRuleException("defaultCategoryId", "That category doesn't exist");
}
