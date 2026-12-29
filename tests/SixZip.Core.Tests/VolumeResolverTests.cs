using SixZip.Core.Archives;

namespace SixZip.Core.Tests;

public sealed class VolumeResolverTests : IDisposable
{
    private readonly string _directory;

    public VolumeResolverTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "6ZipTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch
        {
        }
    }

    private string Touch(string name)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void Part_rar_resolves_to_lowest_volume()
    {
        var part1 = Touch("archive.part01.rar");
        Touch("archive.part02.rar");
        Touch("archive.part10.rar");
        var part2 = Path.Combine(_directory, "archive.part02.rar");

        Assert.Equal(part1, VolumeResolver.ResolveFirstVolume(part2));
    }

    [Fact]
    public void Unpadded_part_rar_resolves_to_part1()
    {
        Touch("movie.part2.rar");
        var part1 = Touch("movie.part1.rar");

        Assert.Equal(part1, VolumeResolver.ResolveFirstVolume(Path.Combine(_directory, "movie.part2.rar")));
    }

    [Fact]
    public void R00_resolves_to_rar()
    {
        var rar = Touch("old.rar");
        var r00 = Touch("old.r00");

        Assert.Equal(rar, VolumeResolver.ResolveFirstVolume(r00));
    }

    [Fact]
    public void Split_zip_002_resolves_to_001()
    {
        var first = Touch("disk.zip.001");
        Touch("disk.zip.002");

        Assert.Equal(first, VolumeResolver.ResolveFirstVolume(Path.Combine(_directory, "disk.zip.002")));
    }
}
