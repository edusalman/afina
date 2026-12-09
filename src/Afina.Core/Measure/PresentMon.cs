using System.Diagnostics;
using System.Globalization;
using Afina.Core.Platform;

namespace Afina.Core.Measure;

/// <param name="GpuBusyMs">Same length as FrameTimesMs; null where PresentMon had no GPU data for that frame.</param>
public sealed record PresentMonCapture(
    IReadOnlyList<double> FrameTimesMs, IReadOnlyList<double?> GpuBusyMs,
    IReadOnlyList<double> ClickToPhotonMs, string? PresentMode);

/// <summary>Reads PresentMon CSV files, both 2.x and older column names.</summary>
public static class PresentMonCsv
{
    private static readonly string[] FrameTimeColumns = ["FrameTime", "MsBetweenPresents", "msBetweenPresents"];
    private static readonly string[] GpuBusyColumns = ["GPUBusy", "MsGPUBusy", "msGPUActive"];
    private static readonly string[] ClickColumns = ["ClickToPhotonLatency", "MsClickToPhotonLatency"];

    public static PresentMonCapture Parse(TextReader reader)
    {
        var header = reader.ReadLine()?.Split(',') ?? throw new InvalidDataException("CSV vazio.");
        int Col(params string[] names) => Array.FindIndex(header, h => names.Contains(h.Trim(), StringComparer.OrdinalIgnoreCase));
        var frame = Col(FrameTimeColumns);
        if (frame < 0) throw new InvalidDataException("O CSV do PresentMon não tem coluna de frame time.");
        var gpu = Col(GpuBusyColumns);
        var click = Col(ClickColumns);
        var mode = Col("PresentMode");
        var swap = Col("SwapChainAddress");

        var rows = new List<string[]>();
        for (var line = reader.ReadLine(); line is not null; line = reader.ReadLine())
            if (line.Length > 0) rows.Add(line.Split(','));

        // Overlays (Discord, Steam) add their own swap chains: keep only the busiest one, the game.
        if (swap >= 0)
        {
            var main = rows.Where(r => r.Length > swap).GroupBy(r => r[swap]).MaxBy(g => g.Count())?.Key;
            if (main is not null) rows = rows.Where(r => r.Length > swap && r[swap] == main).ToList();
        }

        var frames = new List<double>();
        var gpuBusy = new List<double?>();
        var clicks = new List<double>();
        var modes = new Dictionary<string, int>();
        foreach (var r in rows)
        {
            if (!TryNum(r, frame, out var ft) || ft <= 0) continue;
            frames.Add(ft);
            gpuBusy.Add(TryNum(r, gpu, out var g) && g >= 0 ? g : null);
            if (TryNum(r, click, out var c) && c > 0) clicks.Add(c);
            if (mode >= 0 && r.Length > mode && r[mode].Trim() is { Length: > 0 } m && m != "NA")
                modes[m] = modes.GetValueOrDefault(m) + 1;
        }
        var dominant = modes.Count > 0 ? modes.MaxBy(kv => kv.Value).Key : null;
        return new PresentMonCapture(frames, gpuBusy, clicks, dominant);
    }

    private static bool TryNum(string[] row, int index, out double value)
    {
        value = 0;
        return index >= 0 && index < row.Length
            && double.TryParse(row[index], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Plain-language name for PresentMon's present modes.</summary>
    public static string DescribePresentMode(string? mode) => mode switch
    {
        null => "?",
        var m when m.StartsWith("Hardware", StringComparison.OrdinalIgnoreCase) => "Direto na tela (menor latência)",
        var m when m.StartsWith("Composed", StringComparison.OrdinalIgnoreCase) => "Passando pelo Windows (latência extra)",
        _ => mode,
    };
}

/// <summary>Runs Intel PresentMon for a fixed time on one game.</summary>
public static class PresentMonRunner
{
    public static bool Available => File.Exists(AppPaths.PresentMon);

    /// <param name="delaySeconds">Time to switch back to the game before recording starts.</param>
    /// <param name="progress">Seconds since start, delay included.</param>
    public static async Task<MeasurementResult> RunAsync(string exeName, int seconds, int delaySeconds, string label,
        IProgress<int>? progress, CancellationToken ct)
    {
        if (!Available) throw new FileNotFoundException("PresentMon não encontrado ao lado do Afina.", AppPaths.PresentMon);
        Directory.CreateDirectory(AppPaths.Captures);
        var csv = Path.Combine(AppPaths.Captures, $"{DateTime.Now:yyyyMMdd-HHmmss}.csv");
        var args = string.Join(' ',
            "--process_name", Quote(exeName), "--delay", delaySeconds.ToString(CultureInfo.InvariantCulture),
            "--timed", seconds.ToString(CultureInfo.InvariantCulture),
            "--terminate_after_timed", "--output_file", Quote(csv), "--no_console_stats", "--v2_metrics",
            "--session_name", "Afina", "--stop_existing_session");

        var psi = new ProcessStartInfo(AppPaths.PresentMon, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Não consegui iniciar o PresentMon.");
        // Cancel kills PresentMon right away, even when Afina is closing and the code below never resumes.
        using var onCancel = ct.Register(() =>
        {
            try { if (!p.HasExited) p.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        });
        var output = p.StandardOutput.ReadToEndAsync(ct);
        var errors = p.StandardError.ReadToEndAsync(ct);
        try
        {
            var total = delaySeconds + seconds;
            for (var s = 0; s <= total + 30 && !p.HasExited; s++)
            {
                progress?.Report(Math.Min(s, total));
                await Task.Delay(1000, ct);
            }
            if (!p.HasExited) throw new TimeoutException("O PresentMon não terminou a tempo.");
        }
        finally
        {
            if (!p.HasExited) p.Kill(entireProcessTree: true);
        }

        try
        {
            if (!File.Exists(csv))
                throw new InvalidOperationException($"O PresentMon não gerou dados. {(await output + await errors).Trim()}");
            using var reader = new StreamReader(csv);
            var capture = PresentMonCsv.Parse(reader);
            return FrameStats.Compute(capture, exeName, label);
        }
        finally
        {
            if (File.Exists(csv)) File.Delete(csv);
        }
    }

    private static string Quote(string s) => $"\"{s}\"";
}

public static class MeasurementStore
{
    public static List<MeasurementResult> Load() => JsonFile.Load<List<MeasurementResult>>(AppPaths.Measurements);
    public static void Save(List<MeasurementResult> results) => JsonFile.Save(AppPaths.Measurements, results);
}
