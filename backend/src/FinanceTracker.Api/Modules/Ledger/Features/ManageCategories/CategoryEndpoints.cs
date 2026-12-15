using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;

public sealed record CategoryResponse(
    Guid Id, string Name, string Icon, CategoryKind Kind, bool IsFixed, CategoryRole? Role, bool Archived, Guid? MergedIntoId)
{
    public static CategoryResponse From(Category c) =>
        new(c.Id, c.Name, c.Icon, c.Kind, c.IsFixed, c.Role, c.IsArchived, c.MergedIntoId);
}

public sealed record CreateCategoryRequest(Guid Id, string Name, string Icon, CategoryKind Kind, bool IsFixed);

public sealed record UpdateCategoryRequest(string Name, string Icon, CategoryKind Kind, bool IsFixed);

public sealed record MergeCategoryRequest(Guid IntoId);

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this IEndpointRouteBuilder api)
    {
        var categories = api.MapGroup("/categories").WithTags("Categories");
        categories.MapGet("", ListCategories).WithName("ListCategories");
        categories.MapPost("", CreateCategory).WithName("CreateCategory");
        categories.MapPut("/{id:guid}", UpdateCategory).WithName("UpdateCategory");
        categories.MapPost("/{id:guid}/archive", ArchiveCategory).WithName("ArchiveCategory");
        categories.MapPost("/{id:guid}/restore", RestoreCategory).WithName("RestoreCategory");
        categories.MapPost("/{id:guid}/merge", MergeCategory).WithName("MergeCategory");
    }

    /// <summary>Income first, then spending, transfer and the hidden equity categories, each by name</summary>
    private static async Task<Ok<List<CategoryResponse>>> ListCategories(AppDbContext db, bool includeArchived = false)
    {
        var categories = await db.Set<Category>().Where(c => includeArchived || c.ArchivedAt == null).ToListAsync();
        return TypedResults.Ok(categories
            .OrderBy(c => c.Kind).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Select(CategoryResponse.From).ToList());
    }

    /// <summary>Safe to retry: sending the same id again returns the category already created</summary>
    private static async Task<Results<Created<CategoryResponse>, Ok<CategoryResponse>>> CreateCategory(CreateCategoryRequest request, AppDbContext db)
    {
        if (await ClientIds.FindExistingAsync(db.Set<Category>(), request.Id) is { } existing)
            return TypedResults.Ok(CategoryResponse.From(existing));

        var category = Category.Create(request.Id, request.Name, request.Icon, request.Kind, request.IsFixed);
        db.Add(category);
        await db.SaveChangesAsync();
        return TypedResults.Created($"/api/categories/{category.Id}", CategoryResponse.From(category));
    }

    private static async Task<Results<Ok<CategoryResponse>, NotFound>> UpdateCategory(Guid id, UpdateCategoryRequest request, AppDbContext db)
    {
        if (await db.Set<Category>().FindAsync(id) is not { } category)
            return TypedResults.NotFound();

        category.Update(request.Name, request.Icon, request.Kind, request.IsFixed);
        await db.SaveChangesAsync();
        return TypedResults.Ok(CategoryResponse.From(category));
    }

    /// <summary>Payees stop suggesting an archived category</summary>
    private static async Task<Results<Ok<CategoryResponse>, NotFound>> ArchiveCategory(Guid id, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Category>().FindAsync(id) is not { } category)
            return TypedResults.NotFound();

        category.Archive(clock.GetUtcNow());
        foreach (var payee in await db.Set<Payee>().Where(p => p.DefaultCategoryId == id).ToListAsync())
            payee.ForgetDefaultCategory();
        await db.SaveChangesAsync();
        return TypedResults.Ok(CategoryResponse.From(category));
    }

    private static async Task<Results<Ok<CategoryResponse>, NotFound>> RestoreCategory(Guid id, AppDbContext db)
    {
        if (await db.Set<Category>().FindAsync(id) is not { } category)
            return TypedResults.NotFound();

        category.Restore();
        await db.SaveChangesAsync();
        return TypedResults.Ok(CategoryResponse.From(category));
    }

    /// <summary>Moves everything that used this category to the target, then archives it; returns the target</summary>
    private static async Task<Results<Ok<CategoryResponse>, NotFound>> MergeCategory(
        Guid id, MergeCategoryRequest request, AppDbContext db, TimeProvider clock)
    {
        if (await db.Set<Category>().FindAsync(id) is not { } category)
            return TypedResults.NotFound();
        var target = await db.Set<Category>().FindAsync(request.IntoId)
            ?? throw new LedgerRuleException("intoId", "That category doesn't exist");

        category.MergeInto(target, clock.GetUtcNow());
        foreach (var payee in await db.Set<Payee>().Where(p => p.DefaultCategoryId == id).ToListAsync())
            payee.MoveDefaultCategory(target);
        foreach (var line in await db.Set<TransactionLine>().Where(l => l.CategoryId == id).ToListAsync())
            line.MoveToCategory(target);
        await db.SaveChangesAsync();
        return TypedResults.Ok(CategoryResponse.From(target));
    }
}
