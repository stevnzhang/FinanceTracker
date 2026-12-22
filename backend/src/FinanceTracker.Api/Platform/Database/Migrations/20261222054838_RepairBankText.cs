using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <summary>Repairs bank text imported before characters were repaired on import; Raw still holds the row as received</summary>
    public partial class RepairBankText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var column in new[] { "Description", "CleanedDescription", "BankCategory" })
                migrationBuilder.Sql($"""
                    UPDATE "ImportRecords"
                       SET "{column}" = trim(regexp_replace(
                               regexp_replace(replace(replace("{column}", '&amp;', '&'), '&AMP;', '&'), '([[:alpha:]])\?([[:alpha:]])', '\1''\2', 'g'),
                               '\s*(^|\s)\?+(?=\s|$)', '', 'g'))
                     WHERE "{column}" ~ '&(amp|AMP);|\?';
                    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
