using CapriKit.Generators.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using Tomlyn;

namespace CapriKit.Units.Generator;

[Generator]
internal sealed class UnitsGenerator : IIncrementalGenerator
{
    public const string DefinitionsFile = "Quantities.toml";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Where(static file => Path.GetFileName(file.Path).Equals(DefinitionsFile, StringComparison.OrdinalIgnoreCase))
            .Select(static (file, cancellationToken) => (file.Path, Text: file.GetText(cancellationToken)?.ToString()))
            .Collect();

        context.RegisterSourceOutput(files, static (context, files) =>
        {
            if (files.Length != 1 || files[0].Text is not { } text)
            {
                Reporters.ReportFailure(context, "UG404", $"Missing {DefinitionsFile}",
                    $"Add exactly one {DefinitionsFile} to the project: `<ItemGroup><AdditionalFiles Include=\"{DefinitionsFile}\"/></ItemGroup>`");
                return;
            }

            var path = files[0].Path;
            Dictionary<string, QuantityDefinition> definitions;
            try
            {
                definitions = QuantitiesParser.Parse(text, path);
            }
            catch (TomlException exception)
            {
                Reporters.ReportFailure(context, "UG406", $"Malformed {DefinitionsFile}", exception.Message, path);
                return;
            }

            // Nothing is generated when a quantity is invalid, because other quantities might depend on it
            var result = QuantityResolver.Resolve(definitions);
            if (result.Errors.Count > 0)
            {
                foreach (var error in result.Errors)
                {
                    Reporters.ReportFailure(context, "UG407", "Invalid quantity", error, path);
                }

                return;
            }

            var valueProperties = result.Quantities.ToDictionary(q => q.TypeName, q => q.ValueProperty);
            foreach (var quantity in result.Quantities)
            {
                var source = QuantityWriter.Write(quantity, result.Relations, valueProperties);
                context.AddSource($"{quantity.TypeName}.g.cs", SourceText.From(source, Encoding.UTF8));
            }
        });
    }
}
