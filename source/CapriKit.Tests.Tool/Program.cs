using CapriKit.Tests.Tool.Console;
using Spectre.Console.Cli;

namespace CapriKit.Tests.Tool;

internal sealed class Program
{
    public static int Main(string[] args)
    {
        var app = new CommandApp();
        app.SetDefaultCommand<InteractiveCommand>();
        app.Configure(c =>
        {
            c.SetApplicationName($"{Path.GetFileName(Environment.ProcessPath) ?? "tool.exe"}");
            c.AddCommand<AutomatedCommand>("robot")
                .WithDescription("Automated test runs for analyzing output differences in a script or steering by an AI agent.");
        });
        return app.Run(args);
    }
}
