using CapriKit.Generators.AssetHandles;
using CapriKit.Tests.TestUtilities;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace CapriKit.Tests.Generators.AssetHandles;

internal class ConfigTypeGeneratorTests
{
    private static readonly IEnumerable<(string fileName, SourceText content)> AdditionalFiles =
    [
        new (@"C:/project/CapriKit.Generators.AssetHandles.json", SourceText.From(ConfigJson, Encoding.UTF8))
    ];

    [Test]
    public async Task Execute()
    {
        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
           new (@"CapriKit.Generators.AssetHandles.json.cs", SourceText.From(Expected, Encoding.UTF8))
        ];

        await Assert.That(GeneratorSubject.OfType<ConfigTypeGenerator>())
            .WithSources(AssetGeneratorSources.Create("C:/project/Assets"))
            .WithAdditionalFiles(AdditionalFiles)
            .Generates(generatedFiles);
    }

    [Test]
    public async Task Execute_WithMountPoint()
    {
        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
           new (@"CapriKit.Generators.AssetHandles.json.cs", SourceText.From(ExpectedWithMountPoint, Encoding.UTF8))
        ];

        await Assert.That(GeneratorSubject.OfType<ConfigTypeGenerator>())
            .WithSources(AssetGeneratorSources.Create("C:/project/Assets", "/MyGame"))
            .WithAdditionalFiles(AdditionalFiles)
            .Generates(generatedFiles);
    }

    private const string ConfigJson = """
        {
          "targetNamespace": "MyGame.Assets",
          "includedExtensions": [".blend"]
        }
        """;

    private const string Expected = """
        namespace MyGame.Assets;
        public static class AssetHandlesConfiguration
        {
            public const string TargetNamespace = "MyGame.Assets";
            public const string SourceDirectory = "C:/project/Assets";
            public static readonly IReadOnlyList<string> IncludedExtensions = [ ".blend" ];
        }

        """;

    private const string ExpectedWithMountPoint = """
        namespace MyGame.Assets;
        public static class AssetHandlesConfiguration
        {
            public const string TargetNamespace = "MyGame.Assets";
            public const string SourceDirectory = "C:/project/Assets";
            public const string MountPoint = "/MyGame";
            public static readonly IReadOnlyList<string> IncludedExtensions = [ ".blend" ];
        }

        """;
}
