namespace CapriKit.IO;

/// <summary>
/// Represents a relative or absolute path to a directory in a virtual file system (that might not exist).
/// Unlike a <see cref="DirectoryPath"/>, an absolute virtual path starts with '/' and is not tied to a drive
/// or physical directory. The path can be an empty string but it cannot contain any character that is
/// illegal on any operating system. Paths are normalized to use '/' as directory separator and path
/// traversals are resolved for absolute paths, a path that points above the root is invalid.
/// Comparison always ignores case, regardless of the operating system. There is no implicit conversion
/// to string, so a virtual path cannot accidentally be passed to an API that expects a physical path.
/// </summary>
public sealed class VirtualDirectoryPath : IEquatable<VirtualDirectoryPath>
{
    private const PathKind Kind = PathKind.Virtual;
    public static VirtualDirectoryPath Empty { get; } = new(string.Empty);
    public static VirtualDirectoryPath Root { get; } = new("/");
    private readonly string Path;

    public VirtualDirectoryPath(ReadOnlySpan<char> path)
    {
        if (!IOUtilities.IsValidPath(path, Kind))
        {
            throw new ArgumentException($"Invalid virtual directory path: {path}", nameof(path));
        }

        Path = IOUtilities.AddTrailingDirectorySeparator(IOUtilities.Normalize(path, Kind)).ToString();
    }

    public bool IsAbsolute => IOUtilities.IsAbsolutePath(Path, Kind);

    public VirtualDirectoryPath? Parent
    {
        get
        {
            var parent = IOUtilities.GetParentDirectory(Path);
            return parent.IsEmpty ? null : new VirtualDirectoryPath(parent);
        }
    }

    public VirtualDirectoryPath ToAbsolute(VirtualDirectoryPath basePath) => new(IOUtilities.ToAbsolute(Path, basePath.Path, Kind));

    public VirtualDirectoryPath GetPathRelativeTo(VirtualDirectoryPath basePath) => new(IOUtilities.GetPathRelativeTo(Path, basePath.Path, Kind));

    public bool StartsWith(VirtualDirectoryPath beginning) => IOUtilities.StartsWithNormalized(Path, beginning.Path, Kind);

    public bool StartsWith(string beginning) => IOUtilities.StartsWith(Path, beginning, Kind);

    public bool Contains(string segment) => IOUtilities.Contains(Path, segment, Kind);

    public bool EndsWith(string ending) => IOUtilities.EndsWith(Path, ending, Kind);

    public VirtualDirectoryPath Append(VirtualDirectoryPath[] path)
    {
        ReadOnlySpan<char> joined = Path;
        foreach (var p in path)
        {
            joined = IOUtilities.Join(joined, p.Path, Kind);
        }

        return new VirtualDirectoryPath(joined);
    }

    public VirtualFilePath Append(VirtualFilePath file) => new(IOUtilities.Join(Path, file.ToString(), Kind));

    public override string ToString() => Path;

    public static implicit operator VirtualDirectoryPath(string path) => new(path);

    public static implicit operator VirtualDirectoryPath(ReadOnlySpan<char> path) => new(path);

    public override bool Equals(object? obj) => Equals(obj as VirtualDirectoryPath);

    public bool Equals(VirtualDirectoryPath? other) => other != null && IOUtilities.PathEquals(Path, other.Path, Kind);

    public static bool operator ==(VirtualDirectoryPath? left, VirtualDirectoryPath? right) => Equals(left, right);
    public static bool operator !=(VirtualDirectoryPath? left, VirtualDirectoryPath? right) => !Equals(left, right);

    public override int GetHashCode() => IOUtilities.GetPathHashCode(Path, Kind);
}
