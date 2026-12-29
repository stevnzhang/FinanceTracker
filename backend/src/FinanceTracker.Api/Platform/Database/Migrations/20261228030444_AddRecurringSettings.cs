using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurringSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecurringSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Hidden = table.Column<bool>(type: "boolean", nullable: false),
                    Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Frequency = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    NextDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextDateAfter = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringSettings", x => x.Id);
                    table.CheckConstraint("CK_RecurringSettings_Amount", "\"Amount\" > 0 AND \"Amount\" = round(\"Amount\", 2)");
                    table.CheckConstraint("CK_RecurringSettings_Frequency", "\"Frequency\" IS NULL OR \"Frequency\" IN ('Weekly', 'Biweekly', 'Monthly', 'Quarterly', 'Yearly')");
                    table.CheckConstraint("CK_RecurringSettings_Type", "\"Type\" IS NULL OR \"Type\" IN ('Bill', 'Income', 'CardPayment', 'Transfer')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSettings_Key",
                table: "RecurringSettings",
                column: "Key",
                unique: true,
                filter: "\"DeletedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecurringSettings");
        }
    }
}
