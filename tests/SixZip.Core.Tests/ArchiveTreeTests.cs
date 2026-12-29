using SixZip.Core.Archives;

namespace SixZip.Core.Tests;

public sealed class ArchiveTreeTests
{
    private static ArchiveEntry File(string path, long size = 0) => new() { Path = path, Size = size };
    private static ArchiveEntry Dir(string path) => new() { Path = path, IsDirectory = true };

    [Fact]
    public void Builds_implicit_directories_and_sorts_folders_first()
    {
        var tree = new ArchiveTree(new[]
        {
            File("dir/file1.txt", 100),
            File("dir/sub/file2.txt", 50),
            File("root.txt", 10),
        });

        var rootChildren = tree.GetChildren("");
        Assert.Equal(2, rootChildren.Count);
        Assert.Equal("dir", rootChildren[0].Name);
        Assert.True(rootChildren[0].IsDirectory);
        Assert.True(rootChildren[0].IsImplicit);
        Assert.Equal("root.txt", rootChildren[1].Name);

        var dirChildren = tree.GetChildren("dir");
        Assert.Equal(2, dirChildren.Count);
        Assert.Equal("sub", dirChildren[0].Name);
        Assert.Equal("file1.txt", dirChildren[1].Name);
    }

    [Fact]
    public void Computes_aggregate_sizes_and_counts()
    {
        var tree = new ArchiveTree(new[]
        {
            File("dir/file1.txt", 100),
            File("dir/sub/file2.txt", 50),
            File("root.txt", 10),
        });

        Assert.True(tree.TryGetNode("dir", out var dir));
        Assert.Equal(150, dir.TotalSize);
        Assert.Equal(2, dir.TotalFiles);
        Assert.Equal(1, dir.TotalFolders);

        Assert.Equal(160, tree.Root.TotalSize);
        Assert.Equal(3, tree.Root.TotalFiles);
        Assert.Equal(2, tree.Root.TotalFolders);
    }

    [Fact]
    public void Explicit_directory_entry_updates_metadata()
    {
        var modified = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
        var tree = new ArchiveTree(new[]
        {
            Dir("photos"),
            new ArchiveEntry { Path = "photos/a.jpg", Size = 5, Modified = modified, Crc = "ABCDEF01" },
        });

        Assert.True(tree.TryGetNode("photos", out var photos));
        Assert.False(photos.IsImplicit);

        Assert.True(tree.TryGetNode("photos/a.jpg", out var file));
        Assert.Equal(modified, file.Modified);
        Assert.Equal("ABCDEF01", file.Crc);
    }

    [Fact]
    public void Search_is_case_insensitive_and_matches_unicode()
    {
        var tree = new ArchiveTree(new[]
        {
            File("docs/Readme.md", 1),
            File("数据/报告.txt", 2),
            File("other/file.txt", 3),
        });

        var readme = tree.Search("read");
        var readmeNode = Assert.Single(readme);
        Assert.Equal("docs/Readme.md", readmeNode.Path);

        var unicode = tree.Search("数据");
        Assert.Contains(unicode, node => node.Path == "数据" && node.IsDirectory);
        Assert.Contains(unicode, node => node.Path == "数据/报告.txt" && !node.IsDirectory);
    }

    [Fact]
    public void Backslash_paths_are_normalized()
    {
        var tree = new ArchiveTree(new[] { File(@"sub\数据.txt", 15) });
        var children = tree.GetChildren("sub");
        var node = Assert.Single(children);
        Assert.Equal("sub/数据.txt", node.Path);
        Assert.Equal("数据.txt", node.Name);
    }
}
