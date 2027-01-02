using CapriKit.Generators.Shared;
using System.Globalization;

namespace CapriKit.Units.Generator;

/// <summary>
/// Writes a quantity as a struct that wraps a float in the base unit, plus extension properties to create it from a float.
/// </summary>
internal static class QuantityWriter
{
    public const string Namespace = "CapriKit.Units";

    // valueProperties: the value property of every quantity, keyed by type name
    public static string Write(Quantity quantity, IReadOnlyList<Relation> relations, IReadOnlyDictionary<string, string> valueProperties)
    {
        var type = quantity.TypeName;
        var value = quantity.ValueProperty;

        var builder = new SourceCodeBuilder();
        builder.WriteNamespace(Namespace);
        builder.WriteBlankLine();

        var summary = $"{SourceCodeUtils.UpperCaseFirstLetter(quantity.Name)}, stored in {quantity.Plural}.";
        builder.WriteSummaryComment(quantity.Description is { } description ? $"{summary}\n{EscapeXml(description)}" : summary);
        builder.WriteLine($"public readonly record struct {type}(float {value})");
        builder.OpenBlock();
        builder.WriteLine($"public const string Quantity = {SourceCodeUtils.ToLiteral(quantity.Name)};");
        builder.WriteLine($"public const string Dimension = {SourceCodeUtils.ToLiteral(quantity.Dimension)};");
        builder.WriteLine($"public const string Unit = {SourceCodeUtils.ToLiteral(quantity.Unit)};");
        builder.WriteLine($"public const string Symbol = {SourceCodeUtils.ToLiteral(quantity.Symbol)};");

        if (quantity.Prefixes.Count + quantity.Customs.Count > 0)
        {
            builder.WriteBlankLine();
            foreach (var prefix in quantity.Prefixes)
            {
                builder.WriteLine($"public float {prefix.PropertyName} => {ScaleByPowerOfTen(value, -prefix.PowerOfTen)};");
            }

            foreach (var custom in quantity.Customs)
            {
                builder.WriteLine($"public float {custom.PropertyName} => {ToCustomUnit(value, custom)};");
            }
        }

        builder.WriteBlankLine();
        builder.WriteLine($"public static {type} operator +({type} value) => value;");
        builder.WriteLine($"public static {type} operator -({type} value) => new(-value.{value});");
        foreach (var op in new[] { "+", "-" })
        {
            builder.WriteLine($"public static {type} operator {op}({type} left, {type} right) => new(left.{value} {op} right.{value});");
        }

        builder.WriteLine($"public static {type} operator *({type} left, float right) => new(left.{value} * right);");
        builder.WriteLine($"public static {type} operator *(float left, {type} right) => new(left * right.{value});");
        builder.WriteLine($"public static {type} operator /({type} left, float right) => new(left.{value} / right);");
        builder.WriteLine($"public static float operator /({type} left, {type} right) => left.{value} / right.{value};");
        foreach (var op in new[] { "<", ">", "<=", ">=" })
        {
            builder.WriteLine($"public static bool operator {op}({type} left, {type} right) => left.{value} {op} right.{value};");
        }

        // An operator has to be declared in the type of one of its operands, these are declared in the left operand's type
        // unless that is a float
        var ownRelations = relations.Where(r => r.Left == type || (r.Left == Relation.Float && r.Right == type)).ToList();
        if (ownRelations.Count > 0)
        {
            builder.WriteBlankLine();
            foreach (var relation in ownRelations)
            {
                var expression = $"{Operand("left", relation.Left, valueProperties)} {relation.Operator} {Operand("right", relation.Right, valueProperties)}";
                var body = relation.Result == Relation.Float ? expression : $"new({expression})";
                builder.WriteLine($"public static {relation.Result} operator {relation.Operator}({relation.Left} left, {relation.Right} right) => {body};");
            }
        }

        builder.WriteBlankLine();
        builder.WriteLine($"public override string ToString() => $\"{{{value}}} {{Symbol}}\";");
        builder.CloseBlock();

        builder.WriteBlankLine();
        builder.WriteLine($"public static class {type}Extensions");
        builder.OpenBlock();
        builder.WriteLine("extension(float value)");
        builder.OpenBlock();

        var baseUnit = $"public {type} {value} => new(value);";
        foreach (var prefix in quantity.Prefixes.Where(p => p.PowerOfTen < 0))
        {
            builder.WriteLine($"public {type} {prefix.PropertyName} => new({ScaleByPowerOfTen("value", prefix.PowerOfTen)});");
        }

        builder.WriteLine(baseUnit);
        foreach (var prefix in quantity.Prefixes.Where(p => p.PowerOfTen > 0))
        {
            builder.WriteLine($"public {type} {prefix.PropertyName} => new({ScaleByPowerOfTen("value", prefix.PowerOfTen)});");
        }

        foreach (var custom in quantity.Customs)
        {
            builder.WriteLine($"public {type} {custom.PropertyName} => new({FromCustomUnit("value", custom)});");
        }

        return builder.Build();
    }

    // Positive powers of ten are exact in a float up to 10^10 and in a double up to 10^22, negative powers never are. So
    // values are multiplied or divided by a positive power of ten and never by its inverse. Powers that a float cannot
    // hold exactly are applied in double, so that the constant is not rounded to float.
    private static string ScaleByPowerOfTen(string value, int powerOfTen)
    {
        var op = powerOfTen > 0 ? '*' : '/';
        var magnitude = Math.Abs(powerOfTen);
        return magnitude <= 10
            ? $"{value} {op} 1e{magnitude}f"
            : $"(float)({value} {op} 1e{magnitude}d)";
    }

    // Integers up to 2^24 are exact in a float, other factors and offsets are applied in double so that they are not
    // rounded to float
    private static string FromCustomUnit(string value, CustomConversion custom)
    {
        if (custom.Offset != 0)
        {
            var scaled = custom.Factor == 1 ? value : $"{value} * {ToDouble(custom.Factor)}";
            return $"(float)({scaled} + {ToDouble(custom.Offset)})";
        }

        return IsExactInFloat(custom.Factor)
            ? $"{value} * {ToFloat(custom.Factor)}"
            : $"(float)({value} * {ToDouble(custom.Factor)})";
    }

    private static string ToCustomUnit(string value, CustomConversion custom)
    {
        if (custom.Offset != 0)
        {
            var shifted = $"({value} - {ToDouble(custom.Offset)})";
            return custom.Factor == 1 ? $"(float){shifted}" : $"(float)({shifted} / {ToDouble(custom.Factor)})";
        }

        return IsExactInFloat(custom.Factor)
            ? $"{value} / {ToFloat(custom.Factor)}"
            : $"(float)({value} / {ToDouble(custom.Factor)})";
    }

    private static bool IsExactInFloat(double factor) => factor <= 16777216 && factor == Math.Floor(factor);

    private static string ToFloat(double integer) => integer.ToString("F0", CultureInfo.InvariantCulture) + "f";

    private static string ToDouble(double value) => value.ToString("R", CultureInfo.InvariantCulture) + "d";

    private static string EscapeXml(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string Operand(string name, string type, IReadOnlyDictionary<string, string> valueProperties)
        => type == Relation.Float ? name : $"{name}.{valueProperties[type]}";

}
