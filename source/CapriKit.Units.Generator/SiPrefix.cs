namespace CapriKit.Units.Generator;

/// <summary>
/// An SI prefix, one of these prefixed units is 10^Exponent units.
/// </summary>
internal sealed record SiPrefix(string Name, int Exponent)
{
    // US spelling (deka) to match the US spelling of the unit names (meter)
    public static readonly IReadOnlyList<SiPrefix> All =
    [
        new("quecto", -30), new("ronto", -27), new("yocto", -24), new("zepto", -21), new("atto", -18), new("femto", -15),
        new("pico", -12), new("nano", -9), new("micro", -6), new("milli", -3), new("centi", -2), new("deci", -1),
        new("deka", 1), new("hecto", 2), new("kilo", 3), new("mega", 6), new("giga", 9), new("tera", 12),
        new("peta", 15), new("exa", 18), new("zetta", 21), new("yotta", 24), new("ronna", 27), new("quetta", 30),
    ];

    public static SiPrefix? Find(string name) => All.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
