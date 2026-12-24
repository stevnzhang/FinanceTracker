using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace FinanceTracker.Api.Platform.Live;

/// <summary>Tells the other open pages to reload after a save; it only says that something changed, never what</summary>
public sealed class LiveUpdates
{
    private readonly ConcurrentDictionary<Channel<string>, string> _pages = new();

    // Open connections would otherwise hold up a shutdown
    public LiveUpdates(IHostApplicationLifetime lifetime) => lifetime.ApplicationStopping.Register(() =>
    {
        foreach (var page in _pages.Keys) page.Writer.TryComplete();
    });

    public void Announce(string? fromPage)
    {
        foreach (var (channel, page) in _pages)
            if (page != fromPage) channel.Writer.TryWrite("changed");
    }

    public async IAsyncEnumerable<SseItem<string>> Listen(string page, [EnumeratorCancellation] CancellationToken ct)
    {
        // Room for one signal: several saves in a row need only one reload
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        _pages[channel] = page;
        try
        {
            yield return new SseItem<string>("", "ready");
            await foreach (var signal in channel.Reader.ReadAllAsync(ct))
                yield return new SseItem<string>("", signal);
        }
        finally
        {
            _pages.TryRemove(channel, out _);
        }
    }
}

public static class LiveUpdatesSetup
{
    private const string PageHeader = "X-Page";

    /// <summary>Announces every successful save once it is finished, so a reload always sees it</summary>
    public static void UseLiveUpdates(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            await next(context);
            var request = context.Request;
            if (request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
                && context.Response.StatusCode < StatusCodes.Status400BadRequest)
                context.RequestServices.GetRequiredService<LiveUpdates>().Announce(request.Headers[PageHeader]);
        });

    /// <summary>GET /api/live: a connection that stays open, named after the page so its own saves are not sent back to it</summary>
    public static void MapLiveUpdates(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/live", (string page, LiveUpdates live, CancellationToken ct) => TypedResults.ServerSentEvents(live.Listen(page, ct)))
            .ExcludeFromDescription();
}
