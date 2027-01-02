using CapriKit.Units.Generator;

namespace CapriKit.Tests.Units.Generator;

internal class QuantitiesParserTests
{
    [Test]
    public async Task Parse()
    {
        var text = """
            [time]
            dimension = 'T'
            unit = 'second'
            symbol = 's'

            [time.conversions]
            si_prefixes = ['nano', 'milli']

            [time.conversions.custom]
            hour = { symbol = 'h', factor = 3600 }
            fortnight = { plural = 'fortnights', symbol = 'fn', factor = 1209600.0 }

            [speed]
            definition = 'length / time'
            """;

        var quantities = QuantitiesParser.Parse(text, "Quantities.toml");

        var time = quantities["time"];
        await Assert.That(time.Dimension).IsEqualTo("T");
        await Assert.That(time.Unit).IsEqualTo("second");
        await Assert.That(time.Plural).IsNull();
        await Assert.That(time.Symbol).IsEqualTo("s");
        await Assert.That(time.Conversions!.SiPrefixes!).IsEquivalentTo(["nano", "milli"]);

        // TOML distinguishes integers from floats, both have to map to the factor
        var hour = time.Conversions.Custom!["hour"];
        await Assert.That(hour.Plural).IsNull();
        await Assert.That(hour.Symbol).IsEqualTo("h");
        await Assert.That(hour.Factor).IsEqualTo(3600.0);
        await Assert.That(time.Conversions.Custom["fortnight"].Factor).IsEqualTo(1209600.0);

        var speed = quantities["speed"];
        await Assert.That(speed.Definition).IsEqualTo("length / time");
        await Assert.That(speed.Conversions).IsNull();
    }

    [Test]
    public async Task Parse_UnknownKey()
    {
        var text = """
            [length]
            dimensoin = 'L'
            """;

        await Assert.That(() => QuantitiesParser.Parse(text, "Quantities.toml")).Throws<Tomlyn.TomlException>();
    }
}
