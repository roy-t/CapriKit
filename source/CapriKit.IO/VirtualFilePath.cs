namespace CapriKit.IO;

/// <summary>
/// Represents a relative or absolute path to a file in a virtual file system (that might not exist).
/// Unlike a <see cref="FilePath"/>, an absolute virtual path starts with '/' and is not tied to a drive
/// or physical directory. The path is not empty or white space and does not contain any character that
/// is illegal on any operating system. Paths are normalized to use '/' as directory separator and path
/// traversals are resolved for absolute paths, a path that points above the root is invalid.
/// Comparison always ignores case, regardless of the operating system. There is no implicit conversion
/// to string, so a virtual path cannot accidentally be passed to an API that expects a physical path.
/// </summary>
public sealed class VirtualFilePath : IEquatable<VirtualFilePath>
{
    private const PathKind Kind = PathKind.Virtual;
    private readonly string Path;

    public VirtualFilePath(ReadOnlySpan<char> path)
    {
        if (!IOUtilities.IsValidFilePath(path, Kind))
        {
            throw new ArgumentException($"Invalid virtual file path {path}", nameof(path));
        }

        Path = IOUtilities.Normalize(path, Kind).ToString();
    }

    public ReadOnlySpan<char> FileName => System.IO.Path.GetFileName(Path.AsSpan());

    public ReadOnlySpan<char> FileNameWithoutExtension => System.IO.Path.GetFileNameWithoutExtension(Path.AsSpan());

    public ReadOnlySpan<char> Extension => System.IO.Path.GetExtension(Path.AsSpan());

    public VirtualDirectoryPath Directory => new(System.IO.Path.GetDirectoryName(Path.AsSpan()));

    public bool IsAbsolute => IOUtilities.IsAbsolutePath(Path, Kind);

    public VirtualFilePath ToAbsolute(VirtualDirectoryPath basePath) => new(IOUtilities.ToAbsolute(Path, basePath.ToString(), Kind));

    public VirtualFilePath GetPathRelativeTo(VirtualDirectoryPath basePath) => new(IOUtilities.GetPathRelativeTo(Path, basePath.ToString(), Kind));

    public bool StartsWith(VirtualDirectoryPath beginning) => IOUtilities.StartsWithNormalized(Path, beginning.ToString(), Kind);

    public bool StartsWith(string beginning) => IOUtilities.StartsWith(Path, beginning, Kind);

    public bool Contains(string segment) => IOUtilities.Contains(Path, segment, Kind);

    public bool EndsWith(string ending) => IOUtilities.EndsWith(Path, ending, Kind);

    public override string ToString() => Path;

    public static implicit operator VirtualFilePath(string path) => new(path);

    public static implicit operator VirtualFilePath(ReadOnlySpan<char> path) => new(path);

    public override bool Equals(object? obj) => Equals(obj as VirtualFilePath);

    public bool Equals(VirtualFilePath? other) => other != null && IOUtilities.PathEquals(Path, other.Path, Kind);

    public static bool operator ==(VirtualFilePath? left, VirtualFilePath? right) => Equals(left, right);
    public static bool operator !=(VirtualFilePath? left, VirtualFilePath? right) => !Equals(left, right);

    public override int GetHashCode() => IOUtilities.GetPathHashCode(Path, Kind);
}
