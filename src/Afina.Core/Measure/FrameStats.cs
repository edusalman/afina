using System.Globalization;

namespace Afina.Core.Measure;

public sealed class MeasurementResult
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "";
    public string Game { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Now;
    public int Frames { get; set; }
    public double Seconds { get; set; }
    public double AvgFps { get; set; }
    /// <summary>FPS at the 99th percentile frame time: the "1% low".</summary>
    public double Low1Fps { get; set; }
    public double Low01Fps { get; set; }
    public double AvgFrameTimeMs { get; set; }
    public double P99FrameTimeMs { get; set; }
    /// <summary>Share of the frame time the GPU was busy. Near 100% means the GPU is the limit.</summary>
    public double? GpuBusyPct { get; set; }
    /// <summary>PresentMon's estimate from a mouse click to the frame on screen.</summary>
    public double? ClickToPhotonMs { get; set; }
    public string? PresentMode { get; set; }
    /// <summary>Frame times for the chart, at most 600 points (spikes kept).</summary>
    public double[] Chart { get; set; } = [];
}

public static class FrameStats
{
    public static MeasurementResult Compute(PresentMonCapture capture, string game, string label)
    {
        var ft = capture.FrameTimesMs;
        if (ft.Count < 10) throw new InvalidOperationException("Poucos quadros capturados. O jogo estava aberto e rodando?");
        var sorted = ft.Order().ToArray();
        var totalMs = ft.Sum();
        var p99 = Percentile(sorted, 0.99);
        var p999 = Percentile(sorted, 0.999);

        // Only frames that have GPU data count, paired with their own frame time.
        double busy = 0, busyFrames = 0;
        for (var i = 0; i < Math.Min(ft.Count, capture.GpuBusyMs.Count); i++)
        {
            if (capture.GpuBusyMs[i] is not { } g) continue;
            busy += g;
            busyFrames += ft[i];
        }
        double? gpuBusy = busyFrames > 0 ? Math.Min(100, 100 * busy / busyFrames) : null;
        double? click = capture.ClickToPhotonMs.Count > 0 ? capture.ClickToPhotonMs.Average() : null;

        return new MeasurementResult
        {
            Game = game,
            Label = label,
            Frames = ft.Count,
            Seconds = totalMs / 1000,
            AvgFps = ft.Count / (totalMs / 1000),
            Low1Fps = 1000 / p99,
            Low01Fps = 1000 / p999,
            AvgFrameTimeMs = totalMs / ft.Count,
            P99FrameTimeMs = p99,
            GpuBusyPct = gpuBusy,
            ClickToPhotonMs = click,
            PresentMode = capture.PresentMode,
            Chart = Downsample(ft, 600),
        };
    }

    /// <summary>Nearest-rank percentile of an ascending array.</summary>
    internal static double Percentile(double[] sorted, double p)
    {
        var rank = (int)Math.Ceiling(p * sorted.Length) - 1;
        return sorted[Math.Clamp(rank, 0, sorted.Length - 1)];
    }

    /// <summary>Keeps the worst frame of each bucket, so stutters stay visible on the chart.</summary>
    internal static double[] Downsample(IReadOnlyList<double> values, int max)
    {
        if (values.Count <= max) return values.ToArray();
        var result = new double[max];
        for (var i = 0; i < max; i++)
        {
            var start = (int)((long)i * values.Count / max);
            var end = (int)((long)(i + 1) * values.Count / max);
            var worst = 0d;
            for (var j = start; j < end; j++) worst = Math.Max(worst, values[j]);
            result[i] = worst;
        }
        return result;
    }

    public static string Format(double value) => value.ToString("0", CultureInfo.CurrentCulture);
}
