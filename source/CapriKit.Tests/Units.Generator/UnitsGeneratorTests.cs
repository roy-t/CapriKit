using CapriKit.Tests.TestUtilities;
using CapriKit.Units.Generator;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace CapriKit.Tests.Units.Generator;

internal class UnitsGeneratorTests
{
    private const string DefinitionsPath = "C:/project/Quantities.toml";

    // The test harness requires at least one source file
    private static readonly (string fileName, SourceText content) EmptySource = ("Empty.cs", SourceText.From(string.Empty, Encoding.UTF8));

    [Test]
    public async Task Execute()
    {
        IEnumerable<(string fileName, SourceText content)> additionalFiles =
        [
            new(DefinitionsPath, SourceText.From(Definitions, Encoding.UTF8))
        ];

        IEnumerable<(string fileName, SourceText content)> generatedFiles =
        [
            new("Length.g.cs", SourceText.From(ExpectedLength, Encoding.UTF8)),
            new("Time.g.cs", SourceText.From(ExpectedTime, Encoding.UTF8)),
            new("Speed.g.cs", SourceText.From(ExpectedSpeed, Encoding.UTF8)),
        ];

        await Assert.That(GeneratorSubject.OfType<UnitsGenerator>())
            .WithSources(EmptySource)
            .WithAdditionalFiles(additionalFiles)
            .Generates(generatedFiles);
    }

    [Test]
    public async Task Execute_InvalidDefinition()
    {
        IEnumerable<(string fileName, SourceText content)> additionalFiles =
        [
            new(DefinitionsPath, SourceText.From("[speed]\ndefinition = 'length / time'", Encoding.UTF8))
        ];

        IEnumerable<DiagnosticResult> diagnostics =
        [
            DiagnosticResult.CompilerError("UG407").WithSpan(DefinitionsPath, 1, 1, 1, 1)
        ];

        await Assert.That(GeneratorSubject.OfType<UnitsGenerator>())
            .WithSources(EmptySource)
            .WithAdditionalFiles(additionalFiles)
            .Generates([], diagnostics);
    }

    private const string Definitions = """
        [length]
        dimension = 'L'
        unit = 'meter'
        symbol = 'm'
        description = 'Light travels 1 m in 1/299792458 s & 1 km in 1/299792.458 s.'

        [length.conversions]
        si_prefixes = ['kilo', 'kilo']

        [length.conversions.custom]
        foot = { plural = 'feet', symbol = 'ft', factor = 0.3048 }

        [time]
        dimension = 'T'
        unit = 'second'
        symbol = 's'

        [speed]
        definition = 'length / time'
        """;

    private const string ExpectedLength = """
        namespace CapriKit.Units;

        /// <summary>
        /// Length, stored in meters.
        /// Light travels 1 m in 1/299792458 s &amp; 1 km in 1/299792.458 s.
        /// </summary>
        public readonly record struct Length(float Meters)
        {
            public const string Quantity = "length";
            public const string Dimension = "L";
            public const string Unit = "meter";
            public const string Symbol = "m";

            public float Kilometers => Meters / 1e3f;
            public float Feet => (float)(Meters / 0.3048d);

            public static Length operator +(Length value) => value;
            public static Length operator -(Length value) => new(-value.Meters);
            public static Length operator +(Length left, Length right) => new(left.Meters + right.Meters);
            public static Length operator -(Length left, Length right) => new(left.Meters - right.Meters);
            public static Length operator *(Length left, float right) => new(left.Meters * right);
            public static Length operator *(float left, Length right) => new(left * right.Meters);
            public static Length operator /(Length left, float right) => new(left.Meters / right);
            public static float operator /(Length left, Length right) => left.Meters / right.Meters;
            public static bool operator <(Length left, Length right) => left.Meters < right.Meters;
            public static bool operator >(Length left, Length right) => left.Meters > right.Meters;
            public static bool operator <=(Length left, Length right) => left.Meters <= right.Meters;
            public static bool operator >=(Length left, Length right) => left.Meters >= right.Meters;

            public static Speed operator /(Length left, Time right) => new(left.Meters / right.Seconds);
            public static Time operator /(Length left, Speed right) => new(left.Meters / right.MetersPerSecond);

            public override string ToString() => $"{Meters} {Symbol}";
        }

        public static class LengthExtensions
        {
            extension(float value)
            {
                public Length Meters => new(value);
                public Length Kilometers => new(value * 1e3f);
                public Length Feet => new((float)(value * 0.3048d));
            }
        }

        """;

    private const string ExpectedTime = """
        namespace CapriKit.Units;

        /// <summary>
        /// Time, stored in seconds.
        /// </summary>
        public readonly record struct Time(float Seconds)
        {
            public const string Quantity = "time";
            public const string Dimension = "T";
            public const string Unit = "second";
            public const string Symbol = "s";

            public static Time operator +(Time value) => value;
            public static Time operator -(Time value) => new(-value.Seconds);
            public static Time operator +(Time left, Time right) => new(left.Seconds + right.Seconds);
            public static Time operator -(Time left, Time right) => new(left.Seconds - right.Seconds);
            public static Time operator *(Time left, float right) => new(left.Seconds * right);
            public static Time operator *(float left, Time right) => new(left * right.Seconds);
            public static Time operator /(Time left, float right) => new(left.Seconds / right);
            public static float operator /(Time left, Time right) => left.Seconds / right.Seconds;
            public static bool operator <(Time left, Time right) => left.Seconds < right.Seconds;
            public static bool operator >(Time left, Time right) => left.Seconds > right.Seconds;
            public static bool operator <=(Time left, Time right) => left.Seconds <= right.Seconds;
            public static bool operator >=(Time left, Time right) => left.Seconds >= right.Seconds;

            public static Length operator *(Time left, Speed right) => new(left.Seconds * right.MetersPerSecond);

            public override string ToString() => $"{Seconds} {Symbol}";
        }

        public static class TimeExtensions
        {
            extension(float value)
            {
                public Time Seconds => new(value);
            }
        }

        """;

    private const string ExpectedSpeed = """
        namespace CapriKit.Units;

        /// <summary>
        /// Speed, stored in meters per second.
        /// </summary>
        public readonly record struct Speed(float MetersPerSecond)
        {
            public const string Quantity = "speed";
            public const string Dimension = "L/T";
            public const string Unit = "meter per second";
            public const string Symbol = "m/s";

            public static Speed operator +(Speed value) => value;
            public static Speed operator -(Speed value) => new(-value.MetersPerSecond);
            public static Speed operator +(Speed left, Speed right) => new(left.MetersPerSecond + right.MetersPerSecond);
            public static Speed operator -(Speed left, Speed right) => new(left.MetersPerSecond - right.MetersPerSecond);
            public static Speed operator *(Speed left, float right) => new(left.MetersPerSecond * right);
            public static Speed operator *(float left, Speed right) => new(left * right.MetersPerSecond);
            public static Speed operator /(Speed left, float right) => new(left.MetersPerSecond / right);
            public static float operator /(Speed left, Speed right) => left.MetersPerSecond / right.MetersPerSecond;
            public static bool operator <(Speed left, Speed right) => left.MetersPerSecond < right.MetersPerSecond;
            public static bool operator >(Speed left, Speed right) => left.MetersPerSecond > right.MetersPerSecond;
            public static bool operator <=(Speed left, Speed right) => left.MetersPerSecond <= right.MetersPerSecond;
            public static bool operator >=(Speed left, Speed right) => left.MetersPerSecond >= right.MetersPerSecond;

            public static Length operator *(Speed left, Time right) => new(left.MetersPerSecond * right.Seconds);

            public override string ToString() => $"{MetersPerSecond} {Symbol}";
        }

        public static class SpeedExtensions
        {
            extension(float value)
            {
                public Speed MetersPerSecond => new(value);
            }
        }

        """;
}
