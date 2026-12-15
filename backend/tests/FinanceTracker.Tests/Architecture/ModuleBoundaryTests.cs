using System.Text.RegularExpressions;

namespace FinanceTracker.Tests.Architecture;

/// <summary>Modules depend on Ledger, never the reverse, and use other modules only through Public</summary>
public class ModuleBoundaryTests
{
    [Fact]
    public void Modules_only_use_other_modules_through_Public()
    {
        var modulesDir = Path.Combine(RepoPaths.ApiProject, "Modules");
        var violations = new List<string>();

        if (Directory.Exists(modulesDir))
        {
            foreach (var file in Directory.EnumerateFiles(modulesDir, "*.cs", SearchOption.AllDirectories))
            {
                var module = Path.GetRelativePath(modulesDir, file).Split(Path.DirectorySeparatorChar)[0];
                violations.AddRange(ModuleBoundaryRule.Violations(module, File.ReadAllText(file))
                    .Select(v => $"{Path.GetRelativePath(RepoPaths.ApiProject, file)}: {v}"));
            }
        }

        Assert.Empty(violations);
    }

    [Theory]
    [InlineData("Ingestion", "using FinanceTracker.Api.Modules.Ledger.Public;", true)]
    [InlineData("Ingestion", "using FinanceTracker.Api.Modules.Ingestion.Domain;", true)]
    [InlineData("Ingestion", "using FinanceTracker.Api.Modules.Ledger.Domain;", false)]
    [InlineData("Reporting", "var x = new FinanceTracker.Api.Modules.Ingestion.Features.Foo();", false)]
    [InlineData("Ledger", "using FinanceTracker.Api.Modules.Reporting.Public;", false)]
    public void Rule_allows_Public_and_own_module_only(string module, string source, bool allowed) =>
        Assert.Equal(allowed, !ModuleBoundaryRule.Violations(module, source).Any());
}

internal static class ModuleBoundaryRule
{
    private static readonly Regex ModuleReference =
        new(@"FinanceTracker\.Api\.Modules\.(\w+)(?:\.(\w+))?", RegexOptions.Compiled);

    public static IEnumerable<string> Violations(string module, string source)
    {
        foreach (Match match in ModuleReference.Matches(source))
        {
            var target = match.Groups[1].Value;
            var area = match.Groups[2].Value;
            if (target == module) continue;

            if (module == "Ledger")
                yield return $"Ledger must not depend on {target}";
            else if (area != "Public")
                yield return $"{module} uses {target}.{area}; only {target}.Public is allowed";
        }
    }
}

internal static class RepoPaths
{
    public static string Backend { get; } = FindBackend();
    public static string ApiProject => Path.Combine(Backend, "src", "FinanceTracker.Api");

    private static string FindBackend()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FinanceTracker.slnx")))
                return dir.FullName;
        throw new InvalidOperationException("FinanceTracker.slnx not found above " + AppContext.BaseDirectory);
    }
}
