using SixZip.Core.SevenZip;

namespace SixZip.Core.Tests;

public sealed class SevenZipOutputParserTests
{
    [Fact]
    public void Parses_zip_listing_with_unicode_and_directories()
    {
        const string output = """
            Path = hello.txt
            Folder = -
            Size = 11
            Packed Size = 11
            Modified = 2026-12-16 21:19:08.3340554
            Attributes = A
            Encrypted = -
            CRC = 0D4A1185
            Method = Store

            Path = sub
            Folder = +
            Size = 0
            Packed Size = 0
            Modified = 2026-12-16 21:19:08.2691351
            Attributes = D
            Encrypted = -

            Path = sub\数据.txt
            Folder = -
            Size = 15
            Packed Size = 15
            Modified = 2026-12-16 21:19:08.3412824
            Attributes = A
            Encrypted = -
            CRC = E4EF5CB9
            Method = Store
            """;

        var entries = SevenZipOutputParser.ParseListing(output);

        Assert.Equal(3, entries.Count);
        Assert.Equal("hello.txt", entries[0].Path);
        Assert.False(entries[0].IsDirectory);
        Assert.Equal(11, entries[0].Size);
        Assert.Equal("0D4A1185", entries[0].Crc);

        Assert.Equal("sub", entries[1].Path);
        Assert.True(entries[1].IsDirectory);

        Assert.Equal("sub/数据.txt", entries[2].Path);
        Assert.False(entries[2].IsDirectory);
        Assert.NotNull(entries[2].Modified);
        Assert.Equal(2026, entries[2].Modified!.Value.Year);
    }

    [Fact]
    public void Parses_7z_listing_where_directories_are_marked_by_attributes()
    {
        const string output = """
            Path = sub
            Size = 0
            Packed Size = 0
            Modified = 2026-12-16 21:19:08.3407477
            Attributes = D
            CRC = 
            Encrypted = -
            Method = 

            Path = hello.txt
            Size = 11
            Packed Size = 32
            Modified = 2026-12-16 21:19:08.3340554
            Attributes = A
            CRC = 0D4A1185
            Encrypted = +
            Method = LZMA2:12 7zAES:19
            """;

        var entries = SevenZipOutputParser.ParseListing(output);

        Assert.True(entries[0].IsDirectory);
        Assert.True(entries[1].IsEncrypted);
        Assert.Null(entries[0].Crc);
        Assert.Equal("LZMA2:12 7zAES:19", entries[1].Method);
    }

    [Fact]
    public void Treats_real_7z_attribute_flags_as_directories()
    {
        // Actual `7z l -slt` output for a 7z archive: directories carry "Folder = +" only in
        // some formats; 7z format omits Folder and prints compact attributes like "DC".
        const string output = """
            Path = 子目录
            Size = 0
            Packed Size = 0
            Modified = 2026-12-28 20:43:06.6538456
            Attributes = DC
            CRC = 
            Encrypted = -
            Method = 

            Path = 子目录\配置.json
            Size = 47
            Packed Size = 128
            Modified = 2026-12-28 20:43:06.6538456
            Attributes = AC
            CRC = 6CB8222E
            Encrypted = +
            Method = LZMA2:12 7zAES:19
            Block = 0
            """;

        var entries = SevenZipOutputParser.ParseListing(output);

        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].IsDirectory);
        Assert.Equal("子目录", entries[0].Path);
        Assert.False(entries[1].IsDirectory);
        Assert.Equal("子目录/配置.json", entries[1].Path);
        Assert.True(entries[1].IsEncrypted);
    }

    [Fact]
    public void Parses_single_stream_entry_without_attributes()
    {
        const string output = "Path = sample.tar\nSize = 3584\nPacked Size = 182\nModified = 2026-12-16 21:19:09\nHost OS = FAT\nCRC = 6B4ABBD2\n";

        var entries = SevenZipOutputParser.ParseListing(output);

        var entry = Assert.Single(entries);
        Assert.Equal("sample.tar", entry.Path);
        Assert.False(entry.IsDirectory);
        Assert.Equal(3584, entry.Size);
        Assert.Equal("6B4ABBD2", entry.Crc);
    }

    [Fact]
    public void Ignores_archive_metadata_blocks_without_path()
    {
        const string output = "Type = 7z\nPhysical Size = 100\nHeaders Size = 50\n\nPath = a.txt\nSize = 3\n";

        var entries = SevenZipOutputParser.ParseListing(output);

        var entry = Assert.Single(entries);
        Assert.Equal("a.txt", entry.Path);
        Assert.Equal(3, entry.Size);
    }
}
