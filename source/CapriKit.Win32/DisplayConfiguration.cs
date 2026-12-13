using System.Runtime.Versioning;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using static Windows.Win32.PInvoke;

namespace CapriKit.Win32;

/// <summary>
/// Queries the monitors attached to the desktop.
/// </summary>
[SupportedOSPlatform(WindowsVersions.Windows7)]
public static class DisplayConfiguration
{
    /// <summary>
    /// The brightness of scRGB 1.0 in nits, a reasonable SDR white level when the actual one is unknown.
    /// </summary>
    public const float DefaultSdrWhiteLevel = 80.0f;

    /// <summary>
    /// Returns the handle of the monitor that shows most of the window, or the primary monitor when
    /// <paramref name="windowHandle"/> is zero or not on any monitor.
    /// </summary>
    public static nint GetMonitor(nint windowHandle)
    {
        return MonitorFromWindow((HWND)windowHandle, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
    }

    /// <summary>
    /// Returns the brightness, in nits, that Windows uses for SDR white on <paramref name="monitor"/> when it is in HDR
    /// mode. This is the "SDR content brightness" setting in Windows. Linear scRGB 1.0 is 80 nits, so SDR content
    /// should be scaled by the returned value divided by 80.
    /// </summary>
    /// <returns>The SDR white level, or null when the monitor is not (or no longer) part of the display configuration.</returns>
    public static unsafe float? GetSdrWhiteLevel(nint monitor)
    {
        var monitorInfo = new MONITORINFOEXW();
        monitorInfo.monitorInfo.cbSize = (uint)sizeof(MONITORINFOEXW);
        if (!GetMonitorInfo((HMONITOR)monitor, (MONITORINFO*)&monitorInfo))
        {
            return null;
        }
        var monitorName = monitorInfo.szDevice.ToString();

        DISPLAYCONFIG_PATH_INFO[] paths;
        uint pathCount;
        WIN32_ERROR result;
        do
        {
            if (GetDisplayConfigBufferSizes(QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS, out pathCount, out var modeCount) != WIN32_ERROR.ERROR_SUCCESS)
            {
                return null;
            }

            paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            fixed (DISPLAYCONFIG_PATH_INFO* pPaths = paths)
            fixed (DISPLAYCONFIG_MODE_INFO* pModes = modes)
            {
                result = QueryDisplayConfig(QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS, &pathCount, pPaths, &modeCount, pModes, null);
            }
        }
        // The configuration can change between the two calls, for example when a monitor is connected
        while (result == WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER);

        if (result != WIN32_ERROR.ERROR_SUCCESS)
        {
            return null;
        }

        for (var i = 0; i < pathCount; i++)
        {
            var path = paths[i];

            // The source device name (\\.\DISPLAYn) is the same name GetMonitorInfo returns
            var source = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
            source.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
            source.header.size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
            source.header.adapterId = path.sourceInfo.adapterId;
            source.header.id = path.sourceInfo.id;
            if (DisplayConfigGetDeviceInfo(&source.header) != 0 || source.viewGdiDeviceName.ToString() != monitorName)
            {
                continue;
            }

            var whiteLevel = new DISPLAYCONFIG_SDR_WHITE_LEVEL();
            whiteLevel.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL;
            whiteLevel.header.size = (uint)sizeof(DISPLAYCONFIG_SDR_WHITE_LEVEL);
            whiteLevel.header.adapterId = path.targetInfo.adapterId;
            whiteLevel.header.id = path.targetInfo.id;
            if (DisplayConfigGetDeviceInfo(&whiteLevel.header) == 0)
            {
                // SDRWhiteLevel is in thousandths of 80 nits
                return whiteLevel.SDRWhiteLevel / 1000.0f * DefaultSdrWhiteLevel;
            }
        }

        return null;
    }
}
