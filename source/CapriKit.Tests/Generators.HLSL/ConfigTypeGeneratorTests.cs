using CapriKit.Generators.HLSL;
using CapriKit.Tests.TestUtilities;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace CapriKit.Tests.Generators.HLSL;

internal class ConfigTypeGeneratorTests
{
    private static readonly IEnumerable<(string fileName, SourceText content)> AdditionalFiles =
    [
        new (@"C:/project/CapriKit.Generators.HLSL.json", SourceText.From(ConfigJson, Encoding.UTF8))
    ];

    [Test]
    public async Task Execute()
    {
        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
           new (@"CapriKit.Generators.HLSL.json.cs", SourceText.From(Expected, Encoding.UTF8))
        ];

        await Assert.That(GeneratorSubject.OfType<ConfigTypeGenerator>())
            .WithSources(AssetGeneratorSources.Create("C:/project/Assets/Shaders"))
            .WithAdditionalFiles(AdditionalFiles)
            .Generates(generatedFiles);
    }

    [Test]
    public async Task Execute_WithMountPoint()
    {
        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
           new (@"CapriKit.Generators.HLSL.json.cs", SourceText.From(ExpectedWithMountPoint, Encoding.UTF8))
        ];

        await Assert.That(GeneratorSubject.OfType<ConfigTypeGenerator>())
            .WithSources(AssetGeneratorSources.Create("C:/project/Assets/Shaders", "/MyGame"))
            .WithAdditionalFiles(AdditionalFiles)
            .Generates(generatedFiles);
    }

    private const string ConfigJson = """
        {
          "targetNamespace": "MyGame.Shaders"
        }
        """;

    private const string Expected = """
        namespace MyGame.Shaders;
        public static class ShaderConfiguration
        {
            public const string TargetNamespace = "MyGame.Shaders";
            public const string SourceDirectory = "C:/project/Assets/Shaders";
        }

        """;

    private const string ExpectedWithMountPoint = """
        namespace MyGame.Shaders;
        public static class ShaderConfiguration
        {
            public const string TargetNamespace = "MyGame.Shaders";
            public const string SourceDirectory = "C:/project/Assets/Shaders";
            public const string MountPoint = "/MyGame";
        }

        """;
}
