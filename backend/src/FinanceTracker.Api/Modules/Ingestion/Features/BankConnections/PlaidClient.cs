using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;

/// <summary>Plaid refused or could not be reached; the message is safe to show</summary>
public sealed class PlaidException(string message) : Exception(message);

/// <summary>The few Plaid calls the app makes, over plain HTTP</summary>
public sealed class PlaidClient(HttpClient http, IConfiguration configuration)
{
    // shortcut: Sandbox only, make the host a setting before the first real bank
    private const string Host = "https://sandbox.plaid.com";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public bool Configured => !string.IsNullOrEmpty(configuration["Plaid:ClientId"]) && !string.IsNullOrEmpty(configuration["Plaid:Secret"]);

    private sealed record LinkTokenBody([property: JsonPropertyName("link_token")] string Value);
    public sealed record Item(string AccessToken, string ItemId);
    private sealed record Failure(string? ErrorCode);

    public async Task<string> CreateLinkTokenAsync(CancellationToken ct) =>
        (await PostAsync<LinkTokenBody>("/link/token/create", new()
        {
            ["client_name"] = "FinanceTracker",
            ["language"] = "en",
            ["country_codes"] = new[] { "US" },
            ["user"] = new { client_user_id = "owner" },
            ["products"] = new[] { "transactions" },
            // Plaid's maximum, and it can't be raised after the bank is connected
            ["transactions"] = new { days_requested = 730 },
        }, ct)).Value;

    public Task<Item> ExchangeAsync(string publicToken, CancellationToken ct) =>
        PostAsync<Item>("/item/public_token/exchange", new() { ["public_token"] = publicToken }, ct);

    private async Task<T> PostAsync<T>(string path, Dictionary<string, object> body, CancellationToken ct)
    {
        if (!Configured)
            throw new PlaidException("Plaid keys are not set");
        body["client_id"] = configuration["Plaid:ClientId"]!;
        body["secret"] = configuration["Plaid:Secret"]!;
        try
        {
            using var response = await http.PostAsJsonAsync(Host + path, body, ct);
            if (response.IsSuccessStatusCode)
                return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;
            var failure = await response.Content.ReadFromJsonAsync<Failure>(Json, ct);
            throw new PlaidException($"Plaid refused: {failure?.ErrorCode ?? response.StatusCode.ToString()}");
        }
        catch (Exception error) when (error is HttpRequestException or JsonException)
        {
            throw new PlaidException("Plaid could not be reached");
        }
    }
}
