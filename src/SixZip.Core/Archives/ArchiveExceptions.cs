namespace SixZip.Core.Archives;

public class ArchiveException : Exception
{
    public ArchiveException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>The archive needs a password, or the supplied password was rejected.</summary>
public sealed class ArchivePasswordException : ArchiveException
{
    public ArchivePasswordException(bool isWrongPassword, string? message = null, Exception? innerException = null)
        : base(message ?? (isWrongPassword ? "密码错误，请重试。" : "该压缩包已加密，请输入密码。"), innerException)
    {
        IsWrongPassword = isWrongPassword;
    }

    public bool IsWrongPassword { get; }
}

/// <summary>Extraction was blocked because the archive contains unsafe entry paths.</summary>
public sealed class UnsafeArchiveException : ArchiveException
{
    public UnsafeArchiveException(IReadOnlyList<PathIssue> issues)
        : base("压缩包中包含不安全的文件路径，已停止解压以防路径穿越。")
    {
        Issues = issues;
    }

    public IReadOnlyList<PathIssue> Issues { get; }
}

public sealed class ArchiveOperationException : ArchiveException
{
    public ArchiveOperationException(string message, int exitCode = 0, Exception? innerException = null)
        : base(message, innerException)
    {
        ExitCode = exitCode;
    }

    public int ExitCode { get; }
}
