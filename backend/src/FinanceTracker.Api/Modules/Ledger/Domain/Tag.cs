using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>A label you put on parts of transactions, across categories</summary>
public sealed class Tag : Record
{
    public const int MaxNameLength = 20;
    public const int Colors = 16;

    public string Name { get; private set; } = "";
    public int Color { get; private set; }

    private Tag() { }

    public static Tag Create(Guid id, string name, int color)
    {
        var tag = new Tag { Id = id };
        tag.Update(name, color);
        return tag;
    }

    public void Update(string name, int color)
    {
        var cleaned = Names.Clean(name);
        if (cleaned.Length > MaxNameLength)
            throw new LedgerRuleException("name", $"Use at most {MaxNameLength} characters");
        if (color is < 1 or > Colors)
            throw new LedgerRuleException("color", "Pick a color");

        Name = cleaned;
        Color = color;
    }

    /// <summary>The tags wanted, each once, or the array already there when the set is the same, so a record only changes when its tags do</summary>
    public static Guid[] Replaced(Guid[] current, IEnumerable<Guid> wanted)
    {
        var next = wanted.Distinct().ToArray();
        return current.ToHashSet().SetEquals(next) ? current : next;
    }
}
