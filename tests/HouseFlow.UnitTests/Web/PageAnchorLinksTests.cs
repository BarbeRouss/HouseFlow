using System.Text.RegularExpressions;
using FluentAssertions;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #556: index.html declares <c>&lt;base href="/"&gt;</c>, so a link written <c>href="#limits"</c> resolves to
/// <c>/#limits</c> (the site root) and the router leaves the page. An in-page link carries the path of its page.
/// </summary>
public class PageAnchorLinksTests
{
    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HouseFlow.sln")))
        {
            dir = dir.Parent;
        }

        dir.Should().NotBeNull("les tests doivent tourner depuis un checkout du dépôt");
        return Path.Combine(dir!.FullName, "src", "HouseFlow.Web");
    }

    [Fact]
    public void No_razor_file_writes_a_bare_fragment_link()
    {
        var offenders = Directory.EnumerateFiles(WebRoot(), "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(f => File.ReadAllLines(f)
                .Select((line, i) => (f, line, n: i + 1))
                .Where(x => Regex.IsMatch(x.line, @"href\s*=\s*""#")))
            .Select(x => $"{Path.GetRelativePath(WebRoot(), x.f)}:{x.n}")
            .ToList();

        offenders.Should().BeEmpty(
            "avec <base href=\"/\">, href=\"#x\" mène à /#x et quitte la page : écrire le chemin de la page (ex. ApiDocsPage.PathFor)");
    }
}
