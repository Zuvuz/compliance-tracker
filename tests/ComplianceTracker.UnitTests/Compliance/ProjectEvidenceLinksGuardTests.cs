namespace ComplianceTracker.UnitTests.Compliance;

// US-240 R1–R4: linking evidence to a requirement has one home (ProjectEvidenceLinks). These tests read the source, so a
// new copy of the link with its own rules fails here instead of drifting apart. Arrange / Act / Assert.
public class ProjectEvidenceLinksGuardTests
{
    private static readonly string Application = FindApplication();

    private static string FindApplication()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ComplianceTracker.Application")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("The repository's src folder was not found"), "src", "ComplianceTracker.Application");
    }

    private static List<string> FilesContaining(string text)
        => Directory.EnumerateFiles(Application, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains(text, StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(Application, f).Replace(Path.DirectorySeparatorChar, '/'))
            .ToList();

    // The organisation's documents (US-136) make their links through ProjectEvidenceLinks.OrganisationLink, so no
    // other file is allowed
    [Fact]
    public void Only_ProjectEvidenceLinks_creates_an_evidence_link()
        => Assert.Equal(["Compliance/ProjectEvidenceLinks.cs"], FilesContaining("EvidenceLink.Create("));

    // R1: the duplicate text is written once
    [Fact]
    public void Only_ProjectEvidenceLinks_says_evidence_is_already_linked()
        => Assert.Equal(["Compliance/ProjectEvidenceLinks.cs"], FilesContaining("{evidence.Title} is already linked to"));

    // R3: the text for a requirement that does not apply is written once
    [Fact]
    public void Only_ProjectEvidenceLinks_says_a_requirement_does_not_apply_to_the_project()
        => Assert.Equal(["Compliance/ProjectEvidenceLinks.cs"], FilesContaining("does not apply to the project\""));
}
