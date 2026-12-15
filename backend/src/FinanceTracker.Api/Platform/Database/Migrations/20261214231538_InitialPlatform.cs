using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceTracker.Api.Platform.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialPlatform : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChangeLog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityType = table.Column<string>(type: "text", nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Field = table.Column<string>(type: "text", nullable: false),
                    OldValue = table.Column<string>(type: "text", nullable: true),
                    NewValue = table.Column<string>(type: "text", nullable: true),
                    Source = table.Column<string>(type: "text", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeLog", x => x.Id);
                    table.CheckConstraint("CK_ChangeLog_Source", "\"Source\" IN ('Manual', 'Rule', 'Sync') OR \"Source\" LIKE 'Import:%'");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeLog_EntityType_EntityId",
                table: "ChangeLog",
                columns: new[] { "EntityType", "EntityId" });

            // Append-only: the database itself refuses edits and deletes
            migrationBuilder.Sql("""
                CREATE FUNCTION change_log_append_only() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'ChangeLog is append-only';
                END $$;

                CREATE TRIGGER "TR_ChangeLog_AppendOnly"
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON "ChangeLog"
                    FOR EACH STATEMENT EXECUTE FUNCTION change_log_append_only();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_ChangeLog_AppendOnly" ON "ChangeLog";
                DROP FUNCTION change_log_append_only();
                """);
            migrationBuilder.DropTable(
                name: "ChangeLog");
        }
    }
}
