using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <summary>Puts back the phone number a payment went to, and forgets bank names that matched every payment</summary>
    public partial class KeepPaymentPhoneNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "ImportRecords"
                   SET "CleanedDescription" = "CleanedDescription" || ' ' || substring(upper("Description") from 'PAYMENT (?:TO|FROM)\s+(\d{10,11})(?![[:alpha:]\d])')
                 WHERE "CleanedDescription" ~ '\mPAYMENT (TO|FROM)$'
                   AND upper("Description") ~ 'PAYMENT (TO|FROM)\s+\d{10,11}(?![[:alpha:]\d])';
                UPDATE "PayeeBankNames" SET "DeletedAt" = now()
                 WHERE "Name" ~ '\mPAYMENT (TO|FROM)$' AND "DeletedAt" IS NULL;
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
