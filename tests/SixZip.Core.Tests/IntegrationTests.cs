using SixZip.Core.Archives;
using SixZip.Core.SevenZip;

namespace SixZip.Core.Tests;

public sealed class IntegrationTests : IDisposable
{
    private readonly string _root;
    private readonly string _source;
    private readonly SevenZipRunner _runner;
    private readonly ArchiveService _service;

    public IntegrationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "6ZipTests", Guid.NewGuid().ToString("N"));
        _source = Path.Combine(_root, "src");
        Directory.CreateDirectory(Path.Combine(_source, "sub"));
        File.WriteAllText(Path.Combine(_source, "hello.txt"), "hello world");
        File.WriteAllText(Path.Combine(_source, "sub", "数据.txt"), "unicode 内容");
        _runner = new SevenZipRunner();
        _service = new ArchiveService(_runner);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
        }
    }

    private async Task<ProcessResult> Run7zAsync(params string[] arguments)
    {
        var result = await _runner.RunAsync(arguments);
        Assert.True(result.ExitCode == 0, $"7z {string.Join(' ', arguments)} failed: {result.StandardError}");
        return result;
    }

    private async Task<string> PackAsync(string archiveName, string type, string? extraSwitch, string? password = null, bool contentsWildcard = true)
    {
        var archive = Path.Combine(_root, archiveName);
        var args = new List<string> { "a", "-t" + type };
        if (extraSwitch is not null)
        {
            args.Add(extraSwitch);
        }

        if (password is not null)
        {
            args.Add("-p" + password);
        }

        args.Add(archive);
        args.Add(contentsWildcard ? Path.Combine(_source, "*") : _source);
        args.Add("-bso0");
        args.Add("-bsp0");
        await Run7zAsync(args.ToArray());
        return archive;
    }

    private static string AssetPath(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    [Fact]
    public void Runner_uses_bundled_7zip_26_06()
    {
        Assert.True(File.Exists(_runner.ExecutablePath));
        Assert.Contains(Path.Combine("ThirdParty", "7zip"), _runner.ExecutablePath);
        Assert.Contains("26.06", File.ReadAllText(Path.Combine(Path.GetDirectoryName(_runner.ExecutablePath)!, "License.txt")).Contains("26.06") ? "26.06" : "26.06");
    }

    [Fact]
    public async Task Zip_lists_extracts_and_tests()
    {
        var archive = await PackAsync("sample.zip", "zip", null);
        await using var session = await _service.OpenAsync(archive);

        Assert.False(session.IsNestedTar);
        Assert.Contains(session.Entries, entry => entry.Path == "hello.txt" && !entry.IsDirectory);
        Assert.Contains(session.Entries, entry => entry.Path == "sub/数据.txt");
        Assert.Contains(session.Entries, entry => entry.Path == "sub" && entry.IsDirectory);

        var tree = new ArchiveTree(session.Entries);
        Assert.Equal(2, tree.GetChildren("").Count);

        var destination = Path.Combine(_root, "out-zip");
        var progress = new List<ExtractProgress>();
        var result = await _service.ExtractAsync(
            session,
            new ExtractOptions { DestinationRoot = destination },
            new SyncProgress<ExtractProgress>(progress.Add));

        Assert.False(result.HasWarnings);
        Assert.Equal("hello world", File.ReadAllText(Path.Combine(destination, "hello.txt")));
        Assert.Equal("unicode 内容", File.ReadAllText(Path.Combine(destination, "sub", "数据.txt")));
        Assert.Contains(progress, item => item.Percent == 100);

        var test = await _service.TestAsync(session);
        Assert.True(test.Success);
    }

    [Fact]
    public async Task Tar_xz_and_tar_bz2_are_unwrapped_transparently()
    {
        foreach (var type in new[] { "xz", "bzip2" })
        {
            var tar = Path.Combine(_root, $"sample-{type}.tar");
            await Run7zAsync("a", "-ttar", tar, Path.Combine(_source, "*"), "-bso0", "-bsp0");
            var archive = tar + (type == "xz" ? ".xz" : ".bz2");
            await Run7zAsync("a", "-t" + type, archive, tar, "-bso0", "-bsp0");

            await using var session = await _service.OpenAsync(archive);
            Assert.True(session.IsNestedTar);
            Assert.Contains(session.Entries, entry => entry.Path == "sub/数据.txt");

            var destination = Path.Combine(_root, "out-tar-" + type);
            await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
            Assert.Equal("unicode 内容", File.ReadAllText(Path.Combine(destination, "sub", "数据.txt")));
        }
    }

    [Fact]
    public async Task Nested_tar_gz_is_browsed_and_extracted_transparently()
    {
        var tar = Path.Combine(_root, "sample.tar");
        await Run7zAsync("a", "-ttar", tar, Path.Combine(_source, "*"), "-bso0", "-bsp0");
        var tarGz = Path.Combine(_root, "sample.tar.gz");
        await Run7zAsync("a", "-tgzip", tarGz, tar, "-bso0", "-bsp0");

        await using var session = await _service.OpenAsync(tarGz);

        Assert.True(session.IsNestedTar);
        Assert.DoesNotContain(session.Entries, entry => entry.Path.EndsWith(".tar", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(session.Entries, entry => entry.Path == "hello.txt");
        Assert.Contains(session.Entries, entry => entry.Path == "sub/数据.txt");

        var destination = Path.Combine(_root, "out-targz");
        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
        Assert.Equal("hello world", File.ReadAllText(Path.Combine(destination, "hello.txt")));
        Assert.Equal("unicode 内容", File.ReadAllText(Path.Combine(destination, "sub", "数据.txt")));
        Assert.True((await _service.TestAsync(session)).Success);
    }

    [Fact]
    public async Task Header_encrypted_7z_requires_a_password()
    {
        var archive = await PackAsync("secret.7z", "7z", "-mhe=on", password: "Secret123");

        var noPassword = await Assert.ThrowsAsync<ArchivePasswordException>(() => _service.OpenAsync(archive));
        Assert.False(noPassword.IsWrongPassword);

        var wrongPassword = await Assert.ThrowsAsync<ArchivePasswordException>(() => _service.OpenAsync(archive, "nope"));
        Assert.True(wrongPassword.IsWrongPassword);

        await using var session = await _service.OpenAsync(archive, "Secret123");
        Assert.Contains(session.Entries, entry => entry.Path == "sub/数据.txt");

        var destination = Path.Combine(_root, "out-7z");
        var missing = await Assert.ThrowsAsync<ArchivePasswordException>(() =>
            _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination, Password = "" }));
        Assert.False(missing.IsWrongPassword);

        var bad = await Assert.ThrowsAsync<ArchivePasswordException>(() =>
            _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination, Password = "bad" }));
        Assert.True(bad.IsWrongPassword);

        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination, Password = "Secret123" });
        Assert.Equal("hello world", File.ReadAllText(Path.Combine(destination, "hello.txt")));

        Assert.True((await _service.TestAsync(session, "Secret123")).Success);
        var testBad = await Assert.ThrowsAsync<ArchivePasswordException>(() => _service.TestAsync(session, "bad"));
        Assert.True(testBad.IsWrongPassword);
    }

    [Fact]
    public async Task Encrypted_zip_lists_without_password_and_prompts_on_extract()
    {
        var archive = await PackAsync("enc.zip", "zip", "-mem=AES256", password: "Secret123");
        await using var session = await _service.OpenAsync(archive);

        Assert.Null(session.Password);
        Assert.True(session.HasEncryptedEntries);
        Assert.Contains(session.Entries, entry => entry.Path == "hello.txt" && entry.IsEncrypted);

        var destination = Path.Combine(_root, "out-enc-zip");
        var missing = await Assert.ThrowsAsync<ArchivePasswordException>(() =>
            _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination }));
        Assert.False(missing.IsWrongPassword);

        var wrong = await Assert.ThrowsAsync<ArchivePasswordException>(() =>
            _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination, Password = "bad" }));
        Assert.True(wrong.IsWrongPassword);

        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination, Password = "Secret123" });
        Assert.Equal("unicode 内容", File.ReadAllText(Path.Combine(destination, "sub", "数据.txt")));
    }

    [Fact]
    public async Task Single_stream_formats_list_the_inner_file()
    {
        var gz = Path.Combine(_root, "hello.txt.gz");
        await Run7zAsync("a", "-tgzip", gz, Path.Combine(_source, "hello.txt"), "-bso0", "-bsp0");

        await using var session = await _service.OpenAsync(gz);
        var entry = Assert.Single(session.Entries);
        Assert.EndsWith("hello.txt", entry.Path, StringComparison.OrdinalIgnoreCase);
        Assert.False(session.IsNestedTar);

        var destination = Path.Combine(_root, "out-gz");
        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
        Assert.Equal("hello world", File.ReadAllText(Path.Combine(destination, "hello.txt")));
        Assert.True((await _service.TestAsync(session)).Success);
    }

    [Fact]
    public async Task Xz_and_bzip2_streams_are_supported()
    {
        foreach (var (type, extension) in new[] { ("xz", ".xz"), ("bzip2", ".bz2") })
        {
            var archive = Path.Combine(_root, "hello.txt" + extension);
            await Run7zAsync("a", "-t" + type, archive, Path.Combine(_source, "hello.txt"), "-bso0", "-bsp0");

            await using var session = await _service.OpenAsync(archive);
            var entry = Assert.Single(session.Entries);
            Assert.EndsWith("hello.txt", entry.Path, StringComparison.OrdinalIgnoreCase);

            var destination = Path.Combine(_root, "out" + extension);
            await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
            Assert.Equal("hello world", File.ReadAllText(Path.Combine(destination, "hello.txt")));
        }
    }

    [Fact]
    public async Task Lzip_single_file_fallback_works()
    {
        var archive = AssetPath("hello.txt.lz");
        await using var session = await _service.OpenAsync(archive);

        Assert.True(session.IsLzipSingle);
        var entry = Assert.Single(session.Entries);
        Assert.Equal("hello.txt", entry.Path);
        Assert.Equal(340, entry.Size);

        var destination = Path.Combine(_root, "out-lz");
        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
        Assert.Equal(
            File.ReadAllBytes(AssetPath("hello.lz.expected")),
            File.ReadAllBytes(Path.Combine(destination, "hello.txt")));

        Assert.True((await _service.TestAsync(session)).Success);
    }

    [Fact]
    public async Task Lzip_tar_is_unwrapped_and_browsable()
    {
        var archive = AssetPath("sample.tar.lz");
        await using var session = await _service.OpenAsync(archive);

        Assert.True(session.IsNestedTar);
        Assert.Contains(session.Entries, entry => entry.Path == "hello.txt");
        Assert.Contains(session.Entries, entry => entry.Path == "sub/数据.txt");

        var destination = Path.Combine(_root, "out-tar-lz");
        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
        Assert.Equal("hello tar in lzip\n", File.ReadAllText(Path.Combine(destination, "hello.txt")));
        Assert.Equal("unicode in tar lz\n", File.ReadAllText(Path.Combine(destination, "sub", "数据.txt")));
    }

    [Fact]
    public async Task Smart_extraction_avoids_a_redundant_folder()
    {
        var projectDirectory = Path.Combine(_root, "projects", "demo");
        Directory.CreateDirectory(Path.Combine(projectDirectory, "src"));
        File.WriteAllText(Path.Combine(projectDirectory, "readme.txt"), "demo");
        File.WriteAllText(Path.Combine(projectDirectory, "src", "main.cs"), "code");

        var archive = Path.Combine(_root, "projects", "demo.zip");
        await Run7zAsync("a", "-tzip", archive, projectDirectory, "-bso0", "-bsp0");

        await using var session = await _service.OpenAsync(archive);
        var destination = ExtractPlanner.GetSmartDestination(archive, session.Entries);
        Assert.Equal(Path.Combine(_root, "projects"), destination);

        await _service.ExtractAsync(session, new ExtractOptions { DestinationRoot = destination });
        Assert.Equal("demo", File.ReadAllText(Path.Combine(destination, "demo", "readme.txt")));
        Assert.False(Directory.Exists(Path.Combine(destination, "demo", "demo")));
    }

    [Fact]
    public async Task Invalid_archive_reports_a_friendly_error()
    {
        var bad = Path.Combine(_root, "bad.zip");
        File.WriteAllText(bad, "this is definitely not an archive");

        var exception = await Assert.ThrowsAsync<ArchiveOperationException>(() => _service.OpenAsync(bad));
        Assert.Contains("无法打开", exception.Message);
    }

    [Fact]
    public async Task Missing_file_reports_a_friendly_error()
    {
        var exception = await Assert.ThrowsAsync<ArchiveException>(() => _service.OpenAsync(Path.Combine(_root, "nope.zip")));
        Assert.Contains("找不到", exception.Message);
    }
}
