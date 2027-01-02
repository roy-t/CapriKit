using CapriKit.Units.Generator;

namespace CapriKit.Tests.Units.Generator;

internal class QuantityResolverTests
{
    [Test]
    public async Task Resolve()
    {
        var definitions = QuantitiesParser.Parse("""
            [length]
            dimension = 'L'
            unit = 'meter'
            symbol = 'm'

            [time]
            dimension = 'T'
            unit = 'second'
            symbol = 's'

            [area]
            definition = 'length * length'

            [area.conversions]
            si_prefixes = ['kilo', 'kilo']

            [speed]
            definition = 'length / time'

            [acceleration]
            definition = 'speed / time'

            [acceleration.conversions]
            si_prefixes = ['kilo', 'kilo']
            """, "Quantities.toml");

        var result = QuantityResolver.Resolve(definitions);

        await Assert.That(result.Errors).IsEmpty();

        // A prefix applies to the unit before it is squared: 1 km² = 10^6 m²
        var area = result.Quantities.Single(q => q.TypeName == "Area");
        await Assert.That(area.Prefixes.Single()).IsEqualTo(new PrefixConversion("SquareKilometers", 6));

        var acceleration = result.Quantities.Single(q => q.TypeName == "Acceleration");
        await Assert.That(acceleration.Dimension).IsEqualTo("L/T²");
        await Assert.That(acceleration.Unit).IsEqualTo("meter per second squared");
        await Assert.That(acceleration.Symbol).IsEqualTo("m/s²");
        await Assert.That(acceleration.ValueProperty).IsEqualTo("MetersPerSecondSquared");
        await Assert.That(acceleration.Prefixes.Single()).IsEqualTo(new PrefixConversion("KilometersPerSecondSquared", 3));

        await Assert.That(result.Relations).Contains(new Relation("Speed", '/', "Time", "Acceleration"));
        await Assert.That(result.Relations).Contains(new Relation("Acceleration", '*', "Time", "Speed"));
    }

    [Test]
    public async Task Resolve_Reciprocal()
    {
        var definitions = QuantitiesParser.Parse("""
            [length]
            dimension = 'L'
            unit = 'meter'
            symbol = 'm'

            [wavenumber]
            definition = '1 / length'

            [wavenumber.conversions]
            si_prefixes = ['centi', 'centi']
            """, "Quantities.toml");

        var result = QuantityResolver.Resolve(definitions);

        var wavenumber = result.Quantities.Single(q => q.TypeName == "Wavenumber");
        await Assert.That(wavenumber.Dimension).IsEqualTo("1/L");
        await Assert.That(wavenumber.Unit).IsEqualTo("reciprocal meter");
        await Assert.That(wavenumber.Symbol).IsEqualTo("1/m");

        // One reciprocal centimeter is 100 reciprocal meters
        await Assert.That(wavenumber.Prefixes.Single()).IsEqualTo(new PrefixConversion("ReciprocalCentimeters", 2));
        await Assert.That(result.Relations).Contains(new Relation(Relation.Float, '/', "Length", "Wavenumber"));
        await Assert.That(result.Relations).Contains(new Relation("Wavenumber", '*', "Length", Relation.Float));
    }

    [Test]
    public async Task Resolve_WithoutRelations()
    {
        var definitions = QuantitiesParser.Parse("""
            [time]
            dimension = 'T'
            unit = 'second'
            symbol = 's'

            [frequency]
            definition = '1 / time'
            unit = 'hertz'
            plural = 'hertz'

            [radioactivity]
            definition = '1 / time'
            unit = 'becquerel'
            relations = false
            """, "Quantities.toml");

        var result = QuantityResolver.Resolve(definitions);

        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Relations.Any(r => r.Result == "Radioactivity" || r.Left == "Radioactivity")).IsFalse();
    }

    [Test]
    public async Task Resolve_UndefinedQuantity()
    {
        var definitions = QuantitiesParser.Parse("""
            [speed]
            definition = 'length / time'
            """, "Quantities.toml");

        var result = QuantityResolver.Resolve(definitions);

        await Assert.That(result.Errors.Single()).IsEqualTo("[speed] the definition 'length / time' uses a quantity that is not defined above 'speed'");
    }
}
