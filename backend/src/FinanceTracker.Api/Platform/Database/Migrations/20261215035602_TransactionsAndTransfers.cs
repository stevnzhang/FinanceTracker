using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class TransactionsAndTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    PayeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    OriginalAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    OriginalCurrency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: true),
                    DayOrder = table.Column<int>(type: "integer", nullable: false),
                    TransferGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TransferAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transactions", x => x.Id);
                    table.CheckConstraint("CK_Transactions_AmountInCents", "\"Amount\" = round(\"Amount\", 2)");
                    table.CheckConstraint("CK_Transactions_OriginalAmount", "(\"OriginalAmount\" IS NULL) = (\"OriginalCurrency\" IS NULL)");
                    table.CheckConstraint("CK_Transactions_OriginalCurrency", "\"OriginalCurrency\" ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("CK_Transactions_Transfer", "(\"TransferGroupId\" IS NULL) = (\"TransferAccountId\" IS NULL)");
                    table.CheckConstraint("CK_Transactions_TransferHasNoPayee", "\"TransferGroupId\" IS NULL OR \"PayeeId\" IS NULL");
                    table.CheckConstraint("CK_Transactions_TransferToAnotherAccount", "\"TransferAccountId\" <> \"AccountId\"");
                    table.ForeignKey(
                        name: "FK_Transactions_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transactions_Accounts_TransferAccountId",
                        column: x => x.TransferAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transactions_Payees_PayeeId",
                        column: x => x.PayeeId,
                        principalTable: "Payees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TransactionLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionLines", x => x.Id);
                    table.CheckConstraint("CK_TransactionLines_AmountInCents", "\"Amount\" = round(\"Amount\", 2)");
                    table.ForeignKey(
                        name: "FK_TransactionLines_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransactionLines_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TransactionLines_CategoryId",
                table: "TransactionLines",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_TransactionLines_TransactionId",
                table: "TransactionLines",
                column: "TransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_AccountId_Date",
                table: "Transactions",
                columns: new[] { "AccountId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_Date_DayOrder",
                table: "Transactions",
                columns: new[] { "Date", "DayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_PayeeId",
                table: "Transactions",
                column: "PayeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_TransferAccountId",
                table: "Transactions",
                column: "TransferAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_TransferGroupId",
                table: "Transactions",
                column: "TransferGroupId");

            // Lines must add up and transfer legs must cancel out, checked at commit so a bug can't save bad data
            migrationBuilder.Sql("""
                CREATE FUNCTION ledger_check_transfer(group_id uuid) RETURNS void LANGUAGE plpgsql AS $$
                DECLARE
                    leg_count int;
                    leg_total numeric;
                BEGIN
                    SELECT count(*), coalesce(sum("Amount"), 0) INTO leg_count, leg_total
                      FROM "Transactions" WHERE "TransferGroupId" = group_id AND "DeletedAt" IS NULL;
                    IF leg_count > 2 THEN
                        RAISE EXCEPTION 'Transfer % has more than two legs', group_id USING ERRCODE = 'check_violation';
                    END IF;
                    IF leg_count = 2 AND (leg_total <> 0 OR EXISTS (
                        SELECT 1 FROM "Transactions" a
                          JOIN "Transactions" b ON b."TransferGroupId" = a."TransferGroupId" AND b."Id" <> a."Id" AND b."DeletedAt" IS NULL
                         WHERE a."TransferGroupId" = group_id AND a."DeletedAt" IS NULL AND a."TransferAccountId" <> b."AccountId")) THEN
                        RAISE EXCEPTION 'The legs of transfer % do not cancel out between its two accounts', group_id USING ERRCODE = 'check_violation';
                    END IF;
                END $$;

                CREATE FUNCTION ledger_check_transaction(transaction_id uuid) RETURNS void LANGUAGE plpgsql AS $$
                DECLARE
                    t "Transactions"%ROWTYPE;
                    line_count int;
                    line_total numeric;
                    transfer_lines int;
                    opening_lines int;
                BEGIN
                    SELECT * INTO t FROM "Transactions" WHERE "Id" = transaction_id;
                    IF NOT FOUND OR t."DeletedAt" IS NOT NULL THEN
                        RETURN;
                    END IF;

                    SELECT count(*), coalesce(sum(l."Amount"), 0),
                           count(*) FILTER (WHERE c."Role" = 'Transfer'),
                           count(*) FILTER (WHERE c."Role" = 'OpeningBalance')
                      INTO line_count, line_total, transfer_lines, opening_lines
                      FROM "TransactionLines" l LEFT JOIN "Categories" c ON c."Id" = l."CategoryId"
                     WHERE l."TransactionId" = transaction_id AND l."DeletedAt" IS NULL;

                    IF line_count = 0 THEN
                        RAISE EXCEPTION 'Transaction % has no lines', transaction_id USING ERRCODE = 'check_violation';
                    END IF;
                    IF line_total <> t."Amount" THEN
                        RAISE EXCEPTION 'The lines of transaction % do not add up to its amount', transaction_id USING ERRCODE = 'check_violation';
                    END IF;
                    IF (t."TransferGroupId" IS NOT NULL AND (line_count <> 1 OR transfer_lines <> 1))
                       OR (t."TransferGroupId" IS NULL AND transfer_lines > 0) THEN
                        RAISE EXCEPTION 'Transaction % mixes a transfer with categories', transaction_id USING ERRCODE = 'check_violation';
                    END IF;
                    IF opening_lines > 0 AND line_count <> 1 THEN
                        RAISE EXCEPTION 'Opening balance % has other lines', transaction_id USING ERRCODE = 'check_violation';
                    END IF;
                    IF opening_lines > 0 AND EXISTS (
                        SELECT 1 FROM "Transactions" o
                          JOIN "TransactionLines" ol ON ol."TransactionId" = o."Id" AND ol."DeletedAt" IS NULL
                          JOIN "Categories" oc ON oc."Id" = ol."CategoryId" AND oc."Role" = 'OpeningBalance'
                         WHERE o."AccountId" = t."AccountId" AND o."Id" <> t."Id" AND o."DeletedAt" IS NULL) THEN
                        RAISE EXCEPTION 'Account % has more than one opening balance', t."AccountId" USING ERRCODE = 'check_violation';
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM "Accounts" WHERE "Id" = t."AccountId" AND "TrackedBy" = 'Transactions') THEN
                        RAISE EXCEPTION 'Account % is not tracked by transactions', t."AccountId" USING ERRCODE = 'check_violation';
                    END IF;
                    IF t."TransferGroupId" IS NOT NULL THEN
                        PERFORM ledger_check_transfer(t."TransferGroupId");
                    END IF;
                END $$;

                CREATE FUNCTION ledger_check_changed_row() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_TABLE_NAME = 'Transactions' THEN
                        IF TG_OP <> 'DELETE' THEN
                            PERFORM ledger_check_transaction(NEW."Id");
                        END IF;
                        IF TG_OP <> 'INSERT' AND OLD."TransferGroupId" IS NOT NULL THEN
                            PERFORM ledger_check_transfer(OLD."TransferGroupId");
                        END IF;
                    ELSE
                        IF TG_OP <> 'DELETE' THEN
                            PERFORM ledger_check_transaction(NEW."TransactionId");
                        END IF;
                        IF TG_OP <> 'INSERT' THEN
                            PERFORM ledger_check_transaction(OLD."TransactionId");
                        END IF;
                    END IF;
                    RETURN NULL;
                END $$;

                CREATE CONSTRAINT TRIGGER "TR_Transactions_Check" AFTER INSERT OR UPDATE OR DELETE ON "Transactions"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION ledger_check_changed_row();
                CREATE CONSTRAINT TRIGGER "TR_TransactionLines_Check" AFTER INSERT OR UPDATE OR DELETE ON "TransactionLines"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION ledger_check_changed_row();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TransactionLines");

            migrationBuilder.DropTable(
                name: "Transactions");

            migrationBuilder.Sql("""
                DROP FUNCTION ledger_check_changed_row();
                DROP FUNCTION ledger_check_transaction(uuid);
                DROP FUNCTION ledger_check_transfer(uuid);
                """);
        }
    }
}
