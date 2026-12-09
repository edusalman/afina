using Afina.Core.Platform;

namespace Afina.Core.Diagnostics;

public enum CheckStatus { Ok, Warn, Info }

public sealed record AntiCheatItem(string Name, CheckStatus Status, string Detail, string RequiredBy);

/// <summary>
/// What FACEIT and Riot Vanguard ask of Windows. Afina only reads these: it never turns any of
/// them off, because doing so locks you out of those games.
/// </summary>
public static class AntiCheat
{
    public static IReadOnlyList<AntiCheatItem> Check(IRegistry registry, int build)
    {
        var items = new List<AntiCheatItem>();

        var tpm = ReadTpm();
        items.Add(tpm switch
        {
            true => new("TPM 2.0", CheckStatus.Ok, "Ligado.", "FACEIT, Vanguard"),
            false => new("TPM 2.0", CheckStatus.Warn, "Desligado ou versão antiga. Ligue o fTPM / PTT na BIOS.", "FACEIT, Vanguard"),
            null => new("TPM 2.0", CheckStatus.Info, "Abra como administrador para verificar.", "FACEIT, Vanguard"),
        });

        var secureBoot = registry.Read(RegHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled")?.Data is 1;
        items.Add(secureBoot
            ? new("Secure Boot", CheckStatus.Ok, "Ligado.", "FACEIT, Vanguard")
            : new("Secure Boot", CheckStatus.Warn, "Desligado. Ligue na BIOS (precisa do Windows em modo UEFI).", "FACEIT, Vanguard"));

        var (vbs, hvci, dma) = ReadDeviceGuard();
        items.Add(vbs switch
        {
            true => new("VBS (segurança por virtualização)", CheckStatus.Ok, "Rodando.", "FACEIT, Vanguard sob demanda"),
            false => new("VBS (segurança por virtualização)", CheckStatus.Warn, "Não está rodando. Precisa da virtualização (SVM / VT-x) ligada na BIOS.", "FACEIT, Vanguard sob demanda"),
            null => new("VBS (segurança por virtualização)", CheckStatus.Info, "Não consegui ler.", "FACEIT, Vanguard sob demanda"),
        });
        items.Add(hvci switch
        {
            true => new("Integridade de memória (HVCI)", CheckStatus.Ok, "Ligada. Não desligue: o anti-cheat bloqueia.", "FACEIT, Vanguard sob demanda"),
            false => new("Integridade de memória (HVCI)", CheckStatus.Warn, "Desligada. Segurança do Windows > Segurança do dispositivo > Isolamento de núcleo.", "FACEIT, Vanguard sob demanda"),
            null => new("Integridade de memória (HVCI)", CheckStatus.Info, "Não consegui ler.", "FACEIT, Vanguard sob demanda"),
        });
        items.Add(dma switch
        {
            true => new("IOMMU (proteção DMA)", CheckStatus.Ok, "Disponível.", "FACEIT"),
            false => new("IOMMU (proteção DMA)", CheckStatus.Warn, "Indisponível. Ligue IOMMU na BIOS.", "FACEIT"),
            null => new("IOMMU (proteção DMA)", CheckStatus.Info, "Não consegui ler.", "FACEIT"),
        });

        items.Add(build >= 26200
            ? new("Windows 11 25H2 ou mais novo", CheckStatus.Ok, $"Build {build}.", "Vanguard sob demanda")
            : new("Windows 11 25H2 ou mais novo", CheckStatus.Warn, $"Build {build}. Atualize o Windows.", "Vanguard sob demanda"));

        return items;
    }

    private static bool? ReadTpm()
    {
        bool? result = null;
        SystemInfo.Try(() =>
        {
            foreach (var o in SystemInfo.Query("SELECT IsEnabled_InitialValue, IsActivated_InitialValue, SpecVersion FROM Win32_Tpm", @"root\cimv2\Security\MicrosoftTpm"))
                result = o["IsEnabled_InitialValue"] is true && o["IsActivated_InitialValue"] is true
                    && ((string?)o["SpecVersion"] ?? "").StartsWith("2.0", StringComparison.Ordinal);
            result ??= false;
        });
        return result;
    }

    /// <summary>Win32_DeviceGuard: VBS status 2 = running; service 2 = HVCI; property 3 = DMA protection.</summary>
    private static (bool? Vbs, bool? Hvci, bool? Dma) ReadDeviceGuard()
    {
        (bool?, bool?, bool?) result = (null, null, null);
        SystemInfo.Try(() =>
        {
            foreach (var o in SystemInfo.Query("SELECT * FROM Win32_DeviceGuard", @"root\Microsoft\Windows\DeviceGuard"))
            {
                var running = o["SecurityServicesRunning"] as uint[] ?? [];
                var available = o["AvailableSecurityProperties"] as uint[] ?? [];
                result = (Convert.ToInt32(o["VirtualizationBasedSecurityStatus"]) == 2, running.Contains(2u), available.Contains(3u));
            }
        });
        return result;
    }
}
