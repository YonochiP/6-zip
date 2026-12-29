using SharpCompress.Compressors;
using SharpCompress.Compressors.LZMA;

namespace SixZip.Core.Archives;

internal static class LzipConverter
{
    public static async Task<string> DecompressAsync(string sourcePath, string destinationDirectory, string destinationFileName, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationDirectory);
        var destinationPath = Path.Combine(destinationDirectory, destinationFileName);

        await using var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        await using var lzip = new LZipStream(input, CompressionMode.Decompress);
        await using var output = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await lzip.CopyToAsync(output, 81920, cancellationToken).ConfigureAwait(false);
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        return destinationPath;
    }
}
