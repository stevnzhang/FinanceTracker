using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageTags;

/// <summary>Count is the transactions using it</summary>
public sealed record TagResponse(Guid Id, string Name, int Color, int Count);

public sealed record CreateTagRequest(Guid Id, string Name, int Color);

public sealed record UpdateTagRequest(string Name, int Color);

public static class TagEndpoints
{
    public static void MapTagEndpoints(this IEndpointRouteBuilder api)
    {
        var tags = api.MapGroup("/tags").WithTags("Tags");
        tags.MapGet("", ListTags).WithName("ListTags");
        tags.MapPost("", CreateTag).WithName("CreateTag");
        tags.MapPut("/{id:guid}", UpdateTag).WithName("UpdateTag");
        tags.MapDelete("/{id:guid}", DeleteTag).WithName("DeleteTag");
        tags.MapPost("/{id:guid}/restore", RestoreTag).WithName("RestoreTag");
    }

    /// <summary>By name</summary>
    private static async Task<Ok<List<TagResponse>>> ListTags(AppDbContext db)
    {
        var tags = await db.Set<Tag>().ToListAsync();
        var counts = await CountsAsync(db);
        return TypedResults.Ok(tags.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(t => Response(t, counts)).ToList());
    }

    /// <summary>Safe to retry: sending the same id again returns the tag already created</summary>
    private static async Task<Results<Created<TagResponse>, Ok<TagResponse>>> CreateTag(CreateTagRequest request, AppDbContext db)
    {
        if (await ClientIds.FindExistingAsync(db.Set<Tag>(), request.Id) is { } existing)
            return TypedResults.Ok(Response(existing, await CountsAsync(db)));

        var tag = Tag.Create(request.Id, request.Name, request.Color);
        db.Add(tag);
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/tags/{tag.Id}", new TagResponse(tag.Id, tag.Name, tag.Color, 0));
    }

    private static async Task<Results<Ok<TagResponse>, NotFound>> UpdateTag(Guid id, UpdateTagRequest request, AppDbContext db)
    {
        if (await db.Set<Tag>().SingleOrDefaultAsync(t => t.Id == id) is not { } tag)
            return TypedResults.NotFound();

        tag.Update(request.Name, request.Color);
        await db.SaveChangesAsync();
        return TypedResults.Ok(Response(tag, await CountsAsync(db)));
    }

    /// <summary>Transactions and rules keep its id, which counts for nothing while it is deleted</summary>
    private static async Task<Results<NoContent, NotFound>> DeleteTag(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Tag>().SingleOrDefaultAsync(t => t.Id == id) is not { } tag)
            return TypedResults.NotFound();

        tag.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Undoes a delete</summary>
    private static async Task<Results<NoContent, NotFound>> RestoreTag(Guid id, AppDbContext db)
    {
        if (await db.Set<Tag>().IgnoreQueryFilters().SingleOrDefaultAsync(t => t.Id == id) is not { } tag)
            return TypedResults.NotFound();

        tag.DeletedAt = null;
        await db.SaveChangesAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Dictionary<Guid, int>> CountsAsync(AppDbContext db)
    {
        var used = await db.Set<TransactionLine>().Where(l => l.TagIds.Length > 0)
            .Join(db.Set<Transaction>().Where(t => !t.IsWaiting), l => l.TransactionId, t => t.Id, (l, t) => new { l.TransactionId, l.TagIds })
            .ToListAsync();
        return used.SelectMany(x => x.TagIds.Select(tag => (tag, x.TransactionId))).Distinct()
            .GroupBy(x => x.tag)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    private static TagResponse Response(Tag tag, Dictionary<Guid, int> counts) => new(tag.Id, tag.Name, tag.Color, counts.GetValueOrDefault(tag.Id));
}
