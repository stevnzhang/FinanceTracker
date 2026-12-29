using Npgsql;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

/// <summary>The database itself refuses money that doesn't add up, even when written around the app</summary>
public class LedgerDatabaseTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R02_The_database_refuses_lines_that_dont_add_up()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var transaction = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m));

        await AssertRefusedAsync("""UPDATE "TransactionLines" SET "Amount" = -9.00 WHERE "TransactionId" = @id""", transaction.Id);
    }

    [Fact]
    public async Task R07_The_database_refuses_transfer_legs_that_dont_cancel_out()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var leg = (await api.CreateTransferAsync(checking.Id, other.Id, 100.00m)).Legs[0];

        await AssertRefusedAsync("""
            UPDATE "Transactions" SET "Amount" = "Amount" * 2 WHERE "Id" = @id;
            UPDATE "TransactionLines" SET "Amount" = "Amount" * 2 WHERE "TransactionId" = @id;
            """, leg.Id);
    }

    [Fact]
    public async Task R25_The_database_refuses_a_transfer_line_on_a_categorized_transaction()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var transaction = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m));

        await AssertRefusedAsync("""
            UPDATE "TransactionLines" SET "CategoryId" = (SELECT "Id" FROM "Categories" WHERE "Role" = 'Transfer')
             WHERE "TransactionId" = @id
            """, transaction.Id);
    }

    [Fact]
    public async Task R27_The_database_refuses_fractions_of_a_cent()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var transaction = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m));

        await AssertRefusedAsync("""UPDATE "Transactions" SET "Amount" = -10.005 WHERE "Id" = @id""", transaction.Id);
    }

    // Runs the change in its own transaction; the deferred checks fire when it commits
    private async Task AssertRefusedAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction) { Parameters = { new("id", id) } };
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        });

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }
}
