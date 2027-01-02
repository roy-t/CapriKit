using CapriKit.Units;

namespace CapriKit.Tests.Units;

// Tests the quantities that CapriKit.Units.Generator generates from Quantities.toml
internal class LengthTests
{
    [Test]
    public async Task Conversions()
    {
        var length = 2.5f.Kilometers;

        await Assert.That(length.Meters).IsEqualTo(2500f);
        await Assert.That(length.Centimeters).IsEqualTo(250000f);
        await Assert.That(1f.Miles.Meters).IsEqualTo(1609.344f);
        await Assert.That(new Length(0.3048f).Feet).IsEqualTo(1f);
    }

    [Test]
    public async Task DerivedQuantities()
    {
        var length = 10f.Meters;
        var time = 2f.Seconds;

        await Assert.That(length / time).IsEqualTo(5f.MetersPerSecond);
        await Assert.That(length * length).IsEqualTo(100f.SquareMeters);
        await Assert.That((length / time) * time).IsEqualTo(length);
    }
}
