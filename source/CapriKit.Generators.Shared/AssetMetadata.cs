using Microsoft.CodeAnalysis;

namespace CapriKit.Generators.Shared;

/// <summary>
/// The content description that a project declares in its csproj using
/// <code>&lt;AssemblyMetadata Include="CapriKit.AssetSourceDirectory" Value="..." /&gt;</code> and
/// <code>&lt;AssemblyMetadata Include="CapriKit.AssetMountPoint" Value="..." /&gt;</code>.
/// </summary>
public sealed record AssetMetadata(string? SourceDirectory, string? MountPoint)
{
    public const string SourceDirectoryKey = "CapriKit.AssetSourceDirectory";
    public const string MountPointKey = "CapriKit.AssetMountPoint";

    private const string InvalidMountPointChars = "<>:\"|?*\\";

    public static IncrementalValueProvider<AssetMetadata> CreateProvider(IncrementalGeneratorInitializationContext context)
    {
        return context.CompilationProvider.Select((compilation, _) => Read(compilation.Assembly));
    }

    public bool IsValid => SourceDirectoryError is null && MountPointError is null;

    public string? SourceDirectoryError
    {
        get
        {
            if (string.IsNullOrWhiteSpace(SourceDirectory))
            {
                return $"Add `<ItemGroup><AssemblyMetadata Include=\"{SourceDirectoryKey}\" Value=\"$(MSBuildProjectDirectory)\\Assets\"/></ItemGroup>` to your project to define the directory that contains your assets";
            }

            if (!Path.IsPathRooted(SourceDirectory))
            {
                return $"{SourceDirectoryKey} must be an absolute path, but is '{SourceDirectory}'";
            }

            return null;
        }
    }

    public string? MountPointError
    {
        get
        {
            if (MountPoint is null)
            {
                return null;
            }

            if (!MountPoint.StartsWith("/") || MountPoint.Any(c => char.IsControl(c) || InvalidMountPointChars.Contains(c)))
            {
                return $"{MountPointKey} must be an absolute virtual path that starts with '/' and contains no '{InvalidMountPointChars}' or control characters, but is '{MountPoint}'";
            }

            return null;
        }
    }

    /// <summary>
    /// Returns true if the file is inside the source directory.
    /// </summary>
    public bool Contains(string fullPath)
    {
        return new Uri(WithTrailingSeparator(SourceDirectory!)).IsBaseOf(new Uri(fullPath));
    }

    /// <summary>
    /// Converts a file in the source directory to its virtual path, which starts with the mount point if one is defined.
    /// </summary>
    public string ToVirtualPath(string fullPath)
    {
        var relativePath = SourceCodeUtils.GetRelativePath(SourceDirectory!, fullPath).Replace('\\', '/');
        return MountPoint switch
        {
            null => relativePath,
            "/" => $"/{relativePath}",
            _ => $"{MountPoint}/{relativePath}"
        };
    }

    private static AssetMetadata Read(IAssemblySymbol assembly)
    {
        string? sourceDirectory = null;
        string? mountPoint = null;
        foreach (var attribute in assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != "System.Reflection.AssemblyMetadataAttribute" || attribute.ConstructorArguments.Length != 2)
            {
                continue;
            }

            var key = attribute.ConstructorArguments[0].Value as string;
            var value = attribute.ConstructorArguments[1].Value as string;
            if (key == SourceDirectoryKey)
            {
                sourceDirectory = value;
            }
            else if (key == MountPointKey)
            {
                mountPoint = value;
            }
        }

        return new AssetMetadata(sourceDirectory, TrimMountPoint(mountPoint));
    }

    private static string? TrimMountPoint(string? mountPoint)
    {
        if (mountPoint is null || mountPoint == "/")
        {
            return mountPoint;
        }

        return mountPoint.TrimEnd('/');
    }

    private static string WithTrailingSeparator(string directory)
    {
        return directory.EndsWith("\\") || directory.EndsWith("/") ? directory : directory + Path.DirectorySeparatorChar;
    }
}
