using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.ManageImports;
using FinanceTracker.Tests.Ledger;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>Calls the import API the way the frontend does</summary>
internal static class ImportApi
{
    /// <summary>A header no other test uses, since every test shares one database and formats are found by header</summary>
    public static string Header(string tag) => $"Date,Description,Amount,Ref {tag}";

    public static string File(string header, params string[] rows) => header + "\r\n" + string.Join("\r\n", rows) + "\r\n";

    public static Task<HttpResponseMessage> PostFilesAsync(
        this HttpClient api, string url, IEnumerable<(string Name, string Text)> files, IEnumerable<MappingInput>? mappings = null)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, text) in files)
            form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(text)), "Files", name);
        if (mappings is not null)
            form.Add(new StringContent(JsonSerializer.Serialize(mappings, LedgerApi.Json)), "Mappings");
        return api.PostAsync(url, form);
    }

    public static async Task<PreviewResponse> PreviewAsync(
        this HttpClient api, IEnumerable<(string Name, string Text)> files, IEnumerable<MappingInput>? mappings = null)
    {
        var response = await api.PostFilesAsync("/api/imports/preview", files, mappings);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PreviewResponse>(LedgerApi.Json))!;
    }

    public static async Task<ImportResponse> ImportAsync(
        this HttpClient api, IEnumerable<(string Name, string Text)> files, IEnumerable<MappingInput>? mappings = null)
    {
        var response = await api.PostFilesAsync("/api/imports", files, mappings);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ImportResponse>(LedgerApi.Json))!;
    }

    /// <summary>The columns the app would guess for a header like Header(), with the account picked</summary>
    public static MappingInput Choose(string fileName, Guid accountId, bool save = false) =>
        new(fileName, accountId, [Api.Modules.Ingestion.Domain.ColumnRole.Date, Api.Modules.Ingestion.Domain.ColumnRole.Description,
            Api.Modules.Ingestion.Domain.ColumnRole.Amount, Api.Modules.Ingestion.Domain.ColumnRole.Ignore], false, "M/d/yyyy", save);

    public static async Task<List<ImportBatchResponse>> BatchesAsync(this HttpClient api, Guid accountId) =>
        (await api.GetFromJsonAsync<List<ImportBatchResponse>>($"/api/accounts/{accountId}/imports", LedgerApi.Json))!;
}
