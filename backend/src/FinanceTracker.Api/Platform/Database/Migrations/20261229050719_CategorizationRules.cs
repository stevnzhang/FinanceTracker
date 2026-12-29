using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class CategorizationRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CategorizationRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Keyword = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NameMatch = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    AmountMatch = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AmountTo = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    Direction = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    After = table.Column<DateOnly>(type: "date", nullable: true),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    PayeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Ignore = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategorizationRules", x => x.Id);
                    table.CheckConstraint("CK_CategorizationRules_Amount", "\"Amount\" >= 0 AND \"Amount\" = round(\"Amount\", 2)");
                    table.CheckConstraint("CK_CategorizationRules_AmountMatch", "\"AmountMatch\" IN ('Equal', 'Between', 'Less', 'Greater')");
                    table.CheckConstraint("CK_CategorizationRules_AmountTo", "(\"AmountMatch\" = 'Between') = (\"AmountTo\" IS NOT NULL) AND \"AmountTo\" >= \"Amount\" AND \"AmountTo\" = round(\"AmountTo\", 2)");
                    table.CheckConstraint("CK_CategorizationRules_Direction", "\"Direction\" IN ('Any', 'Out', 'In')");
                    table.CheckConstraint("CK_CategorizationRules_Ignore", "\"Ignore\" IN ('None', 'Budget', 'Everything')");
                    table.CheckConstraint("CK_CategorizationRules_NameMatch", "\"NameMatch\" IN ('Contains', 'Exactly')");
                    table.CheckConstraint("CK_CategorizationRules_NameOrAmount", "\"Keyword\" IS NOT NULL OR \"Amount\" IS NOT NULL");
                    table.CheckConstraint("CK_CategorizationRules_SetsSomething", "\"CategoryId\" IS NOT NULL OR \"PayeeId\" IS NOT NULL OR \"Ignore\" <> 'None'");
                    table.ForeignKey(
                        name: "FK_CategorizationRules_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CategorizationRules_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CategorizationRules_Payees_PayeeId",
                        column: x => x.PayeeId,
                        principalTable: "Payees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CategorizationRules_AccountId",
                table: "CategorizationRules",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CategorizationRules_CategoryId",
                table: "CategorizationRules",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_CategorizationRules_PayeeId",
                table: "CategorizationRules",
                column: "PayeeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CategorizationRules");
        }
    }
}
