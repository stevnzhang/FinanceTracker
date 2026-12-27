using System.IO.Compression;
using System.Text;
using FinanceTracker.Api.Platform.Auth;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Platform.Export;

/// <summary>Everything in the database as files you can keep: every row of every table, deleted ones included</summary>
public static class ExportEndpoints
{
    public static void MapExportEndpoints(this IEndpointRouteBuilder app)
    {
        var export = app.MapGroup("/api/export").WithTags("Export");
        export.MapGet("/csv", Csv).WithName("ExportCsv");
        export.MapGet("/json", Json).WithName("ExportJson");
    }

    /// <summary>A zip with one CSV per table, each with a header row</summary>
    private static async Task<FileContentHttpResult> Csv(AppDbContext db, TimeProvider clock, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        var tables = Tables(db);
        await db.Database.OpenConnectionAsync(cancellationToken);
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var table in tables)
            {
                using var rows = await connection.BeginTextExportAsync($"COPY {Quote(table)} TO STDOUT (FORMAT CSV, HEADER)", cancellationToken);
                var text = await rows.ReadToEndAsync(cancellationToken);
                await using var file = new StreamWriter(archive.CreateEntry(table + ".csv").Open(), new UTF8Encoding(false));
                await file.WriteAsync(text);
            }
        }
        Logged(logs, tables.Count);
        return TypedResults.File(zip.ToArray(), "application/zip", FileName(clock, "csv.zip"));
    }

    /// <summary>One JSON object with each table's rows under its name</summary>
    private static async Task<FileContentHttpResult> Json(AppDbContext db, TimeProvider clock, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        var tables = Tables(db);
        var json = new StringBuilder("{");
        foreach (var table in tables)
        {
            var rows = await db.Database
                .SqlQueryRaw<string>("SELECT coalesce(json_agg(t), '[]'::json)::text AS \"Value\" FROM " + Quote(table) + " t")
                .SingleAsync(cancellationToken);
            json.Append(json.Length > 1 ? "," : "").Append('"').Append(table).Append("\":").Append(rows);
        }
        json.Append('}');
        Logged(logs, tables.Count);
        return TypedResults.File(Encoding.UTF8.GetBytes(json.ToString()), "application/json", FileName(clock, "json"));
    }

    /// <summary>Every table except the ones holding the password hash and the bank access tokens</summary>
    private static List<string> Tables(AppDbContext db) =>
        db.Model.GetEntityTypes()
            .Where(e => e.ClrType != typeof(Owner) && e.GetTableName() != "BankConnections")
            .Select(e => e.GetTableName())
            .OfType<string>()
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

    private static string FileName(TimeProvider clock, string extension) =>
        $"financetracker-{clock.GetLocalNow():yyyy-MM-dd}.{extension}";

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static void Logged(ILoggerFactory logs, int tables) =>
        logs.CreateLogger(typeof(ExportEndpoints)).LogInformation("Exported {Tables} tables", tables);
}
