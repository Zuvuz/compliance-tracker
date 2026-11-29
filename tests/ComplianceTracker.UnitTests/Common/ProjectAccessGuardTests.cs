using System.Text.RegularExpressions;

namespace ComplianceTracker.UnitTests.Common;

// US-236 R1, R4: the rule for changing a project has one home. These tests read the source, so a new copy of the rule
// in a use case or a page fails here instead of drifting apart. Arrange / Act / Assert.
public class ProjectAccessGuardTests
{
    private static readonly string Src = FindSrc();

    private static string FindSrc()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ComplianceTracker.Application")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("The repository's src folder was not found"), "src");
    }

    private static IEnumerable<(string File, string Text)> Sources(string project, string pattern)
        => Directory.EnumerateFiles(Path.Combine(Src, project), pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}"))
            .Select(f => (Path.GetRelativePath(Src, f), File.ReadAllText(f)));

    // R4: the texts of a closed project are the domain's (Project.WhyItCannotBeChanged)
    [Theory]
    [InlineData("An archived project cannot be changed")]
    [InlineData("A project at end of support cannot be changed")]
    public void The_texts_of_a_closed_project_are_written_only_in_the_domain(string text)
    {
        var copies = Sources("ComplianceTracker.Application", "*.cs")
            .Concat(Sources("ComplianceTracker.Web", "*.cs"))
            .Concat(Sources("ComplianceTracker.Web", "*.cshtml"))
            .Where(s => s.Text.Contains(text, StringComparison.Ordinal))
            .Select(s => s.File)
            .ToList();

        Assert.Empty(copies);
    }

    // R1: a use case asks ProjectAccess; it does not look up the member's project itself after checking a permission
    [Fact]
    public void No_use_case_opens_the_members_project_itself()
    {
        var ownCopy = new Regex(@"_member\.RequireAsync\(\s*(Permission\.\w+|permission)[^;]*;\s*var \w+ = await _projects\.GetAsync\(organization\.Id", RegexOptions.Singleline);

        var copies = Sources("ComplianceTracker.Application", "*.cs")
            .Where(s => !s.File.EndsWith("ProjectAccess.cs", StringComparison.Ordinal) && ownCopy.IsMatch(s.Text))
            .Select(s => s.File)
            .ToList();

        Assert.Empty(copies);
    }

    // R6: a page asks Permissions.CanChangeAsync; it does not combine "not closed" and a permission itself
    [Fact]
    public void No_page_combines_not_closed_with_a_permission_itself()
    {
        var ownCopy = new Regex(@"!\s*[\w.]+\.IsClosed\s*&&[^;\n]*Permissions\.CanAsync|Permissions\.CanAsync\([^)]*\)\s*&&\s*!\s*[\w.]+\.IsClosed");

        var copies = Sources("ComplianceTracker.Web", "*.cshtml")
            .Where(s => ownCopy.IsMatch(s.Text))
            .Select(s => s.File)
            .ToList();

        Assert.Empty(copies);
    }
}
