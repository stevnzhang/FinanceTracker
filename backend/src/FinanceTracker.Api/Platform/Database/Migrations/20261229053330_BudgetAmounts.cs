using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class BudgetAmounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BudgetAmounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BudgetAmounts", x => x.Id);
                    table.CheckConstraint("CK_BudgetAmounts_Amount", "\"Amount\" >= 0 AND \"Amount\" = round(\"Amount\", 2)");
                    table.CheckConstraint("CK_BudgetAmounts_Kind", "\"Kind\" IN ('Income', 'Bills', 'Spending')");
                    table.CheckConstraint("CK_BudgetAmounts_MonthStart", "extract(day FROM \"Month\") = 1");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetAmounts_Kind_Month",
                table: "BudgetAmounts",
                columns: new[] { "Kind", "Month" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BudgetAmounts");
        }
    }
}
