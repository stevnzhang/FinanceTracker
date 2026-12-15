using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class AccountsCategoriesPayees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Class = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Institution = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    CountsAsSaving = table.Column<bool>(type: "boolean", nullable: false),
                    ManualOnly = table.Column<bool>(type: "boolean", nullable: false),
                    TrackedBy = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accounts", x => x.Id);
                    table.CheckConstraint("CK_Accounts_Class", "\"Class\" IN ('Asset', 'Liability')");
                    table.CheckConstraint("CK_Accounts_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("CK_Accounts_TrackedBy", "\"TrackedBy\" IN ('Transactions', 'Balance')");
                    table.CheckConstraint("CK_Accounts_Type", "\"Type\" IN ('Checking', 'Savings', 'CreditCard', 'Cash', 'PaymentApp', 'Brokerage', 'Retirement', 'Loan', 'Other')");
                });

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Icon = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    IsFixed = table.Column<bool>(type: "boolean", nullable: false),
                    Role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MergedIntoId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                    table.CheckConstraint("CK_Categories_BuiltInKinds", "(\"Role\" IS NULL) = (\"Kind\" IN ('Income', 'Expense'))");
                    table.CheckConstraint("CK_Categories_FixedIsExpense", "NOT \"IsFixed\" OR \"Kind\" = 'Expense'");
                    table.CheckConstraint("CK_Categories_Kind", "\"Kind\" IN ('Income', 'Expense', 'Transfer', 'Equity')");
                    table.CheckConstraint("CK_Categories_Role", "\"Role\" IS NULL OR \"Role\" IN ('Transfer', 'OpeningBalance', 'BalanceAdjustment')");
                    table.ForeignKey(
                        name: "FK_Categories_Categories_MergedIntoId",
                        column: x => x.MergedIntoId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    DefaultCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MergedIntoId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payees", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Payees_Categories_DefaultCategoryId",
                        column: x => x.DefaultCategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payees_Payees_MergedIntoId",
                        column: x => x.MergedIntoId,
                        principalTable: "Payees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_MergedIntoId",
                table: "Categories",
                column: "MergedIntoId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Role",
                table: "Categories",
                column: "Role",
                unique: true,
                filter: "\"Role\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Payees_DefaultCategoryId",
                table: "Payees",
                column: "DefaultCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Payees_MergedIntoId",
                table: "Payees",
                column: "MergedIntoId");

            // Names are unique per table ignoring case; archived names stay taken so history stays unambiguous
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_Accounts_Name" ON "Accounts" (lower("Name")) WHERE "DeletedAt" IS NULL;
                CREATE UNIQUE INDEX "IX_Categories_Name" ON "Categories" (lower("Name")) WHERE "DeletedAt" IS NULL;
                CREATE UNIQUE INDEX "IX_Payees_Name" ON "Payees" (lower("Name")) WHERE "DeletedAt" IS NULL;
                """);

            // Starting categories, then the built-in ones the app itself uses
            migrationBuilder.Sql("""
                INSERT INTO "Categories" ("Id", "Name", "Icon", "Kind", "IsFixed", "Role", "CreatedAt", "UpdatedAt") VALUES
                    (gen_random_uuid(), 'Rent', 'rent', 'Expense', true, NULL, now(), now()),
                    (gen_random_uuid(), 'Groceries', 'groceries', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Restaurants', 'restaurants', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Shopping', 'shopping', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Leisure', 'leisure', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Travel', 'travel', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Gifts', 'gifts', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Transportation', 'transportation', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Subscriptions', 'subscriptions', 'Expense', true, NULL, now(), now()),
                    (gen_random_uuid(), 'Health', 'health', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Fees & interest', 'percent', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Cash spending', 'coins', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Misc', 'misc', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Paybacks', 'paybacks', 'Expense', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Paycheck', 'paycheck', 'Income', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Rewards', 'rewards', 'Income', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Interest', 'percent', 'Income', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Other income', 'receipt', 'Income', false, NULL, now(), now()),
                    (gen_random_uuid(), 'Transfer', 'transfer', 'Transfer', false, 'Transfer', now(), now()),
                    (gen_random_uuid(), 'Opening balance', 'misc', 'Equity', false, 'OpeningBalance', now(), now()),
                    (gen_random_uuid(), 'Balance adjustment', 'misc', 'Equity', false, 'BalanceAdjustment', now(), now());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Accounts");

            migrationBuilder.DropTable(
                name: "Payees");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
