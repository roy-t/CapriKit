namespace CapriKit.Units.Generator;

/// <summary>
/// A quantity with everything that was derived from its definition, ready to be written as a struct.
/// </summary>
internal sealed record Quantity(
    string TypeName,
    string Name,
    string Dimension,
    string Unit,
    string Plural,
    string Symbol,
    string ValueProperty,
    string? Description,
    IReadOnlyList<PrefixConversion> Prefixes,
    IReadOnlyList<CustomConversion> Customs);

/// <summary>
/// A unit with an SI prefix, one of these units is 10^PowerOfTen base units. Sorted from the smallest to the largest unit.
/// </summary>
internal sealed record PrefixConversion(string PropertyName, int PowerOfTen);

/// <summary>
/// A custom unit, a value in this unit is value * Factor + Offset base units.
/// </summary>
internal sealed record CustomConversion(string PropertyName, double Factor, double Offset);

/// <summary>
/// An operator Left Operator Right = Result between quantities, identified by their type names or <see cref="Float"/>.
/// </summary>
internal sealed record Relation(string Left, char Operator, string Right, string Result)
{
    /// <summary>
    /// A plain float, for example in 1 / time = frequency.
    /// </summary>
    public const string Float = "float";
}
