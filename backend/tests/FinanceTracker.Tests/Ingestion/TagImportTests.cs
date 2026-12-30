using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ingestion;

public class TagImportTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R64_An_import_confirmed_gets_its_rules_tags_and_undoing_drops_them()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        // The API shows no waiting import by itself
        async Task<Guid[]> TagsOfAsync(Guid id)
        {
            using var scope = app.Services.CreateScope();
            return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<TransactionLine>().SingleAsync(l => l.TransactionId == id)).TagIds;
        }
        var account = (await api.CreateAccountAsync()).Id;
        // Letters only, since a bank name leaves out words holding digits
        var word = string.Concat(Guid.NewGuid().ToString("N").Take(8).Select(c => (char)('A' + Convert.ToInt32(c.ToString(), 16))));
        var tag = await api.CreateTagAsync();
        var shop = await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees", new CreatePayeeRequest(Guid.NewGuid(), $"Old {word}", null));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -1m, date: new DateOnly(2054, 1, 1)) with { PayeeId = shop.Id });
        await api.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules",
            new CreateRuleRequest(Guid.NewGuid(), new(word, null, null, null, null, null, IgnoredFrom.None, TagIds: [tag.Id])));
        var header = ImportApi.Header(Guid.NewGuid().ToString("N")[..8]);
        await api.ImportAsync([("bank.csv", ImportApi.File(header, $"1/5/2054,{word} KIOSK,-5.00,a"))], [ImportApi.Choose("bank.csv", account)]);
        var inbox = (await api.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        var item = inbox.NeedsYou.Concat(inbox.LooksRight).Single(i => i.AccountId == account);
        // A waiting import takes no tags by hand
        Assert.Empty((await api.AddTagsAsync([item.TransactionId], tag.Id)).Added.Single().LineIds);
        var waiting = await TagsOfAsync(item.TransactionId);

        var category = (await api.CategoryAsync("Misc")).Id;
        var receipt = await api.SendOkAsync<ConfirmResponse>(HttpMethod.Post, "/api/inbox/confirm",
            new ConfirmRequest([new(item.TransactionId, item.PayeeName, category)]));
        var filed = await api.GetTransactionAsync(item.TransactionId);
        await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo",
            new UndoConfirmRequest(receipt.TransactionIds, receipt.CreatedPayeeIds, receipt.UsualChanges, receipt.BankNameChanges, receipt.Transfers));

        Assert.Empty(waiting);
        Assert.Equal([tag.Id], filed.Lines.Single().TagIds);
        Assert.Empty(await TagsOfAsync(item.TransactionId));
    }
}
