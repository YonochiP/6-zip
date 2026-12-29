using System.Text.RegularExpressions;

namespace SixZip.Core.Archives;

public static partial class ArchiveErrorMapper
{
    public static bool IsPasswordError(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        return PasswordErrorRegex().IsMatch(text);
    }

    public static string Describe(string stderr, int exitCode)
    {
        var text = (stderr ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return $"操作失败（7-Zip 退出码 {exitCode}）。";
        }

        if (NotArchiveRegex().IsMatch(text))
        {
            return "无法打开文件：它不是受支持的压缩包，或者文件已损坏。";
        }

        if (Regex.IsMatch(text, "Is not archive", RegexOptions.IgnoreCase))
        {
            return "无法打开文件：它不是受支持的压缩包，或者文件已损坏。";
        }

        if (Regex.IsMatch(text, "Unsupported Method", RegexOptions.IgnoreCase))
        {
            return "压缩包使用了不支持的压缩或加密算法。";
        }

        if (Regex.IsMatch(text, "CRC Failed|Data Error|Unexpected end of data|Headers Error|Unconfirmed start of archive|There are data after the end", RegexOptions.IgnoreCase))
        {
            return "压缩包已损坏或数据校验失败。";
        }

        if (Regex.IsMatch(text, "Access is denied|Access denied", RegexOptions.IgnoreCase))
        {
            return "访问被拒绝，请检查文件或目标文件夹的权限，或确认文件未被其他程序占用。";
        }

        if (Regex.IsMatch(text, "Disk full|not enough space", RegexOptions.IgnoreCase))
        {
            return "磁盘空间不足，无法完成操作。";
        }

        if (Regex.IsMatch(text, "The system cannot find the file|The system cannot find the path|No such file", RegexOptions.IgnoreCase))
        {
            return "找不到文件或文件夹。";
        }

        var firstLine = text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => Regex.Replace(line, @"^\s*ERROR:\s*", string.Empty, RegexOptions.IgnoreCase).Trim())
            .FirstOrDefault(line => line.Length > 0);

        return string.IsNullOrEmpty(firstLine)
            ? $"操作失败（7-Zip 退出码 {exitCode}）。"
            : firstLine;
    }

    public static string CleanWarningText(string text)
    {
        var lines = (text ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Distinct()
            .Take(5)
            .ToList();

        return lines.Count == 0 ? "操作完成，但 7-Zip 报告了非致命问题。" : string.Join(Environment.NewLine, lines);
    }

    [GeneratedRegex(@"Wrong password|Cannot open encrypted archive|Data Error in encrypted file|Enter password|Can not open encrypted archive", RegexOptions.IgnoreCase)]
    private static partial Regex PasswordErrorRegex();

    [GeneratedRegex(@"Can(?:not|'t) open (?:the )?file as|Cannot open the file as \[|Is not archive", RegexOptions.IgnoreCase)]
    private static partial Regex NotArchiveRegex();
}
