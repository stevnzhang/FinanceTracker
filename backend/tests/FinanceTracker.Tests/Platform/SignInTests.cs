using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FinanceTracker.Api.Platform.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Platform;

/// <summary>Signing in and out, the wrong-password pause and the session cookie</summary>
public class SignInTests(ApiFixture fixture) : IClassFixture<ApiFixture>, IAsyncLifetime
{
    private const string Password = "correct horse battery";

    // Every test starts from a known password with no pause and no wrong tries
    public async Task InitializeAsync()
    {
        await using var db = fixture.CreateDb();
        await PasswordReset.SetPasswordAsync(db, Password, TimeProvider.System);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Correct_password_signs_in()
    {
        using var browser = fixture.CreateBrowser();
        Assert.False((await SessionAsync(browser)).SignedIn);

        var response = await SignInAsync(browser, Password);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True((await SessionAsync(browser)).SignedIn);
    }

    [Theory]
    [InlineData("Development", "true", "sandbox", true)]
    [InlineData("Development", "", "sandbox", false)]
    [InlineData("Development", "true", "production", false)]
    [InlineData("Production", "true", "sandbox", false)]
    public async Task Only_the_test_copy_without_a_real_bank_can_skip_the_password(string environment, string skip, string plaid, bool signedIn)
    {
        var database = await fixture.CreateDatabaseAsync();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment(environment);
            host.UseSetting("ConnectionStrings:Default", database);
            host.UseSetting("Auth:SkipPassword", skip);
            host.UseSetting("Plaid:Environment", plaid);
        });
        using var browser = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(signedIn, (await SessionAsync(browser)).SignedIn);
        Assert.Equal(signedIn ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/accounts")).StatusCode);
    }

    [Fact]
    public async Task R28_Session_names_the_configured_time_zone_as_an_IANA_name()
    {
        using var browser = fixture.CreateBrowser();

        var zone = TimeZoneInfo.FindSystemTimeZoneById((await SessionAsync(browser)).TimeZone);

        Assert.True(zone.HasIanaId);
        Assert.Equal(TimeZoneInfo.Local.BaseUtcOffset, zone.BaseUtcOffset);
    }

    [Fact]
    public async Task Cookie_is_HttpOnly_Secure_and_SameSite_Strict()
    {
        using var browser = fixture.CreateBrowser();

        var cookie = SessionCookie(await SignInAsync(browser, Password));

        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task Keep_me_signed_in_lasts_90_days_otherwise_until_the_browser_closes()
    {
        using var browser = fixture.CreateBrowser();

        var kept = SessionCookie(await SignInAsync(browser, Password, keepSignedIn: true));
        var notKept = SessionCookie(await SignInAsync(browser, Password, keepSignedIn: false));

        var expires = DateTimeOffset.Parse(kept.Split("expires=")[1].Split(';')[0]);
        Assert.InRange(expires - DateTimeOffset.UtcNow, TimeSpan.FromDays(89.9), TimeSpan.FromDays(90.1));
        Assert.DoesNotContain("expires=", notKept);
    }

    [Fact]
    public async Task Wrong_password_says_how_many_tries_are_left_then_pauses_for_15_minutes()
    {
        using var browser = fixture.CreateBrowser();

        for (var triesLeft = 4; triesLeft >= 1; triesLeft--)
        {
            var wrong = await SignInAsync(browser, "wrong password");
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            Assert.Equal(new SignInProblem("wrong-password", TriesLeft: triesLeft), await ProblemAsync(wrong));
        }

        var fifth = await SignInAsync(browser, "wrong password");
        Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);
        Assert.Equal(15 * 60, (await ProblemAsync(fifth)).RetryAfterSeconds);

        // While paused, even the right password is refused
        var right = await SignInAsync(browser, Password);
        Assert.Equal(HttpStatusCode.TooManyRequests, right.StatusCode);
        Assert.Equal("paused", (await ProblemAsync(right)).Code);
        Assert.False((await SessionAsync(browser)).SignedIn);
    }

    [Fact]
    public async Task Sign_in_works_again_once_the_pause_is_over()
    {
        await using (var db = fixture.CreateDb())
        {
            var owner = await db.Owner.SingleAsync();
            owner.LockedUntil = DateTimeOffset.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }
        using var browser = fixture.CreateBrowser();

        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(browser, Password)).StatusCode);
    }

    [Fact]
    public async Task A_right_password_resets_the_wrong_password_count()
    {
        using var browser = fixture.CreateBrowser();
        await SignInAsync(browser, "wrong password");
        await SignInAsync(browser, Password);

        var wrong = await SignInAsync(browser, "wrong password");

        Assert.Equal(4, (await ProblemAsync(wrong)).TriesLeft);
    }

    [Fact]
    public async Task Endpoints_require_sign_in_unless_marked_public()
    {
        using var browser = fixture.CreateBrowser();

        var response = await browser.PostAsync("/api/auth/sign-out-everywhere", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Every_api_endpoint_refuses_a_signed_out_browser_unless_marked_public()
    {
        using var browser = fixture.CreateBrowser();
        var endpoints = fixture.App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/") == true && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .ToList();
        Assert.NotEmpty(endpoints);

        foreach (var endpoint in endpoints)
        {
            var url = Regex.Replace(endpoint.RoutePattern.RawText!, @"\{[^}]+\}", Guid.NewGuid().ToString()).TrimEnd('/');
            foreach (var method in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            {
                // Endpoints match only the content type they read: JSON, or a form for uploads
                var response = await browser.SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
                {
                    Content = method is "POST" or "PUT" ? (ReadsForm(endpoint) ? new MultipartFormDataContent() : JsonContent.Create(new { })) : null,
                });
                Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {url} answered {(int)response.StatusCode}");
            }
        }
    }

    private static bool ReadsForm(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Http.Metadata.IAcceptsMetadata>()?.ContentTypes.Contains("multipart/form-data") == true;

    [Fact]
    public async Task Sign_out_ends_this_session()
    {
        using var browser = fixture.CreateBrowser();
        await SignInAsync(browser, Password);

        await browser.PostAsync("/api/auth/sign-out", null);

        Assert.False((await SessionAsync(browser)).SignedIn);
    }

    [Fact]
    public async Task Sign_out_everywhere_ends_every_session()
    {
        using var phone = fixture.CreateBrowser();
        using var laptop = fixture.CreateBrowser();
        await SignInAsync(phone, Password);
        await SignInAsync(laptop, Password);

        Assert.Equal(HttpStatusCode.NoContent, (await laptop.PostAsync("/api/auth/sign-out-everywhere", null)).StatusCode);

        Assert.False((await SessionAsync(phone)).SignedIn);
        Assert.False((await SessionAsync(laptop)).SignedIn);
    }

    [Fact]
    public async Task Resetting_the_password_signs_out_every_device_and_clears_a_pause()
    {
        using var phone = fixture.CreateBrowser();
        await SignInAsync(phone, Password);
        for (var i = 0; i < SignInRules.MaxWrongPasswords; i++) await SignInAsync(phone, "wrong password");

        await using (var db = fixture.CreateDb())
            await PasswordReset.SetPasswordAsync(db, "a new password", TimeProvider.System);

        Assert.False((await SessionAsync(phone)).SignedIn);
        Assert.Equal(HttpStatusCode.NoContent, (await SignInAsync(phone, "a new password")).StatusCode);
    }

    [Fact]
    public async Task Without_a_password_sign_in_explains_how_to_set_one()
    {
        await using (var db = fixture.CreateDb())
            await db.Owner.ExecuteDeleteAsync();
        using var browser = fixture.CreateBrowser();

        var response = await SignInAsync(browser, Password);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("no-password", (await ProblemAsync(response)).Code);
        Assert.False((await SessionAsync(browser)).PasswordSet);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient browser, string password, bool keepSignedIn = true) =>
        browser.PostAsJsonAsync("/api/auth/sign-in", new SignInRequest(password, keepSignedIn));

    private static async Task<SessionResponse> SessionAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<SessionResponse>("/api/auth/session"))!;

    private static async Task<SignInProblem> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<SignInProblem>())!;

    private static string SessionCookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("ft_session=")).ToLowerInvariant();
}
