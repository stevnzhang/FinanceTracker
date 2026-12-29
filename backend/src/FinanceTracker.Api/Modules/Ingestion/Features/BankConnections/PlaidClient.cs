using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;

/// <summary>Plaid refused or could not be reached; the message is safe to show</summary>
public sealed class PlaidException(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}

public sealed record PlaidBalances(decimal? Current);
public sealed record PlaidAccount(string AccountId, string Name, string? Mask, string? Type = null, string? Subtype = null, PlaidBalances? Balances = null);
/// <summary>Plaid's amounts are positive for money out</summary>
public sealed record PlaidTransaction(
    string TransactionId, string AccountId, decimal Amount, DateOnly Date, DateOnly? AuthorizedDate,
    string Name, string? OriginalDescription, bool Pending, string? MerchantName = null, PlaidCategory? PersonalFinanceCategory = null,
    string? PendingTransactionId = null);
public sealed record PlaidCategory(string? Detailed);

public sealed record PlaidRemoved(string TransactionId);

public sealed record PlaidPage(
    List<PlaidTransaction> Added, List<PlaidTransaction> Modified, List<PlaidRemoved> Removed,
    string NextCursor, bool HasMore, string? TransactionsUpdateStatus);

/// <summary>The few Plaid calls the app makes, over plain HTTP</summary>
public sealed class PlaidClient(HttpClient http, IConfiguration configuration)
{
    // Only Plaid's own two addresses, so no setting can send the keys anywhere else
    private string Host => configuration["Plaid:Environment"] switch
    {
        null or "" or "sandbox" => "https://sandbox.plaid.com",
        "production" => "https://production.plaid.com",
        _ => throw new PlaidException("PLAID_ENV must be sandbox or production"),
    };

    public bool Live => Host == "https://production.plaid.com";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public bool Configured => !string.IsNullOrEmpty(configuration["Plaid:ClientId"]) && !string.IsNullOrEmpty(configuration["Plaid:Secret"]);

    public sealed record Item(string AccessToken, string ItemId);
    private sealed record LinkTokenBody([property: JsonPropertyName("link_token")] string Value);
    private sealed record AccountsBody(List<PlaidAccount> Accounts);
    private sealed record Failure(string? ErrorCode);

    /// <summary>With an access token the window repairs that bank's sign-in instead of adding a bank</summary>
    public async Task<string> CreateLinkTokenAsync(string? accessToken, CancellationToken ct)
    {
        Dictionary<string, object> body = new()
        {
            ["client_name"] = "FinanceTracker",
            ["language"] = "en",
            ["country_codes"] = new[] { "US" },
            ["user"] = new { client_user_id = "owner" },
        };
        if (accessToken is null)
        {
            body["products"] = new[] { "transactions" };
            // Plaid's maximum, and it can't be raised after the bank is connected
            body["transactions"] = new { days_requested = 730 };
        }
        else
            body["access_token"] = accessToken;
        return (await PostAsync<LinkTokenBody>("/link/token/create", body, ct)).Value;
    }

    public Task<Item> ExchangeAsync(string publicToken, CancellationToken ct) =>
        PostAsync<Item>("/item/public_token/exchange", new() { ["public_token"] = publicToken }, ct);

    /// <summary>Ends the app's access to a bank for good</summary>
    public async Task RemoveAsync(string accessToken, CancellationToken ct)
    {
        try
        {
            await PostAsync<JsonElement>("/item/remove", new() { ["access_token"] = accessToken }, ct);
        }
        // Already gone, or a test bank on the live setting; a real token refused may still have access, so that is an error
        catch (PlaidException error) when (error.Code == "ITEM_NOT_FOUND"
            || (error.Code == "INVALID_ACCESS_TOKEN" && accessToken.StartsWith("access-sandbox-", StringComparison.Ordinal)))
        {
        }
    }

    public async Task<List<PlaidAccount>> AccountsAsync(string accessToken, CancellationToken ct) =>
        (await PostAsync<AccountsBody>("/accounts/get", new() { ["access_token"] = accessToken }, ct)).Accounts;

    public async Task<PlaidPage> SyncAsync(string accessToken, string? cursor, CancellationToken ct)
    {
        Dictionary<string, object> body = new()
        {
            ["access_token"] = accessToken,
            ["count"] = 500,
            ["options"] = new { include_original_description = true },
        };
        if (cursor is not null)
            body["cursor"] = cursor;
        var page = await PostAsync<PlaidPage>("/transactions/sync", body, ct);
        return page with { Added = InCents(page.Added), Modified = InCents(page.Modified) };
    }

    // Amounts are dollars and cents, but can arrive with stray decimals
    private static List<PlaidTransaction> InCents(List<PlaidTransaction> transactions) =>
        transactions.Select(t => t with { Amount = decimal.Round(t.Amount, 2, MidpointRounding.AwayFromZero) }).ToList();

    private async Task<T> PostAsync<T>(string path, Dictionary<string, object> body, CancellationToken ct)
    {
        if (!Configured)
            throw new PlaidException("Plaid keys are not set");
        body["client_id"] = configuration["Plaid:ClientId"]!;
        body["secret"] = configuration["Plaid:Secret"]!;
        var url = Host + path;
        try
        {
            using var response = await http.PostAsJsonAsync(url, body, ct);
            if (response.IsSuccessStatusCode)
                return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;
            var failure = await response.Content.ReadFromJsonAsync<Failure>(Json, ct);
            throw new PlaidException($"Plaid refused: {failure?.ErrorCode ?? response.StatusCode.ToString()}", failure?.ErrorCode);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException || (error is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new PlaidException("Plaid could not be reached");
        }
    }
}
