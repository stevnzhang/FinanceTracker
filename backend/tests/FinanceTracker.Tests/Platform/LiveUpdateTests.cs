using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinanceTracker.Tests.Platform;

/// <summary>Telling the other open pages that something changed</summary>
public class LiveUpdateTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task A_save_reaches_the_other_open_pages_but_not_the_one_that_made_it()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = browser;
        using var phone = await OpenAsync(browser, "phone");
        using var desktop = await OpenAsync(browser, "desktop");

        await AddCategoryAsync(browser, "phone", "Hobbies", HttpStatusCode.Created);
        Assert.Equal("event: changed", await NextEventAsync(desktop));

        // The phone's first signal is the desktop's save, so its own was never sent to it
        var next = NextEventAsync(phone);
        await Task.Delay(300);
        Assert.False(next.IsCompleted);
        await AddCategoryAsync(browser, "desktop", "Garden", HttpStatusCode.Created);
        Assert.Equal("event: changed", await next);
    }

    [Fact]
    public async Task Reading_and_refused_saves_send_nothing()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = browser;
        using var desktop = await OpenAsync(browser, "desktop");

        (await browser.GetAsync("/api/categories")).EnsureSuccessStatusCode();
        await AddCategoryAsync(browser, "phone", "", HttpStatusCode.BadRequest);

        var next = NextEventAsync(desktop);
        await Task.Delay(300);
        Assert.False(next.IsCompleted);
    }

    [Fact]
    public async Task A_rule_preview_announces_nothing()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = browser;
        using var desktop = await OpenAsync(browser, "desktop");

        (await browser.GetAsync("/api/rules/preview?keyword=Bistro&ignore=Budget")).EnsureSuccessStatusCode();

        var next = NextEventAsync(desktop);
        await Task.Delay(300);
        Assert.False(next.IsCompleted);
    }

    [Fact]
    public async Task Listening_needs_sign_in()
    {
        using var browser = fixture.CreateBrowser();
        var response = await browser.GetAsync("/api/live?page=x", HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Open_pages_do_not_hold_up_a_shutdown()
    {
        var (app, browser) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = browser;
        using var desktop = await OpenAsync(browser, "desktop");

        var end = desktop.ReadToEndAsync();
        app.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        await end.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task<StreamReader> OpenAsync(HttpClient browser, string page)
    {
        var response = await browser.GetAsync($"/api/live?page={page}", HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        Assert.Equal("event: ready", await NextEventAsync(reader));
        return reader;
    }

    private static async Task<string> NextEventAsync(StreamReader reader)
    {
        while (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)) is { } line)
            if (line.StartsWith("event:")) return line;
        return "ended";
    }

    private static async Task AddCategoryAsync(HttpClient browser, string page, string name, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/categories")
        {
            Content = JsonContent.Create(new { id = Guid.NewGuid(), name, icon = "shopping", kind = "Expense", isFixed = false }),
        };
        request.Headers.Add("X-Page", page);
        Assert.Equal(expected, (await browser.SendAsync(request)).StatusCode);
    }
}
