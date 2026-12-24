using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <summary>Puts an account's last 4 digits back in descriptions cleaned before they were kept</summary>
    public partial class KeepAccountDigits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "ImportRecords"
                   SET "CleanedDescription" = regexp_replace("CleanedDescription", '(\.{2,}|ENDING IN)(?=\s|$)',
                           substring(upper("Description") from '((?:\.{2,}|ENDING IN )\d{4})(?![[:alpha:]\d])'))
                 WHERE upper("Description") ~ '(\.{2,}|ENDING IN )\d{4}(?![[:alpha:]\d])'
                   AND "CleanedDescription" ~ '(\.{2,}|ENDING IN)(\s|$)'
                   AND "CleanedDescription" !~ '(\.{2,}|ENDING IN )\d{4}(?![[:alpha:]\d])';
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
