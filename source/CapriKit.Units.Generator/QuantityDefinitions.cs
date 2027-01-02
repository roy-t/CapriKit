namespace CapriKit.Units.Generator;

// Tomlyn maps TOML keys to these properties by converting the property names to snake_case, for example
// SiPrefixes <-> si_prefixes. Keys without a matching property are reported as an error.

/// <summary>
/// A table like [length] or [speed]. Base quantities set <see cref="Dimension"/>, <see cref="Unit"/> and <see cref="Symbol"/>.
/// Derived quantities set <see cref="Definition"/> and may override the unit, plural and symbol that are derived from it.
/// </summary>
internal sealed class QuantityDefinition
{
    public string? Dimension { get; set; }
    public string? Definition { get; set; }
    public string? Unit { get; set; }
    public string? Plural { get; set; }
    public string? Symbol { get; set; }

    /// <summary>
    /// Optional text for the summary of the generated struct, for example how the SI defines the unit.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Whether the definition of a derived quantity generates operators. Turn it off for a quantity with the same
    /// definition as another quantity, for example becquerel and hertz, because both would claim the same operators.
    /// </summary>
    public bool Relations { get; set; } = true;

    public ConversionsDefinition? Conversions { get; set; }
}

/// <summary>
/// A table like [length.conversions].
/// </summary>
internal sealed class ConversionsDefinition
{
    /// <summary>
    /// The smallest and the largest SI prefix to generate, both included. For example: ['nano', 'giga'].
    /// </summary>
    public List<string>? SiPrefixes { get; set; }

    /// <summary>
    /// Units that are not an SI prefix of the base unit, keyed by their singular name. For example: foot.
    /// </summary>
    public Dictionary<string, CustomUnitDefinition>? Custom { get; set; }
}

/// <summary>
/// An entry like foot = { plural = 'feet', symbol = 'ft', factor = 0.3048 }.
/// </summary>
internal sealed class CustomUnitDefinition
{
    public string? Plural { get; set; }
    public string? Symbol { get; set; }

    /// <summary>
    /// The number of base units in one of these units.
    /// </summary>
    public double Factor { get; set; }

    /// <summary>
    /// Added after applying the factor, for units whose zero is not the base unit's zero: kelvin = celsius * 1 + 273.15.
    /// </summary>
    public double Offset { get; set; }
}
