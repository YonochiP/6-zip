using SixZip.Core.Archives;

namespace SixZip.Core.Tests;

public sealed class ArchiveFormatsTests
{
    [Theory]
    [InlineData(@"C:\downloads\photos.zip", "photos")]
    [InlineData(@"C:\downloads\photos.tar.gz", "photos")]
    [InlineData(@"C:\downloads\photos.tgz", "photos")]
    [InlineData(@"C:\downloads\photos.tbz2", "photos")]
    [InlineData(@"C:\downloads\docs.part1.rar", "docs")]
    [InlineData(@"C:\downloads\docs.part02.rar", "docs")]
    [InlineData(@"C:\downloads\docs.zip.001", "docs")]
    [InlineData(@"C:\downloads\notes.txt.gz", "notes.txt")]
    [InlineData(@"C:\downloads\archive.7z", "archive")]
    [InlineData(@"C:\downloads\archive", "archive")]
    [InlineData(@"C:\downloads\.zip", ".zip")]
    public void Base_name_is_derived_without_archive_extensions(string archive, string expected)
    {
        Assert.Equal(expected, ArchiveFormats.GetBaseName(archive));
    }

    [Theory]
    [InlineData("a.tgz", true)]
    [InlineData("a.tar.gz", true)]
    [InlineData("a.tbz2", true)]
    [InlineData("a.tar.xz", true)]
    [InlineData("a.tar.lz", true)]
    [InlineData("a.txt.gz", false)]
    [InlineData("a.zip", false)]
    public void Recognizes_tar_compressed_names(string name, bool expected)
    {
        Assert.Equal(expected, ArchiveFormats.IsTarCompressedExtension(name));
    }

    [Fact]
    public void Format_labels_cover_common_types()
    {
        Assert.Equal("ZIP", ArchiveFormats.GetFormatLabel("a.zip"));
        Assert.Equal("7Z", ArchiveFormats.GetFormatLabel("a.7z"));
        Assert.Equal("TAR.GZ", ArchiveFormats.GetFormatLabel("a.tar.gz"));
        Assert.Equal("RAR", ArchiveFormats.GetFormatLabel("a.part1.rar"));
        Assert.Equal("LZIP", ArchiveFormats.GetFormatLabel("a.lz"));
    }
}
