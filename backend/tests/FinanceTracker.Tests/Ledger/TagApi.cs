using FinanceTracker.Api.Modules.Ledger.Features.ManageTags;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;

namespace FinanceTracker.Tests.Ledger;

/// <summary>Calls the tag API the way the frontend does</summary>
internal static class TagApi
{
    public static Task<TagResponse> CreateTagAsync(this HttpClient api, string? name = null, int color = 1) =>
        api.SendOkAsync<TagResponse>(HttpMethod.Post, "/api/tags",
            new CreateTagRequest(Guid.NewGuid(), name ?? "Tag " + Guid.NewGuid().ToString("N")[..8], color));

    public static Task<List<TagResponse>> TagsAsync(this HttpClient api) => api.SendOkAsync<List<TagResponse>>(HttpMethod.Get, "/api/tags");

    public static Task<TagsAdded> AddTagsAsync(this HttpClient api, IEnumerable<Guid> ids, params Guid[] tags) =>
        api.SendOkAsync<TagsAdded>(HttpMethod.Post, "/api/transactions/tags", new AddTagsRequest([.. ids], [.. tags]));

    public static Task<TransactionResponse> GetTransactionAsync(this HttpClient api, Guid id) =>
        api.SendOkAsync<TransactionResponse>(HttpMethod.Get, $"/api/transactions/{id}");

    /// <summary>Saves the transaction with these tags on its only line</summary>
    public static Task<TransactionResponse> TagAsync(this HttpClient api, TransactionResponse t, params Guid[] tags) =>
        api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{t.Id}",
            t.ToUpdate() with { Lines = [new(t.Lines.Single().CategoryId, t.Amount, tags)] });
}
