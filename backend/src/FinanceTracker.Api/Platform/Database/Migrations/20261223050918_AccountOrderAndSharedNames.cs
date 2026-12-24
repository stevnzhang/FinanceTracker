using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class AccountOrderAndSharedNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "Accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing accounts keep the order they were shown in, by name
            migrationBuilder.Sql("""
                UPDATE "Accounts" a SET "SortOrder" = o.place
                  FROM (SELECT "Id", row_number() OVER (ORDER BY "Name") - 1 AS place FROM "Accounts") o
                 WHERE o."Id" = a."Id";
                DROP INDEX "IX_Accounts_Name";
                CREATE UNIQUE INDEX "IX_Accounts_Name_LastFour" ON "Accounts" (lower("Name"), coalesce("LastFour", '')) WHERE "DeletedAt" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX "IX_Accounts_Name_LastFour";
                CREATE UNIQUE INDEX "IX_Accounts_Name" ON "Accounts" (lower("Name")) WHERE "DeletedAt" IS NULL;
                """);

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "Accounts");
        }
    }
}
