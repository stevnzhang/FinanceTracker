using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class ReviewStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Review",
                table: "Transactions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Reviewed");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Review",
                table: "Transactions",
                sql: "\"Review\" IN ('Unreviewed', 'Reviewed', 'Skipped')");

            // What a bank sync brought in is yours to look at; everything else you entered or confirmed. Last, since PostgreSQL refuses to alter a table just updated
            migrationBuilder.Sql("""UPDATE "Transactions" SET "Review" = 'Unreviewed' WHERE "BankName" IS NOT NULL OR "IsWaiting";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Review",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "Review",
                table: "Transactions");
        }
    }
}
