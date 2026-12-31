using CapriKit.IO;

namespace CapriKit.AssetPipeline;

/// <summary>
/// Unique asset identifier
/// </summary>
/// <param name="Path">Virtual file path that points to the file the asset originates from, relative paths are relative to the root of the file system.</param>
/// <param name="Key">Optional key to a sub-resources.</param>
public record AssetId(VirtualFilePath Path, string Key = "")
{
    public VirtualFilePath Path { get; } = Path.IsAbsolute ? Path : Path.ToAbsolute(VirtualDirectoryPath.Root);

    public override string ToString()
    {
        if (string.IsNullOrEmpty(Key))
        {
            return Path.ToString();
        }

        return $"{Path}:{Key}";
    }
}

/// <summary>
/// An asset, including its identifier and information on how it was built.
/// </summary>
internal sealed record Asset<TAsset, TSettings>(AssetId Id, TAsset Value, AssetBuildMetaData<TSettings> BuildMetaData)
    where TAsset : class;

/// <summary>
/// Record of the exact transcoder, settings and files used to build an asset.
/// </summary>
internal record class AssetBuildMetaData<TSettings>(Guid TranscoderId, int TranscoderVersion, TSettings Settings, IReadOnlyList<Dependency> Dependencies);

/// <summary>
/// A file used to build the asset and the date and time it was last changed.
/// </summary>
internal sealed record Dependency(VirtualFilePath File, DateTime Version);
