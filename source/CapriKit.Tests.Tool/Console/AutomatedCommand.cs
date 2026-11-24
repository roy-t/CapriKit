using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace CapriKit.Tests.Tool.Console;

internal sealed class AutomatedSettings : ToolSettings
{
    [CommandArgument(0, "<TEST_CLASS>")]
    public string TestClass { get; init; } = string.Empty;
}

internal sealed class AutomatedCommand : Command<AutomatedSettings>
{
    public override int Execute(CommandContext context, AutomatedSettings settings, CancellationToken cancellationToken)
    {
        using var provider = Services.Build(settings);
        var testDriver = provider.GetRequiredService<Robot>();
        testDriver.Run(settings);
        return 0;
    }
}
