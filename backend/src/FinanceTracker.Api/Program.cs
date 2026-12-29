using FinanceTracker.Api.Modules.Budgets;
using FinanceTracker.Api.Modules.Ingestion;
using FinanceTracker.Api.Modules.Ledger;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Recurring;
using FinanceTracker.Api.Modules.Reporting;
using FinanceTracker.Api.Platform.Auth;
using FinanceTracker.Api.Platform.Backups;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Api.Platform.Export;
using FinanceTracker.Api.Platform.Frontend;
using FinanceTracker.Api.Platform.Health;
using FinanceTracker.Api.Platform.Live;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LiveUpdates>();
builder.Services.AddScoped<LedgerImports>();
builder.Services.AddScoped<LedgerInbox>();
builder.Services.AddScoped<LedgerMerges>();
builder.Services.AddScoped<LedgerRules>();
builder.Services.AddScoped<LedgerBankAccounts>();
builder.Services.AddIngestion();
// Numbers only as JSON numbers so the API types are exact; enums as their names
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict;
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.AddOpenApi();
builder.AddOwnerSignIn();
builder.AddBackups();

var app = builder.Build();

// Terminal commands run and exit; restoring comes before migrating so it still works when a migration fails
if (args is [RestoreCommand.CommandName, .. var restoreArguments])
{
    return await RestoreCommand.RunAsync(app.Services, restoreArguments);
}

// The build-time OpenAPI generator runs this file without a database
var generatingOpenApiDocument = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
if (!generatingOpenApiDocument)
{
    await app.MigrateDatabaseAsync();
}

if (args is [PasswordReset.CommandName, ..])
{
    return await PasswordReset.RunCommandAsync(app.Services);
}

app.UseFrontendFiles();
app.UseAuthentication();
app.UseSkippedPassword();
app.UseAuthorization();
app.UseLiveUpdates();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.MapHealthEndpoint();
app.MapAuthEndpoints();
app.MapBackupEndpoints();
app.MapExportEndpoints();
app.MapLiveUpdates();
app.MapLedgerEndpoints();
app.MapIngestionEndpoints();
app.MapReportingEndpoints();
app.MapBudgetsEndpoints();
app.MapRecurringEndpoints();
app.MapFrontend();

app.Run();
return 0;

// Lets the integration tests start the app
public partial class Program;
