using System.Runtime.InteropServices;

namespace Afina.Core.Platform;

public static class PowerGuids
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

    public static readonly Guid SubUsb = new("2a737441-1930-4402-8d77-b2bebba308a3");
    public static readonly Guid UsbSelectiveSuspend = new("48e6b7a6-50f5-4782-a5d4-53bb8f07e226");

    public static readonly Guid SubPciExpress = new("501a4d13-42af-4429-9fd1-a8218c268e20");
    public static readonly Guid PcieLinkStatePm = new("ee12f906-d277-404b-b6da-e5fa1a576df5");

    public static readonly Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    public static readonly Guid CoreParkingMinCores = new("0cc5b647-c1df-4637-891a-dec35c318583");
}

public interface IPowerApi
{
    Guid GetActiveScheme();
    void SetActiveScheme(Guid scheme);
    bool SchemeExists(Guid scheme);
    /// <summary>Recreates a built-in scheme (such as High performance) that Windows hid.</summary>
    void RestoreBuiltInScheme(Guid scheme);
    uint ReadAc(Guid scheme, Guid subgroup, Guid setting);
    uint ReadDc(Guid scheme, Guid subgroup, Guid setting);
    void Write(Guid scheme, Guid subgroup, Guid setting, uint ac, uint dc);
    /// <summary>The Windows default for this setting in this scheme, or null when Windows does not know it.</summary>
    uint? ReadAcDefault(Guid scheme, Guid subgroup, Guid setting);
    uint? ReadDcDefault(Guid scheme, Guid subgroup, Guid setting);
}

/// <summary>powrprof.dll, so nothing depends on the localized text of powercfg.</summary>
public sealed class WindowsPowerApi : IPowerApi
{
    private const uint AccessScheme = 16;

    [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr activeGuid);
    [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
    [DllImport("powrprof.dll")] private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerReadACDefaultIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerReadDCDefaultIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerEnumerate(IntPtr root, IntPtr schemeGuid, IntPtr subGroupGuid, uint accessFlags, uint index, IntPtr buffer, ref uint bufferSize);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr mem);

    private static void Check(uint code, string what)
    {
        if (code != 0) throw new InvalidOperationException($"{what} falhou (código {code}).");
    }

    public Guid GetActiveScheme()
    {
        Check(PowerGetActiveScheme(IntPtr.Zero, out var ptr), "Ler o plano de energia ativo");
        try { return Marshal.PtrToStructure<Guid>(ptr); }
        finally { LocalFree(ptr); }
    }

    public void SetActiveScheme(Guid scheme) =>
        Check(PowerSetActiveScheme(IntPtr.Zero, ref scheme), "Ativar o plano de energia");

    public bool SchemeExists(Guid scheme)
    {
        var buffer = Marshal.AllocHGlobal(16);
        try
        {
            for (uint i = 0; ; i++)
            {
                uint size = 16;
                if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, AccessScheme, i, buffer, ref size) != 0) return false;
                if (Marshal.PtrToStructure<Guid>(buffer) == scheme) return true;
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void RestoreBuiltInScheme(Guid scheme)
    {
        // powercfg can rebuild a hidden default scheme under its original GUID.
        var result = ProcessRunner.Run("powercfg", $"/duplicatescheme {scheme} {scheme}", TimeSpan.FromSeconds(10));
        if (!SchemeExists(scheme))
            throw new InvalidOperationException($"O Windows não recriou o plano {scheme}: {result.Output.Trim()}");
    }

    public uint ReadAc(Guid scheme, Guid subgroup, Guid setting)
    {
        Check(PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out var v), "Ler configuração de energia");
        return v;
    }

    public uint ReadDc(Guid scheme, Guid subgroup, Guid setting)
    {
        Check(PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out var v), "Ler configuração de energia");
        return v;
    }

    public void Write(Guid scheme, Guid subgroup, Guid setting, uint ac, uint dc)
    {
        Check(PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, ac), "Gravar configuração de energia");
        Check(PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, dc), "Gravar configuração de energia");
        // Re-activating the scheme makes Windows apply the new value now.
        if (GetActiveScheme() == scheme) SetActiveScheme(scheme);
    }

    public uint? ReadAcDefault(Guid scheme, Guid subgroup, Guid setting) =>
        PowerReadACDefaultIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out var v) == 0 ? v : null;

    public uint? ReadDcDefault(Guid scheme, Guid subgroup, Guid setting) =>
        PowerReadDCDefaultIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out var v) == 0 ? v : null;
}
