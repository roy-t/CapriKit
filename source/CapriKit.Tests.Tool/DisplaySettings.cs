using CapriKit.DirectX11;

namespace CapriKit.Tests.Tool;

/// <summary>
/// The user's display choices and the values derived from them. All brightness values are in nits.
/// </summary>
internal sealed class DisplaySettings
{
    // The HDR back buffer holds scRGB, where 1.0 is 80 nits
    private const float ScRgbWhiteNits = 80.0f;

    public DisplaySettings(SwapChain swapChain)
    {
        SwapChain = swapChain;
        ResetToOutput();
    }

    public SwapChain SwapChain { get; }

    /// <summary>
    /// Use HDR whenever the monitor supports it.
    /// </summary>
    public bool HdrRequested { get; set; } = true;

    public float SdrWhiteNits { get; set; }

    public float PeakNits { get; set; }

    /// <summary>
    /// How far above SDR white (1.0) the display can go, 1.0 in SDR.
    /// </summary>
    public float Headroom => SwapChain.IsHdr ? MathF.Max(1.0f, PeakNits / SdrWhiteNits) : 1.0f;

    /// <summary>
    /// The scale from linear color, where 1.0 is SDR white, to the back buffer.
    /// </summary>
    public float OutputScale => SwapChain.IsHdr ? SdrWhiteNits / ScRgbWhiteNits : 1.0f;

    /// <summary>
    /// Follows changes of the window's monitor and applies <see cref="HdrRequested"/>. Call between frames.
    /// </summary>
    public void Update()
    {
        if (SwapChain.RefreshOutput())
        {
            ResetToOutput();
        }

        SwapChain.SetHdr(HdrRequested && SwapChain.Output.SupportsHdr);
    }

    private void ResetToOutput()
    {
        SdrWhiteNits = SwapChain.Output.SdrWhiteLevel;
        PeakNits = SwapChain.Output.MaxLuminance;
    }
}
