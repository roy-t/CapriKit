using CapriKit.Generators.AssetHandles;
using CapriKit.Tests.TestUtilities;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace CapriKit.Tests.Generators.AssetHandles;

internal class AssetHandleGeneratorTests
{
    private static readonly IEnumerable<(string fileName, SourceText content)> AdditionalFiles =
    [
        new (@"C:/project/CapriKit.Generators.AssetHandles.json", SourceText.From(AssetsJson, Encoding.UTF8)),
        new (@"C:/project/Assets/Model.blend", SourceText.From(string.Empty, Encoding.UTF8)),
        new (@"C:/project/Assets/Strange.file", SourceText.From(string.Empty, Encoding.UTF8)),
    ];

    [Test]
    public async Task Execute()
    {
        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
           new (@"CapriKit.AssetHandles.g.cs", SourceText.From(Expected, Encoding.UTF8))
        ];

        await Assert.That(GeneratorSubject.OfType<AssetHandleGenerator>())
            .WithSources(AssetGeneratorSources.Create("C:/project/Assets"))
            .WithAdditionalFiles(AdditionalFiles)
            .Generates(generatedFiles);
    }

    [Test]
    public async Task Execute_WithMountPoint()
    {
        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
           new (@"CapriKit.AssetHandles.g.cs", SourceText.From(ExpectedWithMountPoint, Encoding.UTF8))
        ];

        await Assert.That(GeneratorSubject.OfType<AssetHandleGenerator>())
            .WithSources(AssetGeneratorSources.Create("C:/project/Assets", "/MyGame"))
            .WithAdditionalFiles(AdditionalFiles)
            .Generates(generatedFiles);
    }

    [Test]
    public async Task Execute_MissingSourceDirectory()
    {
        IEnumerable<DiagnosticResult> diagnostics =
        [
            DiagnosticResult.CompilerError("CGS407")
        ];

        await Assert.That(GeneratorSubject.OfType<AssetHandleGenerator>())
            .WithSources(AssetGeneratorSources.VirtualFilePathStub)
            .WithAdditionalFiles(AdditionalFiles)
            .Generates([], diagnostics);
    }

    private const string AssetsJson = """
        {
          "targetNamespace": "CapriKit.AssetHandles",
          "includedExtensions": [".blend"]
        }
        """;

    private const string Expected = """
        namespace CapriKit.AssetHandles;
        public static class Model
        {
            /// <summary>
            /// Path to Model.blend
            /// </summary>
            public static readonly global::CapriKit.IO.VirtualFilePath blend = new("Model.blend");
        }

        """;

    private const string ExpectedWithMountPoint = """
        namespace CapriKit.AssetHandles;
        public static class Model
        {
            /// <summary>
            /// Path to Model.blend
            /// </summary>
            public static readonly global::CapriKit.IO.VirtualFilePath blend = new("/MyGame/Model.blend");
        }

        """;
}
