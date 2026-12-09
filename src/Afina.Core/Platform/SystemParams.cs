using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Afina.Core.Platform;

public enum AccessFeature { StickyKeys, FilterKeys, ToggleKeys }

/// <summary>User settings that Windows only applies live through SystemParametersInfo.</summary>
public interface ISystemParams
{
    /// <summary>[threshold1, threshold2, acceleration]. Acceleration 0 means "Enhance pointer precision" is off.</summary>
    int[] GetMouse();
    void SetMouse(int[] values);
    uint GetAccessFlags(AccessFeature feature);
    void SetAccessFlags(AccessFeature feature, uint flags);
}

public sealed class WindowsSystemParams : ISystemParams
{
    private const uint SpiGetMouse = 0x0003, SpiSetMouse = 0x0004;
    private const uint SpiGetFilterKeys = 0x0032, SpiSetFilterKeys = 0x0033;
    private const uint SpiGetToggleKeys = 0x0034, SpiSetToggleKeys = 0x0035;
    private const uint SpiGetStickyKeys = 0x003A, SpiSetStickyKeys = 0x003B;
    private const uint UpdateIniAndBroadcast = 0x01 | 0x02;

    [StructLayout(LayoutKind.Sequential)]
    private struct StickyKeys { public uint cbSize; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ToggleKeys { public uint cbSize; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct FilterKeys
    {
        public uint cbSize; public uint dwFlags; public uint iWaitMSec;
        public uint iDelayMSec; public uint iRepeatMSec; public uint iBounceMSec;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint param, int[] value, uint winIni);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint param, ref StickyKeys value, uint winIni);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint param, ref ToggleKeys value, uint winIni);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint param, ref FilterKeys value, uint winIni);

    private static void Check(bool ok)
    {
        if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public int[] GetMouse()
    {
        var values = new int[3];
        Check(SystemParametersInfo(SpiGetMouse, 0, values, 0));
        return values;
    }

    public void SetMouse(int[] values) => Check(SystemParametersInfo(SpiSetMouse, 0, values, UpdateIniAndBroadcast));

    public uint GetAccessFlags(AccessFeature feature)
    {
        switch (feature)
        {
            case AccessFeature.StickyKeys:
                var s = new StickyKeys { cbSize = (uint)Marshal.SizeOf<StickyKeys>() };
                Check(SystemParametersInfo(SpiGetStickyKeys, s.cbSize, ref s, 0));
                return s.dwFlags;
            case AccessFeature.ToggleKeys:
                var t = new ToggleKeys { cbSize = (uint)Marshal.SizeOf<ToggleKeys>() };
                Check(SystemParametersInfo(SpiGetToggleKeys, t.cbSize, ref t, 0));
                return t.dwFlags;
            default:
                var f = new FilterKeys { cbSize = (uint)Marshal.SizeOf<FilterKeys>() };
                Check(SystemParametersInfo(SpiGetFilterKeys, f.cbSize, ref f, 0));
                return f.dwFlags;
        }
    }

    public void SetAccessFlags(AccessFeature feature, uint flags)
    {
        switch (feature)
        {
            case AccessFeature.StickyKeys:
                var s = new StickyKeys { cbSize = (uint)Marshal.SizeOf<StickyKeys>() };
                Check(SystemParametersInfo(SpiGetStickyKeys, s.cbSize, ref s, 0));
                s.dwFlags = flags;
                Check(SystemParametersInfo(SpiSetStickyKeys, s.cbSize, ref s, UpdateIniAndBroadcast));
                break;
            case AccessFeature.ToggleKeys:
                var t = new ToggleKeys { cbSize = (uint)Marshal.SizeOf<ToggleKeys>() };
                Check(SystemParametersInfo(SpiGetToggleKeys, t.cbSize, ref t, 0));
                t.dwFlags = flags;
                Check(SystemParametersInfo(SpiSetToggleKeys, t.cbSize, ref t, UpdateIniAndBroadcast));
                break;
            default:
                // Keep the wait/delay/repeat timings; only the flags change.
                var f = new FilterKeys { cbSize = (uint)Marshal.SizeOf<FilterKeys>() };
                Check(SystemParametersInfo(SpiGetFilterKeys, f.cbSize, ref f, 0));
                f.dwFlags = flags;
                Check(SystemParametersInfo(SpiSetFilterKeys, f.cbSize, ref f, UpdateIniAndBroadcast));
                break;
        }
    }
}
