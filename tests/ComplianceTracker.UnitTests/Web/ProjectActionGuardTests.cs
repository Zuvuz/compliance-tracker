using System.Text.RegularExpressions;

namespace ComplianceTracker.UnitTests.Web;

// US-237 Q10: where a project action ends is decided in one place (ProjectActionFilter). These tests read the source, so
// an action that names its page a second time, or a filter that learns a controller's name, fails here. Arrange / Act / Assert.
public class ProjectActionGuardTests
{
    private static readonly string Web = FindWeb();

    private static string FindWeb()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ComplianceTracker.Web")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("The repository's src folder was not found"), "src", "ComplianceTracker.Web");
    }

    // One action: from its [ProjectAction(ProjectTabs.X …)] to the next action's [Http…]
    private static readonly Regex ProjectActionBlock = new(
        @"\[ProjectAction\(ProjectTabs\.(?<tab>\w+)[^\]]*\](?<body>.*?)(?=\[Http(Get|Post)|\z)", RegexOptions.Singleline);

    [Fact]
    public void A_project_action_does_not_name_its_own_tab_again()
    {
        var copies = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Web, "Controllers"), "*.cs"))
        {
            foreach (Match action in ProjectActionBlock.Matches(File.ReadAllText(file)))
            {
                var again = new Regex($@"RedirectToAction\(\s*(nameof\(Details\)|""Details"")\s*,\s*(""Projects""\s*,\s*)?new\s*\{{\s*id\s*=\s*\w+\s*,\s*tab\s*=\s*ProjectTabs\.{action.Groups["tab"].Value}\s*\}}\s*\)");
                if (again.IsMatch(action.Groups["body"].Value))
                {
                    copies.Add($"{Path.GetFileName(file)}: {action.Value.Split('\n')[0].Trim()}");
                }
            }
        }

        Assert.Empty(copies);
    }

    [Fact]
    public void The_error_filter_knows_no_controller_by_name()
    {
        var filter = File.ReadAllText(Path.Combine(Web, "Filters", "DomainExceptionFilter.cs"));

        Assert.DoesNotMatch(new Regex(@"is\s+Controllers\.\w+Controller"), filter);
    }
}
