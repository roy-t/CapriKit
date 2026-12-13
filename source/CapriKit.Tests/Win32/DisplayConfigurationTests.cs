using CapriKit.Win32;

namespace CapriKit.Tests.Win32;

internal class DisplayConfigurationTests
{
    [Test]
    public async Task GetSdrWhiteLevel()
    {
        var primary = DisplayConfiguration.GetMonitor(nint.Zero);
        var nits = DisplayConfiguration.GetSdrWhiteLevel(primary);

        // The range of the "SDR content brightness" slider in Windows
        await Assert.That(primary).IsNotEqualTo(nint.Zero);
        await Assert.That(nits).IsNotNull();
        await Assert.That(nits!.Value).IsBetween(80.0f, 480.0f);
    }
}
