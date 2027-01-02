using CapriKit.Units;

namespace CapriKit.Tests.Units;

internal class TemperatureTests
{
    [Test]
    public async Task Conversions()
    {
        await Assert.That(0f.DegreesCelsius.Kelvins).IsEqualTo(273.15f);
        await Assert.That(new Temperature(300f).DegreesCelsius).IsEqualTo(26.85f);
        await Assert.That(32f.DegreesFahrenheit.Kelvins).IsEqualTo(273.15f);
        await Assert.That(212f.DegreesFahrenheit.Kelvins).IsEqualTo(373.15f);
    }
}
