using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace CapriKit.Tests.TestUtilities;

/// <summary>
/// Sources that the asset generators need in the test compilation: the project's asset metadata and a stand-in
/// for CapriKit.IO, which targets a newer framework than the reference assemblies of the test harness.
/// </summary>
internal static class AssetGeneratorSources
{
    public static (string fileName, SourceText content)[] Create(string sourceDirectory, string? mountPoint = null)
    {
        var metadata = new StringBuilder();
        metadata.AppendLine($"[assembly: System.Reflection.AssemblyMetadata(\"CapriKit.AssetSourceDirectory\", @\"{sourceDirectory}\")]");
        if (mountPoint != null)
        {
            metadata.AppendLine($"[assembly: System.Reflection.AssemblyMetadata(\"CapriKit.AssetMountPoint\", @\"{mountPoint}\")]");
        }

        return [new("AssetMetadata.cs", SourceText.From(metadata.ToString(), Encoding.UTF8)), VirtualFilePathStub, GlobalUsings];
    }

    public static readonly (string fileName, SourceText content) VirtualFilePathStub = new("VirtualFilePath.cs", SourceText.From("""
        namespace CapriKit.IO
        {
            public sealed class VirtualFilePath
            {
                public VirtualFilePath(string path) { }
            }
        }
        """, Encoding.UTF8));

    private static readonly (string fileName, SourceText content) GlobalUsings = new("GlobalUsings.cs", SourceText.From("""
        global using System.Collections.Generic;
        """, Encoding.UTF8));
}
