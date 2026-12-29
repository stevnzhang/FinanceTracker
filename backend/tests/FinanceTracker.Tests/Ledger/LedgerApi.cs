using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Tests.Ledger;

/// <summary>Calls the ledger API the way the frontend does, with enums as names</summary>
internal static class LedgerApi
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>A name no other test uses, since the tests in a class share one database</summary>
    public static string Unique(string name) => $"{name} {Guid.NewGuid().ToString("N")[..8]}";

    public static readonly DateOnly OpeningDate = new(2026, 12, 31);

    /// <summary>An account tracked by transactions opens on the test ledger's opening date</summary>
    public static CreateAccountRequest NewAccount(
        string? name = null, bool countsAsSaving = false, TrackedBy trackedBy = TrackedBy.Transactions, decimal openingBalance = 0) =>
        new(Guid.NewGuid(), name ?? Unique("Checking"), AccountType.Checking, AccountClass.Asset, "Test Bank", "USD",
            countsAsSaving, ManualOnly: false, trackedBy,
            trackedBy == TrackedBy.Transactions ? openingBalance : null, trackedBy == TrackedBy.Transactions ? OpeningDate : null);

    public static UpdateAccountRequest ToUpdate(this AccountResponse a) =>
        new(a.Name, a.Type, a.Class, a.Institution, a.CountsAsSaving, a.ManualOnly, a.TrackedBy, a.OpeningBalance, a.OpeningDate, a.LastFour);

    /// <summary>The Misc category, the same in every copied database, for tests that don't care which category a transaction has</summary>
    public static Guid MiscCategoryId { get; set; }

    public static CreateTransactionRequest NewTransaction(Guid accountId, decimal amount, Guid? categoryId = null, DateOnly? date = null) =>
        new(Guid.NewGuid(), accountId, date ?? new DateOnly(2027, 1, 10), amount, null, null, null, null,
            [new LineInput(categoryId ?? MiscCategoryId, amount)]);

    public static UpdateTransactionRequest ToUpdate(this TransactionResponse t) =>
        new(t.AccountId, t.Date, t.Amount, t.PayeeId, t.Notes, t.OriginalAmount, t.OriginalCurrency,
            t.Lines.Select(l => new LineInput(l.CategoryId, l.Amount)).ToList());

    public static async Task<TransactionResponse> CreateTransactionAsync(this HttpClient api, CreateTransactionRequest request) =>
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, "/api/transactions", request);

    public static async Task<TransferResponse> CreateTransferAsync(this HttpClient api, Guid fromAccountId, Guid toAccountId, decimal amount, DateOnly? date = null) =>
        await api.SendOkAsync<TransferResponse>(HttpMethod.Post, "/api/transfers",
            new CreateTransferRequest(Guid.NewGuid(), fromAccountId, toAccountId, date ?? new DateOnly(2027, 1, 16), amount, null));

    public static async Task<List<TransactionResponse>> TransactionsAsync(this HttpClient api, Guid accountId) =>
        (await api.GetFromJsonAsync<List<TransactionResponse>>($"/api/transactions?accountId={accountId}", Json))!;

    public static async Task<CategoryResponse> CategoryAsync(this HttpClient api, string name) =>
        (await api.CategoriesAsync()).Single(c => c.Name == name);

    public static CreateCategoryRequest NewCategory(string? name = null, CategoryKind kind = CategoryKind.Expense, bool isFixed = false) =>
        new(Guid.NewGuid(), name ?? Unique("Coffee"), "coffee", kind, isFixed);

    public static async Task<AccountResponse> CreateAccountAsync(this HttpClient api, CreateAccountRequest? request = null) =>
        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, "/api/accounts", request ?? NewAccount());

    public static async Task<CategoryResponse> CreateCategoryAsync(this HttpClient api, CreateCategoryRequest? request = null) =>
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, "/api/categories", request ?? NewCategory());

    public static async Task<PayeeResponse> CreatePayeeAsync(this HttpClient api, Guid? defaultCategoryId = null) =>
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees", new CreatePayeeRequest(Guid.NewGuid(), Unique("Shop"), defaultCategoryId));

    public static async Task<List<CategoryResponse>> CategoriesAsync(this HttpClient api, bool includeArchived = false) =>
        (await api.GetFromJsonAsync<List<CategoryResponse>>($"/api/categories?includeArchived={includeArchived}", Json))!;

    public static async Task<List<PayeeResponse>> PayeesAsync(this HttpClient api, bool includeArchived = false) =>
        (await api.GetFromJsonAsync<List<PayeeResponse>>($"/api/payees?includeArchived={includeArchived}", Json))!;

    public static Task<HttpResponseMessage> SendAsync(this HttpClient api, HttpMethod method, string url, object? body = null) =>
        api.SendAsync(new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body, options: Json) });

    /// <summary>Sends and expects success, returning the body</summary>
    public static async Task<T> SendOkAsync<T>(this HttpClient api, HttpMethod method, string url, object? body = null)
    {
        var response = await api.SendAsync(method, url, body);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{method} {url} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>Sends and expects a 400 naming the input at fault; returns its message</summary>
    public static async Task<string> SendRefusedAsync(this HttpClient api, HttpMethod method, string url, object body, string field)
    {
        var response = await api.SendAsync(method, url, body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json))!;
        Assert.True(problem.Errors.ContainsKey(field), $"Expected an error for '{field}', got: {string.Join(", ", problem.Errors.Keys)}");
        return problem.Errors[field].Single();
    }
}
