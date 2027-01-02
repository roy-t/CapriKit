using System.Text;
using System.Text.RegularExpressions;

namespace CapriKit.Units.Generator;

internal sealed record ResolveResult(IReadOnlyList<Quantity> Quantities, IReadOnlyList<Relation> Relations, IReadOnlyList<string> Errors);

/// <summary>
/// Derives the dimension, unit names, conversions and operators of each quantity from the definitions in Quantities.toml.
/// </summary>
internal sealed class QuantityResolver
{
    private sealed record BaseQuantity(string Dimension, string Unit, string Plural, string Symbol);

    private const string LengthDimension = "L";
    private static readonly Regex DefinitionPattern = new(@"^\s*(\w+)\s*([*/])\s*(\w+)\s*$");

    private readonly List<BaseQuantity> bases = [];
    private readonly Dictionary<string, (string TypeName, Dimension Dimension)> resolved = [];
    private readonly List<Quantity> quantities = [];
    private readonly List<Relation> relations = [];
    private readonly HashSet<string> extensionNames = [];
    private readonly List<string> errors = [];

    /// <summary>
    /// Resolves the quantities in the order they are defined, a derived quantity can only use quantities defined above it.
    /// </summary>
    public static ResolveResult Resolve(IReadOnlyDictionary<string, QuantityDefinition> definitions)
    {
        var resolver = new QuantityResolver();
        foreach (var pair in definitions)
        {
            resolver.Add(pair.Key, pair.Value);
        }

        return new ResolveResult(resolver.quantities, resolver.relations, resolver.errors);
    }

    private void Add(string key, QuantityDefinition definition)
    {
        var typeName = ToPascalCase(key);
        var dimension = definition.Definition is { } equation
            ? AddDerived(key, typeName, equation, definition)
            : AddBase(key, definition);

        if (dimension is null)
        {
            return;
        }

        string unit, plural;
        Func<SiPrefix, (string Plural, int PowerOfTen)> prefixed;
        if (definition.Unit is { } explicitUnit)
        {
            unit = explicitUnit;
            plural = definition.Plural ?? explicitUnit + "s";
            prefixed = prefix => (prefix.Name + plural, prefix.Exponent);
        }
        else if (CanCompose(dimension))
        {
            unit = Compose(dimension, null, plural: false);
            plural = definition.Plural ?? Compose(dimension, null, plural: true);
            // The prefix applies to the first unit, so it is raised to that unit's power: 1 km² = (10^3)^2 m².
            // In a reciprocal unit that power is negative: 1 reciprocal centimeter = 10^2 reciprocal meters.
            var power = dimension.Numerator.Count > 0 ? dimension.Numerator[0].Exponent : -dimension.Denominator[0].Exponent;
            prefixed = prefix => (Compose(dimension, prefix, plural: true), prefix.Exponent * power);
        }
        else
        {
            Error(key, "cannot derive a unit name from the definition, add a 'unit'");
            return;
        }

        var valueProperty = ToPascalCase(plural);

        var prefixes = new List<PrefixConversion>();
        foreach (var prefix in GetPrefixRange(key, definition.Conversions?.SiPrefixes))
        {
            var (prefixedPlural, powerOfTen) = prefixed(prefix);
            prefixes.Add(new PrefixConversion(ToPascalCase(prefixedPlural), powerOfTen));
        }

        var customs = new List<CustomConversion>();
        foreach (var pair in definition.Conversions?.Custom ?? Enumerable.Empty<KeyValuePair<string, CustomUnitDefinition>>())
        {
            if (pair.Value.Factor <= 0)
            {
                Error(key, $"the factor of '{pair.Key}' must be larger than zero");
                continue;
            }

            customs.Add(new CustomConversion(ToPascalCase(pair.Value.Plural ?? pair.Key + "s"), pair.Value.Factor, pair.Value.Offset));
        }

        // Every unit becomes both a property of the quantity and an extension property of float
        var propertyNames = new HashSet<string> { valueProperty };
        foreach (var name in prefixes.Select(p => p.PropertyName).Concat(customs.Select(c => c.PropertyName)))
        {
            if (!propertyNames.Add(name))
            {
                Error(key, $"the unit '{name}' is defined more than once");
            }
        }

        foreach (var name in propertyNames)
        {
            if (!extensionNames.Add(name))
            {
                Error(key, $"another quantity already has a unit called '{name}'");
            }
        }

        var symbol = definition.Symbol ?? dimension.Format(i => bases[i].Symbol);
        var dimensionText = dimension.Format(i => bases[i].Dimension);

        resolved[key] = (typeName, dimension);
        quantities.Add(new Quantity(typeName, key.Replace('_', ' '), dimensionText, unit, plural, symbol, valueProperty, definition.Description, prefixes, customs));
    }

    private Dimension? AddBase(string key, QuantityDefinition definition)
    {
        if (definition.Dimension is null || definition.Unit is null || definition.Symbol is null)
        {
            Error(key, "a base quantity needs a 'dimension', a 'unit' and a 'symbol', a derived quantity needs a 'definition'");
            return null;
        }

        if (bases.Any(b => b.Dimension == definition.Dimension))
        {
            Error(key, $"another base quantity already has the dimension '{definition.Dimension}'");
            return null;
        }

        bases.Add(new BaseQuantity(definition.Dimension, definition.Unit, definition.Plural ?? definition.Unit + "s", definition.Symbol));
        return Dimension.Base(bases.Count - 1);
    }

    private Dimension? AddDerived(string key, string typeName, string equation, QuantityDefinition definition)
    {
        if (definition.Dimension is not null)
        {
            Error(key, "the dimension of a derived quantity follows from its 'definition', remove the 'dimension'");
            return null;
        }

        var match = DefinitionPattern.Match(equation);
        if (!match.Success)
        {
            Error(key, $"the definition '{equation}' is not of the form 'a * b', 'a / b' or '1 / b'");
            return null;
        }

        var op = match.Groups[2].Value[0];
        (string TypeName, Dimension Dimension) left = (Relation.Float, Dimension.None);
        var isReciprocal = match.Groups[1].Value == "1" && op == '/';
        if ((!isReciprocal && !resolved.TryGetValue(match.Groups[1].Value, out left)) || !resolved.TryGetValue(match.Groups[3].Value, out var right))
        {
            Error(key, $"the definition '{equation}' uses a quantity that is not defined above '{key}'");
            return null;
        }

        var dimension = op == '*' ? left.Dimension.Multiply(right.Dimension) : left.Dimension.Divide(right.Dimension);
        if (dimension.IsDimensionless)
        {
            Error(key, $"the definition '{equation}' has no dimension, use a float instead");
            return null;
        }

        if (definition.Relations)
        {
            AddRelations(left.TypeName, op, right.TypeName, typeName);
        }

        return dimension;
    }

    // c = a * b also gives b * a = c, c / a = b and c / b = a.
    // c = a / b also gives a / c = b, c * b = a and b * c = a. For c = 1 / b, a is a float.
    private void AddRelations(string a, char op, string b, string c)
    {
        if (op == '*')
        {
            AddRelation(new Relation(a, '*', b, c));
            AddRelation(new Relation(b, '*', a, c));
            AddRelation(new Relation(c, '/', a, b));
            AddRelation(new Relation(c, '/', b, a));
        }
        else
        {
            AddRelation(new Relation(a, '/', b, c));
            AddRelation(new Relation(a, '/', c, b));
            AddRelation(new Relation(c, '*', b, a));
            AddRelation(new Relation(b, '*', c, a));
        }
    }

    private void AddRelation(Relation relation)
    {
        var existing = relations.FirstOrDefault(r => r.Left == relation.Left && r.Operator == relation.Operator && r.Right == relation.Right);
        if (existing is null)
        {
            relations.Add(relation);
        }
        else if (existing.Result != relation.Result)
        {
            errors.Add($"{relation.Left} {relation.Operator} {relation.Right} is both {existing.Result} and {relation.Result}");
        }
    }

    private IEnumerable<SiPrefix> GetPrefixRange(string key, List<string>? range)
    {
        if (range is null)
        {
            return [];
        }

        if (range.Count != 2 || SiPrefix.Find(range[0]) is not { } smallest || SiPrefix.Find(range[1]) is not { } largest || smallest.Exponent > largest.Exponent)
        {
            Error(key, "'si_prefixes' must name the smallest and the largest SI prefix, for example ['nano', 'giga']");
            return [];
        }

        return SiPrefix.All.Where(p => p.Exponent >= smallest.Exponent && p.Exponent <= largest.Exponent);
    }

    private static bool CanCompose(Dimension dimension)
        => dimension.Numerator.Concat(dimension.Denominator).All(t => t.Exponent <= 3);

    // Names a unit after the base units of its dimension, for example: meter per second, square meter, reciprocal meter.
    // Only the last unit before 'per' is plural (meters per second) and only the first unit gets the prefix.
    private string Compose(Dimension dimension, SiPrefix? prefix, bool plural)
    {
        var numerator = dimension.Numerator;
        var denominator = dimension.Denominator;
        if (numerator.Count == 0)
        {
            return "reciprocal " + string.Join(" ", Terms(denominator, prefix, plural));
        }

        var words = Terms(numerator, prefix, plural).ToList();
        if (denominator.Count > 0)
        {
            words.Add("per " + string.Join(" ", Terms(denominator, null, plural: false)));
        }

        return string.Join(" ", words);
    }

    private IEnumerable<string> Terms(IReadOnlyList<(int Index, int Exponent)> terms, SiPrefix? prefix, bool plural)
    {
        for (var i = 0; i < terms.Count; i++)
        {
            var (index, exponent) = terms[i];
            var unit = plural && i == terms.Count - 1 ? bases[index].Plural : bases[index].Unit;
            if (i == 0 && prefix is not null)
            {
                unit = prefix.Name + unit;
            }

            yield return Power(unit, exponent, bases[index].Dimension == LengthDimension);
        }
    }

    // SI places squared and cubed after the unit name, except for area and volume: meter per second squared, cubic meter
    private static string Power(string unit, int exponent, bool isLength) => (exponent, isLength) switch
    {
        (2, true) => $"square {unit}",
        (3, true) => $"cubic {unit}",
        (2, false) => $"{unit} squared",
        (3, false) => $"{unit} cubed",
        _ => unit,
    };

    private static string ToPascalCase(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var word in text.Split([' ', '_', '-'], StringSplitOptions.RemoveEmptyEntries))
        {
            var letters = new string([.. word.Where(char.IsLetterOrDigit)]);
            if (letters.Length > 0)
            {
                builder.Append(char.ToUpperInvariant(letters[0])).Append(letters, 1, letters.Length - 1);
            }
        }

        return builder.ToString();
    }

    private void Error(string key, string message) => errors.Add($"[{key}] {message}");
}
