using Tomlyn;

namespace CapriKit.Units.Generator;

internal static class QuantitiesParser
{
    /// <summary>
    /// Parses the contents of a Quantities.toml file into its quantities, keyed by their table name. For example: length.
    /// Throws a <see cref="TomlException"/> with the line and column of the error when the text is not valid TOML or
    /// contains a key that is not part of the definitions.
    /// </summary>
    public static Dictionary<string, QuantityDefinition> Parse(string text, string sourcePath)
    {
        return Toml.ToModel<Dictionary<string, QuantityDefinition>>(text, sourcePath);
    }
}
