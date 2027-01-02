namespace CapriKit.Units.Generator;

/// <summary>
/// The exponents of the base quantities that make up a quantity, for example speed is length¹ time⁻¹.
/// Base quantities are identified by the order in which they are defined, names and symbols list them in that order.
/// </summary>
internal sealed class Dimension
{
    private readonly SortedDictionary<int, int> exponents;

    private Dimension(SortedDictionary<int, int> exponents)
    {
        this.exponents = exponents;
    }

    public static readonly Dimension None = new(new SortedDictionary<int, int>());

    public static Dimension Base(int index) => new(new SortedDictionary<int, int> { [index] = 1 });

    public bool IsDimensionless => exponents.Count == 0;

    /// <summary>
    /// The base quantities with a positive exponent.
    /// </summary>
    public IReadOnlyList<(int Index, int Exponent)> Numerator =>
        [.. exponents.Where(p => p.Value > 0).Select(p => (p.Key, p.Value))];

    /// <summary>
    /// The base quantities with a negative exponent, with the exponent made positive.
    /// </summary>
    public IReadOnlyList<(int Index, int Exponent)> Denominator =>
        [.. exponents.Where(p => p.Value < 0).Select(p => (p.Key, -p.Value))];

    public Dimension Multiply(Dimension other) => Combine(other, 1);

    public Dimension Divide(Dimension other) => Combine(other, -1);

    /// <summary>
    /// Formats the dimension as a division, for example L/T² or kg·m/s², using the given symbol for each base quantity.
    /// </summary>
    public string Format(Func<int, string> symbolOf)
    {
        string Term((int Index, int Exponent) term) => symbolOf(term.Index) + Superscript(term.Exponent);

        var numerator = string.Join("·", Numerator.Select(Term));
        var denominator = Denominator.Select(Term).ToList();
        if (denominator.Count == 0)
        {
            return numerator;
        }

        var divisor = denominator.Count == 1 ? denominator[0] : $"({string.Join("·", denominator)})";
        return $"{(numerator.Length == 0 ? "1" : numerator)}/{divisor}";
    }

    private Dimension Combine(Dimension other, int sign)
    {
        var result = new SortedDictionary<int, int>(exponents);
        foreach (var pair in other.exponents)
        {
            result.TryGetValue(pair.Key, out var exponent);
            exponent += sign * pair.Value;
            if (exponent == 0)
            {
                result.Remove(pair.Key);
            }
            else
            {
                result[pair.Key] = exponent;
            }
        }

        return new Dimension(result);
    }

    private static string Superscript(int exponent)
    {
        const string digits = "⁰¹²³⁴⁵⁶⁷⁸⁹";
        return exponent == 1 ? string.Empty : string.Concat(exponent.ToString().Select(c => digits[c - '0']));
    }
}
