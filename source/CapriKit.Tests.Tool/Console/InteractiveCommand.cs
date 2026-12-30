using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace CapriKit.Tests.Tool.Console;

internal class ToolSettings : CommandSettings
{
    [CommandOption("--content-input <PATH>", true)]
    public string ContentInput { get; init; } = string.Empty;

    [CommandOption("--content-output <PATH>", true)]
    public string ContentOutput { get; init; } = string.Empty;

    [CommandOption("--renderdoc", false)]
    public bool RenderDoc { get; init; }

    [CommandOption("--rebuild-assets", false)]
    public bool RebuildAssets { get; init; }
}

internal sealed class InteractiveCommand : Command<ToolSettings>
{
    public override int Execute(CommandContext context, ToolSettings settings, CancellationToken cancellationToken)
    {
        using var provider = Services.Build(settings, 1280, 1024);
        var gameLoop = provider.GetRequiredService<GameLoop>();
        var scene = provider.GetRequiredService<LoadingScene>();
        gameLoop.ChangeScene(scene);
        gameLoop.Run();

        return 0;
    }
}
