namespace CapriKit.IO;

/// <summary>
/// Represents a relative or absolute path to a directory (that might not exist).
/// The path can be an empty string but it cannot contain any illegal characters.
/// Paths are normalized to use the same directory separators and path traversals
/// are resolved for absolute paths. Comparison between file paths, directory paths
/// and string use OS specific comparison rules.
/// </summary>
public sealed class DirectoryPath : IEquatable<DirectoryPath>
{
    private const PathKind Kind = PathKind.Physical;
    public static DirectoryPath Empty { get; } = new(null);
    private readonly string Path;

    public DirectoryPath(ReadOnlySpan<char> path)
    {
        if (!IOUtilities.IsValidPath(path, Kind))
        {
            throw new ArgumentException($"Invalid directory path: {path}", nameof(path));
        }

        Path = IOUtilities.AddTrailingDirectorySeparator(IOUtilities.Normalize(path, Kind)).ToString();
    }

    public bool IsAbsolute => IOUtilities.IsAbsolutePath(Path, Kind);

    public DirectoryPath? Parent
    {
        get
        {
            var parent = IOUtilities.GetParentDirectory(Path);
            return parent.IsEmpty ? null : new DirectoryPath(parent);
        }
    }

    public DirectoryPath ToAbsolute(DirectoryPath basePath) => new(IOUtilities.ToAbsolute(Path, basePath.Path, Kind));

    public DirectoryPath GetPathRelativeTo(DirectoryPath basePath) => new(IOUtilities.GetPathRelativeTo(Path, basePath.Path, Kind));

    public bool StartsWith(DirectoryPath beginning) => IOUtilities.StartsWithNormalized(Path, beginning.Path, Kind);

    public bool StartsWith(string beginning) => IOUtilities.StartsWith(Path, beginning, Kind);

    public bool Contains(string segment) => IOUtilities.Contains(Path, segment, Kind);

    public bool EndsWith(string ending) => IOUtilities.EndsWith(Path, ending, Kind);

    public DirectoryPath Append(DirectoryPath[] path)
    {
        ReadOnlySpan<char> joined = Path;
        foreach (var p in path)
        {
            joined = IOUtilities.Join(joined, p.Path, Kind);
        }

        return new DirectoryPath(joined);
    }

    public FilePath Append(FilePath file) => new(IOUtilities.Join(Path, file.ToString(), Kind));

    public override string ToString()
    {
        return Path;
    }

    public static implicit operator string(DirectoryPath? path)
    {
        if (path == null)
        {
            return string.Empty;
        }

        return path.Path;
    }

    public static implicit operator DirectoryPath(string? path)
    {
        return new DirectoryPath(path);
    }

    public static implicit operator DirectoryPath(ReadOnlySpan<char> path)
    {
        return new DirectoryPath(path);
    }

    public override bool Equals(object? obj) => Equals(obj as DirectoryPath);

    public bool Equals(DirectoryPath? other) => other != null && IOUtilities.PathEquals(Path, other.Path, Kind);

    public static bool operator ==(DirectoryPath? left, DirectoryPath? right) => Equals(left, right);
    public static bool operator !=(DirectoryPath? left, DirectoryPath? right) => !Equals(left, right);

    public override int GetHashCode() => IOUtilities.GetPathHashCode(Path, Kind);
}
