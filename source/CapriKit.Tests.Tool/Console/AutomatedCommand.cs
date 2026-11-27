using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace CapriKit.Tests.Tool.Console;

internal sealed class AutomatedSettings : ToolSettings
{
    [CommandArgument(0, "<TEST_CLASS>")]
    [Description("Simple name of the test class to run, for example ShaderTest")]
    public string TestClass { get; init; } = string.Empty;

    [CommandOption("--warmup <DURATION>")]
    [Description("Warmup time before measurements start, format hh:mm:ss[[.fffffff]]")] // [[ ]] escapes Spectre markup
    [DefaultValue(typeof(TimeSpan), "00:00:05")]
    public TimeSpan WarmUp { get; init; }

    [CommandOption("--results-directory <PATH>")]
    [Description("Directory that receives the measurement data (JSON) and screenshots.")]
    [DefaultValue("AutomatedTestResults")]
    public string ResultsDirectory { get; init; } = string.Empty;
}

internal sealed class AutomatedCommand : Command<AutomatedSettings>
{
    public override int Execute(CommandContext context, AutomatedSettings settings, CancellationToken cancellationToken)
    {
        using var provider = Services.Build(settings, 1024, 1024);
        var testDriver = provider.GetRequiredService<Robot>();
        testDriver.Run(settings);
        return 0;
    }
}
