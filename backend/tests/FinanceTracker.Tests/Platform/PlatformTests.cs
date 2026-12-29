using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Platform.Health;
using Npgsql;

namespace FinanceTracker.Tests.Platform;

public class PlatformTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Health_is_ok_when_the_database_is_reachable()
    {
        using var client = fixture.App.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", (await response.Content.ReadFromJsonAsync<HealthResponse>())!.Status);
    }

    [Fact]
    public async Task OpenApi_document_describes_the_api_for_the_generated_client()
    {
        using var client = fixture.App.CreateClient();

        var document = await client.GetStringAsync("/openapi/v1.json");

        Assert.Contains("\"/api/health\"", document);
        Assert.Contains("\"HealthResponse\"", document);
    }

    [Fact]
    public async Task Unknown_api_addresses_are_not_found_instead_of_opening_the_app()
    {
        using var client = fixture.App.CreateClient();

        var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("UPDATE \"ChangeLog\" SET \"Field\" = 'x'")]
    [InlineData("DELETE FROM \"ChangeLog\"")]
    [InlineData("TRUNCATE \"ChangeLog\"")]
    public async Task ChangeLog_is_append_only(string sql)
    {
        await using var db = await OpenAsync();
        await InsertChangeAsync(db, "Manual");

        var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(db, sql));

        Assert.Contains("append-only", error.MessageText);
    }

    [Theory]
    [InlineData("Manual", true)]
    [InlineData("Rule", true)]
    [InlineData("Sync", true)]
    [InlineData("Import:0b6f3c1e", true)]
    [InlineData("Guess", false)]
    public async Task ChangeLog_source_must_be_a_known_kind(string source, bool accepted)
    {
        await using var db = await OpenAsync();

        var insert = () => InsertChangeAsync(db, source);

        if (accepted) await insert();
        else Assert.Equal(PostgresErrorCodes.CheckViolation,
            (await Assert.ThrowsAsync<PostgresException>(insert)).SqlState);
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static Task InsertChangeAsync(NpgsqlConnection db, string source) => ExecuteAsync(db,
        $"""
        INSERT INTO "ChangeLog" ("Id", "EntityType", "EntityId", "Field", "Source", "ChangedAt")
        VALUES (gen_random_uuid(), 'Test', gen_random_uuid(), 'Name', '{source}', now())
        """);

    private static async Task ExecuteAsync(NpgsqlConnection db, string sql)
    {
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }
}
