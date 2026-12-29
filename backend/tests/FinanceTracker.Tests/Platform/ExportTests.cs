using System.IO.Compression;
using System.Text.Json;
using FinanceTracker.Tests.Ledger;

namespace FinanceTracker.Tests.Platform;

public class ExportTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Export_as_CSV_has_a_file_per_table_and_leaves_out_the_password()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = browser;
        var account = await browser.CreateAccountAsync();

        using var response = await browser.GetAsync("/api/export/csv");
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());

        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        var names = zip.Entries.Select(e => e.Name).ToList();
        Assert.Contains("Transactions.csv", names);
        Assert.DoesNotContain("Owner.csv", names);
        using var accounts = new StreamReader(zip.GetEntry("Accounts.csv")!.Open());
        var text = await accounts.ReadToEndAsync();
        Assert.StartsWith("Id,", text);
        Assert.Contains(account.Name, text);
    }

    [Fact]
    public async Task Export_as_JSON_holds_every_table_by_name_and_leaves_out_the_password()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = browser;
        var account = await browser.CreateAccountAsync();

        using var response = await browser.GetAsync("/api/export/json");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.False(json.RootElement.TryGetProperty("Owner", out var _));
        var exported = json.RootElement.GetProperty("Accounts").EnumerateArray().Single();
        Assert.Equal(account.Name, exported.GetProperty("Name").GetString());
    }
}
