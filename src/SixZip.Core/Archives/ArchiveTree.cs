namespace SixZip.Core.Archives;

public sealed class ArchiveNode
{
    public string Path { get; internal set; } = string.Empty;
    public string Name { get; internal set; } = string.Empty;
    public bool IsDirectory { get; internal set; }
    public long Size { get; internal set; }
    public long? PackedSize { get; internal set; }
    public DateTimeOffset? Modified { get; internal set; }
    public string? Crc { get; internal set; }
    public bool IsEncrypted { get; internal set; }
    public bool IsImplicit { get; internal set; }
    public long TotalSize { get; internal set; }
    public int TotalFiles { get; internal set; }
    public int TotalFolders { get; internal set; }
}

/// <summary>
/// A directory tree built from archive entries. Missing intermediate folders are synthesized so
/// archives without explicit directory records still browse correctly.
/// </summary>
public sealed class ArchiveTree
{
    private readonly Dictionary<string, ArchiveNode> _nodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<ArchiveNode>> _children = new(StringComparer.OrdinalIgnoreCase);

    public ArchiveTree(IEnumerable<ArchiveEntry> entries)
    {
        _nodes[string.Empty] = new ArchiveNode { Path = string.Empty, Name = string.Empty, IsDirectory = true };

        foreach (var entry in entries)
        {
            var path = Normalize(entry.Path);
            if (path.Length == 0)
            {
                continue;
            }

            if (_nodes.TryGetValue(path, out var existing))
            {
                if (entry.IsDirectory)
                {
                    existing.IsDirectory = true;
                    existing.IsImplicit = false;
                    existing.Modified = entry.Modified ?? existing.Modified;
                    existing.IsEncrypted = existing.IsEncrypted || entry.IsEncrypted;
                }
                else if (!existing.IsDirectory)
                {
                    existing.IsImplicit = false;
                    existing.Size = entry.Size;
                    existing.PackedSize = entry.PackedSize;
                    existing.Modified = entry.Modified;
                    existing.Crc = entry.Crc;
                    existing.IsEncrypted = entry.IsEncrypted;
                }

                continue;
            }

            var node = EnsureNode(path, entry.IsDirectory);
            node.IsDirectory = entry.IsDirectory;
            if (!entry.IsDirectory)
            {
                node.IsImplicit = false;
                node.Size = entry.Size;
                node.PackedSize = entry.PackedSize;
                node.Modified = entry.Modified;
                node.Crc = entry.Crc;
                node.IsEncrypted = entry.IsEncrypted;
            }
            else
            {
                node.IsImplicit = false;
                node.Modified = entry.Modified;
                node.IsEncrypted = entry.IsEncrypted;
            }
        }

        ComputeTotals();
        BuildChildrenIndex();
    }

    public ArchiveNode Root => _nodes[string.Empty];

    public bool TryGetNode(string path, out ArchiveNode node) => _nodes.TryGetValue(Normalize(path), out node!);

    public IReadOnlyList<ArchiveNode> GetChildren(string directoryPath)
    {
        var path = Normalize(directoryPath);
        return _children.TryGetValue(path, out var list) ? list : Array.Empty<ArchiveNode>();
    }

    public IReadOnlyList<ArchiveNode> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<ArchiveNode>();
        }

        var term = query.Trim();
        return _nodes.Values
            .Where(node => node.Path.Length > 0 && node.Path.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(node => node.Path, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string Normalize(string path)
    {
        var normalized = PathSafety.NormalizeEntryPath(path).TrimStart('/');
        return normalized == "." ? string.Empty : normalized;
    }

    private ArchiveNode EnsureNode(string path, bool isDirectory)
    {
        if (_nodes.TryGetValue(path, out var existing))
        {
            return existing;
        }

        var slash = path.LastIndexOf('/');
        var parentPath = slash < 0 ? string.Empty : path[..slash];
        var name = slash < 0 ? path : path[(slash + 1)..];
        if (parentPath.Length > 0)
        {
            EnsureNode(parentPath, isDirectory: true);
        }

        var node = new ArchiveNode
        {
            Path = path,
            Name = name,
            IsDirectory = isDirectory,
            IsImplicit = isDirectory,
        };
        _nodes[path] = node;
        return node;
    }

    private void ComputeTotals()
    {
        foreach (var node in _nodes.Values)
        {
            if (node.IsDirectory || node.Path.Length == 0)
            {
                continue;
            }

            var parent = GetParentPath(node.Path);
            while (true)
            {
                var parentNode = _nodes[parent];
                parentNode.TotalSize += node.Size;
                parentNode.TotalFiles += 1;
                if (parent.Length == 0)
                {
                    break;
                }

                parent = GetParentPath(parent);
            }
        }

        foreach (var directory in _nodes.Values)
        {
            if (!directory.IsDirectory || directory.Path.Length == 0)
            {
                continue;
            }

            var parent = GetParentPath(directory.Path);
            while (true)
            {
                _nodes[parent].TotalFolders += 1;
                if (parent.Length == 0)
                {
                    break;
                }

                parent = GetParentPath(parent);
            }
        }
    }

    private void BuildChildrenIndex()
    {
        foreach (var node in _nodes.Values)
        {
            if (node.Path.Length == 0)
            {
                continue;
            }

            var parent = GetParentPath(node.Path);
            if (!_children.TryGetValue(parent, out var list))
            {
                list = new List<ArchiveNode>();
                _children[parent] = list;
            }

            list.Add(node);
        }

        foreach (var list in _children.Values)
        {
            list.Sort(static (left, right) =>
            {
                if (left.IsDirectory != right.IsDirectory)
                {
                    return left.IsDirectory ? -1 : 1;
                }

                return StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name);
            });
        }
    }

    private static string GetParentPath(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? string.Empty : path[..slash];
    }
}
