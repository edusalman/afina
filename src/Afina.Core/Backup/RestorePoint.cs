using System.Management;

namespace Afina.Core.Backup;

public sealed record RestorePointResult(bool Created, string Message);

/// <summary>Windows System Restore point, made once before Afina's first change.</summary>
public static class RestorePoint
{
    private const uint ModifySettings = 12;
    private const uint BeginSystemChange = 100;

    public static RestorePointResult Create(string description)
    {
        try
        {
            var before = LatestSequence();
            using var cls = new ManagementClass(@"\\.\root\default", "SystemRestore", null);
            var code = Convert.ToUInt32(cls.InvokeMethod("CreateRestorePoint",
                [description, ModifySettings, BeginSystemChange]));
            if (code != 0)
                return new(false, $"O Windows recusou criar o ponto de restauração (código {code}). A proteção do sistema pode estar desligada no disco C:.");

            // Windows skips the point silently when another was made in the last 24 hours.
            var after = LatestSequence();
            return after is not null && after != before
                ? new(true, "Ponto de restauração criado.")
                : new(false, "O Windows não criou um ponto novo, porque já existe um das últimas 24 horas.");
        }
        catch (ManagementException ex)
        {
            return new(false, $"Não consegui criar o ponto de restauração: {ex.Message}");
        }
        catch (UnauthorizedAccessException)
        {
            return new(false, "Criar ponto de restauração precisa de administrador.");
        }
    }

    private static uint? LatestSequence()
    {
        using var searcher = new ManagementObjectSearcher(@"root\default", "SELECT SequenceNumber FROM SystemRestore");
        uint? max = null;
        foreach (var o in searcher.Get())
        {
            var n = Convert.ToUInt32(o["SequenceNumber"]);
            if (max is null || n > max) max = n;
        }
        return max;
    }
}
