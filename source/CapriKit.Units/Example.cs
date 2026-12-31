using System.Numerics;

namespace CapriKit.Units;
// Quantities
public readonly record struct Length(Meters Value)
    : IDivisionOperators<Length, Time, Velocity>
{
    public const string Name = nameof(Length);
    public const string Symbol = "L";
    public const string Unit = nameof(Meters);

    public static Velocity operator /(Length left, Time right) => new(left, right);

    public override string ToString() => Value.ToString();
}

public readonly record struct Time(Seconds Value)
{
    public const string Name = nameof(Time);
    public const string Symbol = "T";
    public const string Unit = nameof(Seconds);
}

// Units
public readonly record struct Meters(float Value)
{
    public const string Name = nameof(Meters);
    public const string Symbol = "m";

    public override string ToString() => $"{Value} {Symbol}";
}

public readonly record struct Seconds(float Value)
{
    public const string Name = nameof(Seconds);
    public const string Symbol = "s";

    public override string ToString() => $"{Value} {Symbol}";
}

// Derived Units
public readonly record struct Velocity(Length Length, Time Time)
{
    public const string Name = nameof(Velocity);
    public const string Symbol = "v";
    public const string Equation = $"{nameof(Meters)}/{nameof(Seconds)}";

    public override string ToString() => $"{Length}/{Time}";
}

// Extensions
public static class FloatExtensions
{
    extension(float value)
    {
        public Meters Meters => new(value);
        public Seconds Seconds => new(value);
    }
}
