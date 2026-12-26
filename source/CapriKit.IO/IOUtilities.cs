using System.Buffers;
using System.Text;

namespace CapriKit.IO;

public static class IOUtilities
{
    private const char DirectorySeperator = '/';
    private const char AltDirectorySeperator = '\\';

    private static readonly SearchValues<char> InvalidFileNameChars = SearchValues.Create(Path.GetInvalidFileNameChars());
    private static readonly SearchValues<char> InvalidPathChars = SearchValues.Create(Path.GetInvalidPathChars());

    private const string VirtualInvalidChars = "\0\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\t\n\u000B\f\r\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F<>:\"|?*";
    private static readonly SearchValues<char> VirtualInvalidFileNameChars = SearchValues.Create(VirtualInvalidChars + "/\\");
    private static readonly SearchValues<char> VirtualInvalidPathChars = SearchValues.Create(VirtualInvalidChars);

    public static StringComparison GetPathComparisonType(PathKind kind)
    {
        if (kind == PathKind.Virtual || OperatingSystem.IsWindows())
        {
            return StringComparison.OrdinalIgnoreCase;
        }

        return StringComparison.Ordinal;
    }

    public static bool IsAbsolutePath(ReadOnlySpan<char> path, PathKind kind)
    {
        return kind switch
        {
            PathKind.Physical => Path.IsPathFullyQualified(path),
            PathKind.Virtual => path.Length > 0 && (path[0] == DirectorySeperator || path[0] == AltDirectorySeperator),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    public static bool PathEquals(ReadOnlySpan<char> a, ReadOnlySpan<char> b, PathKind kind)
    {
        return a.Equals(b, GetPathComparisonType(kind));
    }

    public static int GetPathHashCode(ReadOnlySpan<char> path, PathKind kind)
    {
        return string.GetHashCode(path, GetPathComparisonType(kind));
    }

    public static bool StartsWith(ReadOnlySpan<char> path, ReadOnlySpan<char> beginning, PathKind kind)
    {
        return path.StartsWith(Normalize(beginning, kind), GetPathComparisonType(kind));
    }

    internal static bool StartsWithNormalized(ReadOnlySpan<char> path, ReadOnlySpan<char> normalizedBeginning, PathKind kind)
    {
        return path.StartsWith(normalizedBeginning, GetPathComparisonType(kind));
    }

    public static bool Contains(ReadOnlySpan<char> path, ReadOnlySpan<char> segment, PathKind kind)
    {
        return path.Contains(Normalize(segment, kind), GetPathComparisonType(kind));
    }

    public static bool EndsWith(ReadOnlySpan<char> path, ReadOnlySpan<char> ending, PathKind kind)
    {
        return path.EndsWith(Normalize(ending, kind), GetPathComparisonType(kind));
    }

    public static ReadOnlySpan<char> GetParentDirectory(ReadOnlySpan<char> directory)
    {
        return Path.GetDirectoryName(RemoveTrailingDirectorySeparator(directory));
    }

    public static ReadOnlySpan<char> Join(ReadOnlySpan<char> basePath, ReadOnlySpan<char> relativePath, PathKind kind)
    {
        if (IsAbsolutePath(relativePath, kind))
        {
            throw new Exception($"Cannot append absolute path {relativePath} to {basePath}");
        }

        return Path.Join(basePath, relativePath);
    }

    public static ReadOnlySpan<char> ToAbsolute(ReadOnlySpan<char> path, ReadOnlySpan<char> basePath, PathKind kind)
    {
        if (IsAbsolutePath(path, kind))
        {
            throw new Exception($"Cannot prepend base path {basePath} to absolute path {path}");
        }

        if (!IsAbsolutePath(basePath, kind))
        {
            throw new Exception($"Cannot get the absolute path to {path} using a relative base path ({basePath})");
        }

        return Normalize(Path.Join(basePath, path), kind);
    }

    public static ReadOnlySpan<char> GetPathRelativeTo(ReadOnlySpan<char> path, ReadOnlySpan<char> basePath, PathKind kind)
    {
        var directory = AddTrailingDirectorySeparator(basePath);
        if (!path.StartsWith(directory, GetPathComparisonType(kind)))
        {
            throw new Exception($"Path {path} is not in the given base path {basePath} or a sub directory of it.");
        }

        return path[directory.Length..];
    }

    /// <summary>
    /// Changes all path separators to "/" as both the Unix and Windows APIs recognize that character
    /// </summary>
    public static ReadOnlySpan<char> NormalizePathSeparators(ReadOnlySpan<char> path)
    {
        if (!path.Contains(AltDirectorySeperator))
        {
            return path;
        }

        return path.ToString().Replace(AltDirectorySeperator, DirectorySeperator);
    }

    public static ReadOnlySpan<char> NormalizeDotSegments(ReadOnlySpan<char> path, PathKind kind)
    {
        if (!IsAbsolutePath(path, kind))
        {
            throw new Exception($"Cannot normalize dot segments on relative path: {path}");
        }

        return kind switch
        {
            PathKind.Physical => Path.GetFullPath(path.ToString()),
            PathKind.Virtual => NormalizeVirtualDotSegments(path),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    // Resolves '.' and '..' segments and collapses repeated separators of an absolute virtual path:
    // "/a/./b//../c/" -> "/a/c/", "/a/.." -> "/", "/.." throws because it points above the root.
    private static string NormalizeVirtualDotSegments(ReadOnlySpan<char> path)
    {
        var segments = new List<string>();
        foreach (var range in path.SplitAny(DirectorySeperator, AltDirectorySeperator))
        {
            var segment = path[range];
            if (segment.IsEmpty || segment is ".")
            {
                continue;
            }

            if (segment is "..")
            {
                if (segments.Count == 0)
                {
                    throw new Exception($"Path {path} points above the root");
                }

                segments.RemoveAt(segments.Count - 1);
            }
            else
            {
                segments.Add(segment.ToString());
            }
        }

        var normalized = DirectorySeperator + string.Join(DirectorySeperator, segments);
        var hasTrailingSeparator = path[^1] == DirectorySeperator || path[^1] == AltDirectorySeperator;
        return hasTrailingSeparator && segments.Count > 0
            ? normalized + DirectorySeperator
            : normalized;
    }

    public static ReadOnlySpan<char> Normalize(ReadOnlySpan<char> path, PathKind kind)
    {
        if (IsAbsolutePath(path, kind))
        {
            path = NormalizeDotSegments(path, kind);
        }
        path = NormalizePathSeparators(path);

        return path;
    }

    public static ReadOnlySpan<char> AddTrailingDirectorySeparator(ReadOnlySpan<char> path)
    {
        if (path.Length > 0 && path[^1] != DirectorySeperator && path[^1] != AltDirectorySeperator)
        {
            return path.ToString() + DirectorySeperator;
        }

        return path;
    }

    public static ReadOnlySpan<char> RemoveTrailingDirectorySeparator(ReadOnlySpan<char> path)
    {
        if (path.Length == 0)
        {
            return path;
        }

        if (path[^1] != DirectorySeperator && path[^1] != AltDirectorySeperator)
        {
            return path;
        }

        return path[0..^1];
    }

    /// <summary>
    /// Determines if a file name is not just whitespace or contains any invalid character.
    /// </summary>
    /// <remarks>The list of invalid character (and thus the exact behavior of this method) is operating system dependent</remarks>
    public static bool IsValidFileName(ReadOnlySpan<char> name, PathKind kind)
    {
        if (name.IsWhiteSpace())
        {
            return false;
        }

        var invalidChars = kind == PathKind.Virtual ? VirtualInvalidFileNameChars : InvalidFileNameChars;
        return !name.ContainsAny(invalidChars);
    }

    /// <summary>
    /// Determines if a path to a file has any invalid characters. An empty
    /// path is invalid as it does not identify a single file.
    /// </summary>
    /// <remarks>The list of invalid character (and thus the exact behavior of this method) is operating system dependent</remarks>
    public static bool IsValidFilePath(ReadOnlySpan<char> path, PathKind kind)
    {
        if (path.IsWhiteSpace())
        {
            return false;
        }

        var fileName = Path.GetFileName(path);
        var directory = Path.GetDirectoryName(path);

        return IsValidFileName(fileName, kind) && IsValidPath(directory, kind);
    }

    /// <summary>
    /// Determines if a path contains any invalid characters, note that an empty path is valid
    /// as it could be a relative path to the current directory
    /// </summary>
    /// <remarks>The list of invalid character (and thus the exact behavior of this method) is operating system dependent</remarks>
    public static bool IsValidPath(ReadOnlySpan<char> path, PathKind kind)
    {
        var invalidChars = kind == PathKind.Virtual ? VirtualInvalidPathChars : InvalidPathChars;
        return !path.ContainsAny(invalidChars);
    }

    /// <summary>
    /// Escapes a string so that it can be used as a valid file name
    /// </summary>
    /// <remarks>The list of invalid character (and thus the exact behavior of this method) is operating system dependent</remarks>
    public static ReadOnlySpan<char> EscapeFileName(ReadOnlySpan<char> name)
    {
        if (IsValidFileName(name, PathKind.Physical))
        {
            return name;
        }

        var builder = new StringBuilder();
        foreach (var c in name)
        {
            if (InvalidFileNameChars.Contains(c))
            {
                var hexadecimal = ((int)c).ToString("X2");
                builder.Append('%');
                builder.Append(hexadecimal);
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Looks for a file with the specified name, starting at the starting directory and then traversing up towards the root
    /// </summary>
    public static DirectoryPath? SearchForDirectoryWithMarker(DirectoryPath startingDirectory, FilePath marker)
    {
        DirectoryPath? current = startingDirectory;
        while (current != null)
        {
            var markerPath = current.Append(marker);
            if (File.Exists(markerPath))
            {
                return current;
            }

            current = current.Parent;
        }

        return null;
    }
}
