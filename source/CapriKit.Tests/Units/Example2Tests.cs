using CapriKit.Units.Example2;

namespace CapriKit.Tests.Units;

internal class Example2Tests
{
    [Test]
    public async Task Conversions()
    {
        var centimeters = 5f.Centimeters;
        var kilometers = 2.5f.Kilometers;
        var length = new Length(1.5f);

        await Assert.That(centimeters.Meters).IsEqualTo(0.05f);
        await Assert.That(kilometers.Meters).IsEqualTo(2500f);
        await Assert.That(length.Millimeters).IsEqualTo(1500f);
        await Assert.That(length.Gigameters).IsEqualTo(1.5e-9f);
    }

    [Test]
    public async Task BasicOperators()
    {
        var a = 3f.Meters;
        var b = 1f.Meters;

        await Assert.That(a + b).IsEqualTo(4f.Meters);
        await Assert.That(a - b).IsEqualTo(2f.Meters);
        await Assert.That(-a).IsEqualTo(new Length(-3f));
        await Assert.That(2f * a).IsEqualTo(6f.Meters);
        await Assert.That(a / 2f).IsEqualTo(1.5f.Meters);
        await Assert.That(a / b).IsEqualTo(3f);
        await Assert.That(a > b).IsTrue();
    }

    [Test]
    public async Task DerivedQuantities()
    {
        var length = 10f.Meters;
        var time = new Time(2f);
        var speed = new Speed(5f);

        await Assert.That(length / time).IsEqualTo(speed);
        await Assert.That(length / speed).IsEqualTo(time);
        await Assert.That(speed * time).IsEqualTo(length);
        await Assert.That(time * speed).IsEqualTo(length);
        await Assert.That(length * length).IsEqualTo(new Area(100f));
        await Assert.That(new Area(100f) / length).IsEqualTo(length);
    }
}
