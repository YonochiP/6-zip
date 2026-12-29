using SixZip.Core.Archives;

namespace SixZip.Core.Tests;

public sealed class ExtractPlannerTests
{
    private static ArchiveEntry File(string path, long size = 1) => new() { Path = path, Size = size };
    private static ArchiveEntry Dir(string path) => new() { Path = path, IsDirectory = true };

    [Fact]
    public void Default_destination_is_a_same_name_folder_next_to_the_archive()
    {
        var archive = Path.Combine(Path.GetTempPath(), "downloads", "photos.tar.gz");
        Assert.Equal(Path.Combine(Path.GetTempPath(), "downloads", "photos"), ExtractPlanner.GetDefaultDestination(archive));
    }

    [Fact]
    public void Single_top_level_folder_extracts_directly()
    {
        var entries = new[] { Dir("project"), File("project/readme.txt"), File("project/src/main.cs") };
        Assert.True(ExtractPlanner.ShouldExtractDirect(entries));
        var archive = Path.Combine(Path.GetTempPath(), "downloads", "project.zip");
        Assert.Equal(Path.Combine(Path.GetTempPath(), "downloads"), ExtractPlanner.GetSmartDestination(archive, entries));
    }

    [Fact]
    public void Single_top_level_file_extracts_directly()
    {
        var entries = new[] { File("readme.txt") };
        Assert.True(ExtractPlanner.ShouldExtractDirect(entries));
    }

    [Fact]
    public void Multiple_top_level_items_use_same_name_folder()
    {
        var entries = new[] { Dir("src"), File("src/a.cs"), File("readme.txt") };
        Assert.False(ExtractPlanner.ShouldExtractDirect(entries));
        var archive = Path.Combine(Path.GetTempPath(), "downloads", "project.zip");
        Assert.Equal(Path.Combine(Path.GetTempPath(), "downloads", "project"), ExtractPlanner.GetSmartDestination(archive, entries));
    }

    [Fact]
    public void Empty_archive_is_not_direct()
    {
        Assert.False(ExtractPlanner.ShouldExtractDirect(Array.Empty<ArchiveEntry>()));
    }
}
