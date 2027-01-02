using CapriKit.Units;

namespace CapriKit.Tests.Units;

internal class FrequencyTests
{
    [Test]
    public async Task DerivedQuantities()
    {
        var time = 0.5f.Seconds;

        await Assert.That(1f / time).IsEqualTo(2f.Hertz);
        await Assert.That(1f / 2f.Hertz).IsEqualTo(time);
        await Assert.That(2f.Hertz * 3f.Seconds).IsEqualTo(6f);
    }
}
