using System.Globalization;
using System.Text.Json;

namespace Afina.Core.Platform;

public enum RegHive { CurrentUser, LocalMachine }

public enum RegKind { DWord, QWord, String, ExpandString, MultiString, Binary }

/// <summary>A registry value with its type. Data is int, long, string, string[] or byte[].</summary>
public sealed record RegValue(RegKind Kind, object Data)
{
    public static RegValue DWord(int value) => new(RegKind.DWord, value);
    public static RegValue Str(string value) => new(RegKind.String, value);

    public bool ValueEquals(RegValue? other)
    {
        if (other is null || other.Kind != Kind) return false;
        return (Data, other.Data) switch
        {
            (int a, int b) => a == b,
            (long a, long b) => a == b,
            (string a, string b) => string.Equals(a, b, StringComparison.Ordinal),
            (byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b),
            (string[] a, string[] b) => a.SequenceEqual(b, StringComparer.Ordinal),
            _ => false,
        };
    }

    public string Serialize() => Data switch
    {
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        string s => s,
        byte[] b => Convert.ToBase64String(b),
        string[] m => JsonSerializer.Serialize(m),
        _ => throw new InvalidOperationException($"Unsupported registry data {Data.GetType()}"),
    };

    public static RegValue Deserialize(RegKind kind, string data) => kind switch
    {
        RegKind.DWord => new(kind, int.Parse(data, CultureInfo.InvariantCulture)),
        RegKind.QWord => new(kind, long.Parse(data, CultureInfo.InvariantCulture)),
        RegKind.String or RegKind.ExpandString => new(kind, data),
        RegKind.Binary => new(kind, Convert.FromBase64String(data)),
        RegKind.MultiString => new(kind, JsonSerializer.Deserialize<string[]>(data) ?? []),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public override string ToString() => $"{Kind}:{Serialize()}";
}
