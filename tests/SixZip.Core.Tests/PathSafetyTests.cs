using SixZip.Core.Archives;

namespace SixZip.Core.Tests;

public sealed class PathSafetyTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "6ZipTests", "root");

    [Theory]
    [InlineData("hello.txt")]
    [InlineData("sub/数据.txt")]
    [InlineData("a/b/c.bin")]
    [InlineData("./hello.txt")]
    [InlineData("a..b/file.txt")]
    public void Safe_paths_are_allowed(string entry)
    {
        Assert.Null(PathSafety.GetUnsafeReason(entry, Root));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("a/../../evil.txt")]
    [InlineData("..\\evil.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("\\windows\\system32\\evil.dll")]
    [InlineData("C:\\evil.txt")]
    [InlineData("c:/evil.txt")]
    [InlineData("sub/file.txt:stream")]
    public void Unsafe_paths_are_rejected(string entry)
    {
        Assert.NotNull(PathSafety.GetUnsafeReason(entry, Root));
    }

    [Fact]
    public void FindUnsafeEntries_reports_only_bad_entries()
    {
        var entries = new[]
        {
            new ArchiveEntry { Path = "ok.txt" },
            new ArchiveEntry { Path = "../evil.txt" },
            new ArchiveEntry { Path = "dir/ok2.txt" },
        };

        var issues = PathSafety.FindUnsafeEntries(entries, Root);

        var issue = Assert.Single(issues);
        Assert.Equal("../evil.txt", issue.EntryPath);
        Assert.Contains("..", issue.Reason);
    }
}
