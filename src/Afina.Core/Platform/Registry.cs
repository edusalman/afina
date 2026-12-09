using Microsoft.Win32;

namespace Afina.Core.Platform;

public interface IRegistry
{
    RegValue? Read(RegHive hive, string path, string name);
    void Write(RegHive hive, string path, string name, RegValue value);
    void Delete(RegHive hive, string path, string name);
    IReadOnlyList<string> ValueNames(RegHive hive, string path);
}

/// <summary>The real registry, always through the 64-bit view.</summary>
public sealed class WindowsRegistry : IRegistry
{
    private static RegistryKey Base(RegHive hive) => RegistryKey.OpenBaseKey(
        hive == RegHive.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine,
        RegistryView.Registry64);

    public RegValue? Read(RegHive hive, string path, string name)
    {
        using var root = Base(hive);
        using var key = root.OpenSubKey(path, writable: false);
        var data = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (key is null || data is null) return null;
        return key.GetValueKind(name) switch
        {
            RegistryValueKind.DWord => new RegValue(RegKind.DWord, (int)data),
            RegistryValueKind.QWord => new RegValue(RegKind.QWord, (long)data),
            RegistryValueKind.String => new RegValue(RegKind.String, (string)data),
            RegistryValueKind.ExpandString => new RegValue(RegKind.ExpandString, (string)data),
            RegistryValueKind.MultiString => new RegValue(RegKind.MultiString, (string[])data),
            RegistryValueKind.Binary => new RegValue(RegKind.Binary, (byte[])data),
            _ => null,
        };
    }

    public void Write(RegHive hive, string path, string name, RegValue value)
    {
        using var root = Base(hive);
        using var key = root.CreateSubKey(path, writable: true)
            ?? throw new InvalidOperationException($"Não consegui abrir {path}");
        var kind = value.Kind switch
        {
            RegKind.DWord => RegistryValueKind.DWord,
            RegKind.QWord => RegistryValueKind.QWord,
            RegKind.String => RegistryValueKind.String,
            RegKind.ExpandString => RegistryValueKind.ExpandString,
            RegKind.MultiString => RegistryValueKind.MultiString,
            RegKind.Binary => RegistryValueKind.Binary,
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };
        key.SetValue(name, value.Data, kind);
    }

    public void Delete(RegHive hive, string path, string name)
    {
        using var root = Base(hive);
        using var key = root.OpenSubKey(path, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public IReadOnlyList<string> ValueNames(RegHive hive, string path)
    {
        using var root = Base(hive);
        using var key = root.OpenSubKey(path, writable: false);
        return key?.GetValueNames() ?? [];
    }
}
