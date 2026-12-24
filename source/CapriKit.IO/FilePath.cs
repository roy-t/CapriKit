namespace CapriKit.IO;

/// <summary>
/// Represents a relative or absolute path to a file (that might not exist).
/// The path is not empty or white space and does not contain any illegal characters.
/// Paths are normalized to use the same directory separators and path traversals
/// are resolved for absolute paths. Comparison between file paths, directory paths
/// and strings use OS specific comparison rules.
/// </summary>
public sealed class FilePath : IEquatable<FilePath>
{
    private const PathKind Kind = PathKind.Physical;
    private readonly string Path;

    public FilePath(ReadOnlySpan<char> path)
    {
        if (!IOUtilities.IsValidFilePath(path, Kind))
        {
            throw new ArgumentException($"Invalid file path {path}", nameof(path));
        }

        Path = IOUtilities.Normalize(path, Kind).ToString();
    }

    public ReadOnlySpan<char> FileName => System.IO.Path.GetFileName(Path.AsSpan());

    public ReadOnlySpan<char> FileNameWithoutExtension => System.IO.Path.GetFileNameWithoutExtension(Path.AsSpan());

    public ReadOnlySpan<char> Extension => System.IO.Path.GetExtension(Path.AsSpan());

    public DirectoryPath Directory => new(System.IO.Path.GetDirectoryName(Path.AsSpan()));

    public bool IsAbsolute => IOUtilities.IsAbsolutePath(Path, Kind);

    public FilePath ToAbsolute(DirectoryPath basePath) => new(IOUtilities.ToAbsolute(Path, basePath.ToString(), Kind));

    public FilePath GetPathRelativeTo(DirectoryPath basePath) => new(IOUtilities.GetPathRelativeTo(Path, basePath.ToString(), Kind));

    public bool StartsWith(DirectoryPath beginning) => IOUtilities.StartsWithNormalized(Path, beginning.ToString(), Kind);

    public bool StartsWith(string beginning) => IOUtilities.StartsWith(Path, beginning, Kind);

    public bool Contains(string segment) => IOUtilities.Contains(Path, segment, Kind);

    public bool EndsWith(string ending) => IOUtilities.EndsWith(Path, ending, Kind);

    public override string ToString()
    {
        return Path;
    }

    public static implicit operator string(FilePath? path)
    {
        if (path == null)
        {
            return string.Empty;
        }

        return path.Path;
    }

    public static implicit operator FilePath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new Exception("Cannot convert null or empty string to file path");
        }

        return new FilePath(path);
    }

    public static implicit operator FilePath(ReadOnlySpan<char> path)
    {
        return new FilePath(path);
    }

    public override bool Equals(object? obj) => Equals(obj as FilePath);

    public bool Equals(FilePath? other) => other != null && IOUtilities.PathEquals(Path, other.Path, Kind);

    public static bool operator ==(FilePath? left, FilePath? right) => Equals(left, right);
    public static bool operator !=(FilePath? left, FilePath? right) => !Equals(left, right);

    public override int GetHashCode() => IOUtilities.GetPathHashCode(Path, Kind);
}
