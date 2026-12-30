using System.Globalization;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.ChangeLog;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory;

public enum HistoryChangeKind { Added, Deleted, Restored, Date, Amount, Payee, Category, Account, From, To, Notes, Split, Ignored, Tags }

/// <summary>One part of a split, by category name</summary>
public sealed record HistoryLine(string? Category, decimal Amount, List<string>? Tags = null);

/// <summary>One thing a save changed; From and To hold names, dates as yyyy-MM-dd or notes, amounts go in the amount fields and a split's parts in Lines</summary>
public sealed record HistoryChange(
    HistoryChangeKind Kind, string? From = null, string? To = null, decimal? FromAmount = null, decimal? ToAmount = null,
    List<HistoryLine>? Lines = null);

/// <summary>One save, with everything it changed that you can see</summary>
public sealed record HistoryEntry(DateTimeOffset ChangedAt, string Source, List<HistoryChange> Changes);

public static class TransactionHistoryEndpoints
{
    public static void MapTransactionHistoryEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/transactions/{id:guid}/history", GetHistory).WithTags("Transactions").WithName("GetTransactionHistory");
    }

    /// <summary>Newest first; a transfer's history covers both of its sides, and changes to the order within a day are left out</summary>
    private static async Task<Results<Ok<List<HistoryEntry>>, NotFound>> GetHistory(Guid id, AppDbContext db)
    {
        if (await LedgerQueries.WithDeletedAsync(db, t => t.Id == id) is not [var transaction])
            return TypedResults.NotFound();

        var records = transaction.TransferGroupId is { } group
            ? await LedgerQueries.WithDeletedAsync(db, t => t.TransferGroupId == group)
            : [transaction];
        var recordIds = records.Select(t => t.Id).Concat(records.SelectMany(t => t.AllLines).Select(l => l.Id)).ToList();
        var log = await db.ChangeLog
            .Where(e => recordIds.Contains(e.EntityId))
            .OrderBy(e => e.ChangedAt)
            .ToListAsync();

        var replay = new Replay(records.Select(t => t.Id).ToHashSet(), transaction.IsTransfer);
        var entries = new List<(DateTimeOffset At, string Source, View Before, View After)>();
        foreach (var save in log.GroupBy(e => (e.ChangedAt, e.Source)))
        {
            var before = replay.Current();
            replay.Apply(save);
            entries.Add((save.Key.ChangedAt, save.Key.Source, before, replay.Current()));
        }

        var names = await NamesAsync(db, entries.SelectMany(e => e.After.Ids().Concat(e.Before.Ids())).ToHashSet());
        var history = entries
            .Select(e => new HistoryEntry(e.At, e.Source, Changes(e.Before, e.After, names)))
            .Where(e => e.Changes.Count > 0)
            .Reverse()
            .ToList();
        return TypedResults.Ok(history);
    }

    private static List<HistoryChange> Changes(View before, View after, IReadOnlyDictionary<Guid, string> names)
    {
        if (!after.Exists)
            return [];
        if (!before.Exists)
            return [new(HistoryChangeKind.Added)];
        if (before.Deleted != after.Deleted)
            return [new(after.Deleted ? HistoryChangeKind.Deleted : HistoryChangeKind.Restored)];

        string? Name(Guid? id) => id is { } known ? names.GetValueOrDefault(known) : null;
        string? Day(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var changes = new List<HistoryChange>();
        if (before.Date != after.Date)
            changes.Add(new(HistoryChangeKind.Date, Day(before.Date), Day(after.Date)));
        if (before.Amount != after.Amount)
            changes.Add(new(HistoryChangeKind.Amount, FromAmount: before.Amount, ToAmount: after.Amount));
        if (before.PayeeId != after.PayeeId)
            changes.Add(new(HistoryChangeKind.Payee, Name(before.PayeeId), Name(after.PayeeId)));
        List<string>? TagNames(string ids) => ids.Length == 0 ? null : [.. ids.Split(',').Select(id => names.GetValueOrDefault(Guid.Parse(id), ""))];
        string? Joined(string ids) => TagNames(ids) is { } tags ? string.Join(", ", tags) : null;
        if (after.Lines.Count > 1)
        {
            if (!before.Lines.SequenceEqual(after.Lines))
                changes.Add(new(HistoryChangeKind.Split, Lines: [.. after.Lines.Select(l => new HistoryLine(Name(l.CategoryId), l.Amount, TagNames(l.Tags)))]));
        }
        else if (before.Lines.Count > 1)
            changes.Add(new(HistoryChangeKind.Category, "Split", Name(after.CategoryId)));
        else if (before.CategoryId != after.CategoryId)
            changes.Add(new(HistoryChangeKind.Category, Name(before.CategoryId), Name(after.CategoryId)));
        if (after.Lines.Count <= 1 && before.Tags != after.Tags)
            changes.Add(new(HistoryChangeKind.Tags, Joined(before.Tags), Joined(after.Tags)));
        if (before.AccountId != after.AccountId)
            changes.Add(new(HistoryChangeKind.Account, Name(before.AccountId), Name(after.AccountId)));
        if (before.FromId != after.FromId)
            changes.Add(new(HistoryChangeKind.From, Name(before.FromId), Name(after.FromId)));
        if (before.ToId != after.ToId)
            changes.Add(new(HistoryChangeKind.To, Name(before.ToId), Name(after.ToId)));
        if (before.Ignored != after.Ignored)
            changes.Add(new(HistoryChangeKind.Ignored, before.Ignored.ToString(), after.Ignored.ToString()));
        if (before.Notes != after.Notes)
            changes.Add(new(HistoryChangeKind.Notes, before.Notes, after.Notes));
        return changes;
    }

    // Current names, archived or deleted ones included, so old entries still read well
    private static async Task<Dictionary<Guid, string>> NamesAsync(AppDbContext db, HashSet<Guid> ids)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, label) in await LedgerQueries.AccountLabelsAsync(db))
            names[id] = label;
        foreach (var c in await db.Set<Category>().IgnoreQueryFilters().Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.Name }).ToListAsync())
            names[c.Id] = c.Name;
        foreach (var p in await db.Set<Payee>().IgnoreQueryFilters().Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Name }).ToListAsync())
            names[p.Id] = p.Name;
        foreach (var t in await db.Set<Tag>().IgnoreQueryFilters().Where(t => ids.Contains(t.Id)).Select(t => new { t.Id, t.Name }).ToListAsync())
            names[t.Id] = t.Name;
        return names;
    }

    /// <summary>Tags as the change log holds them, ids joined by commas</summary>
    private sealed record ViewLine(Guid? CategoryId, decimal Amount, string Tags);

    /// <summary>What a transaction or transfer looked like after a save, as the screens show it</summary>
    private sealed record View(
        bool Exists, bool Deleted, DateOnly? Date, decimal? Amount, Guid? PayeeId, List<ViewLine> Lines,
        Guid? AccountId, Guid? FromId, Guid? ToId, string? Notes, IgnoredFrom Ignored = IgnoredFrom.None)
    {
        public static readonly View None = new(false, false, null, null, null, [], null, null, null, null);

        public Guid? CategoryId => Lines.Count > 0 ? Lines[0].CategoryId : null;

        public string Tags => Lines.Count > 0 ? Lines[0].Tags : "";

        public IEnumerable<Guid> Ids() =>
            Lines.Select(l => l.CategoryId).Concat([PayeeId, AccountId, FromId, ToId]).Where(id => id is not null).Select(id => id!.Value)
                .Concat(Lines.SelectMany(l => l.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries)).Select(Guid.Parse));
    }

    /// <summary>Rebuilds each record's fields from the change log, one save at a time</summary>
    private sealed class Replay(HashSet<Guid> transactionIds, bool isTransfer)
    {
        private readonly Dictionary<Guid, Dictionary<string, string?>> _fields = [];

        public void Apply(IEnumerable<ChangeLogEntry> save)
        {
            foreach (var entry in save)
            {
                if (!_fields.TryGetValue(entry.EntityId, out var fields))
                    _fields[entry.EntityId] = fields = [];
                fields[entry.Field] = entry.NewValue;
            }
        }

        public View Current()
        {
            var transactions = _fields.Where(f => transactionIds.Contains(f.Key)).Select(f => (Id: f.Key, Fields: f.Value)).ToList();
            if (transactions.Count == 0)
                return View.None;

            // The sides that are there now, or after a delete, those deleted last
            var alive = transactions.Where(t => Get(t.Fields, nameof(Record.DeletedAt)) is null).ToList();
            var deleted = alive.Count == 0;
            var lastDeleted = transactions.Max(t => Get(t.Fields, nameof(Record.DeletedAt)));
            var shown = deleted ? transactions.Where(t => Get(t.Fields, nameof(Record.DeletedAt)) == lastDeleted).ToList() : alive;

            var first = shown.OrderBy(t => Amount(t.Fields, nameof(Transaction.Amount)) ?? 0).First();
            var date = Get(first.Fields, nameof(Transaction.Date)) is { } d ? DateOnly.Parse(d, CultureInfo.InvariantCulture) : (DateOnly?)null;
            var amount = Amount(first.Fields, nameof(Transaction.Amount));
            var notes = Get(first.Fields, nameof(Transaction.Notes));
            var accountId = Id(first.Fields, nameof(Transaction.AccountId));

            if (isTransfer)
            {
                var otherId = Id(first.Fields, nameof(Transaction.TransferAccountId));
                var (from, to) = amount < 0 ? (accountId, otherId) : (otherId, accountId);
                return new(true, deleted, date, amount is { } a ? Math.Abs(a) : null, null, [], null, from, to, notes);
            }

            var deletedAt = Get(first.Fields, nameof(Record.DeletedAt));
            var lines = _fields
                .Where(f => !transactionIds.Contains(f.Key) && Id(f.Value, nameof(TransactionLine.TransactionId)) == first.Id)
                .Where(f => Get(f.Value, nameof(Record.DeletedAt)) == deletedAt)
                .OrderBy(f => int.Parse(Get(f.Value, nameof(TransactionLine.Position)) ?? "0", CultureInfo.InvariantCulture))
                .Select(f => new ViewLine(Id(f.Value, nameof(TransactionLine.CategoryId)), Amount(f.Value, nameof(TransactionLine.Amount)) ?? 0,
                    Get(f.Value, nameof(TransactionLine.TagIds)) ?? ""))
                .ToList();
            Enum.TryParse(Get(first.Fields, nameof(Transaction.Ignored)), out IgnoredFrom ignored);
            return new(true, deleted, date, amount, Id(first.Fields, nameof(Transaction.PayeeId)), lines, accountId, null, null, notes, ignored);
        }

        private static string? Get(Dictionary<string, string?> fields, string name) => fields.GetValueOrDefault(name);

        private static Guid? Id(Dictionary<string, string?> fields, string name) => Get(fields, name) is { } v ? Guid.Parse(v) : null;

        private static decimal? Amount(Dictionary<string, string?> fields, string name) =>
            Get(fields, name) is { } v ? decimal.Parse(v, CultureInfo.InvariantCulture) : null;
    }
}
