using Afina.Core.Measure;

namespace Afina.Core.Tests;

public class MeasureTests
{
    [Fact]
    public void Stats_from_steady_frames_with_spikes()
    {
        // 990 frames at 4 ms and 10 frames at 20 ms.
        var frames = Enumerable.Repeat(4d, 990).Concat(Enumerable.Repeat(20d, 10)).ToList();
        var capture = new PresentMonCapture(frames, frames.Select(f => (double?)(f * 0.5)).ToList(), [], "Hardware: Independent Flip");
        var r = FrameStats.Compute(capture, "cs2.exe", "Antes");

        Assert.Equal(1000, r.Frames);
        Assert.Equal(4.16, r.Seconds, 3);
        Assert.Equal(1000 / 4.16, r.AvgFps, 3);
        Assert.Equal(250, r.Low1Fps, 3);   // 99th percentile frame (rank 990) is still 4 ms
        Assert.Equal(50, r.Low01Fps, 3);   // 99.9th percentile hits the 20 ms spikes
        Assert.Equal(50, r.GpuBusyPct!.Value, 3);
    }

    [Fact]
    public void Too_few_frames_is_an_error() =>
        Assert.Throws<InvalidOperationException>(() => FrameStats.Compute(new PresentMonCapture([4, 4], [], [], null), "x", "y"));

    [Fact]
    public void Downsample_keeps_spikes()
    {
        var values = Enumerable.Repeat(4d, 6000).ToList();
        values[3001] = 50;
        var chart = FrameStats.Downsample(values, 600);
        Assert.Equal(600, chart.Length);
        Assert.Contains(50d, chart);
    }

    [Fact]
    public void Parses_v2_csv_and_keeps_the_busiest_swap_chain()
    {
        const string csv = """
            Application,ProcessID,SwapChainAddress,PresentRuntime,PresentMode,FrameTime,CPUBusy,GPUBusy,ClickToPhotonLatency
            cs2.exe,10,0xA,DXGI,Hardware: Independent Flip,4.0,3.0,2.0,NA
            cs2.exe,10,0xA,DXGI,Hardware: Independent Flip,5.0,3.0,2.5,18.5
            cs2.exe,10,0xB,DXGI,Composed: Flip,16.6,1.0,1.0,NA
            cs2.exe,10,0xA,DXGI,Hardware: Independent Flip,NA,3.0,2.0,NA
            cs2.exe,10,0xA,DXGI,Hardware: Independent Flip,3.0,3.0,1.5,NA
            """;
        var c = PresentMonCsv.Parse(new StringReader(csv));
        Assert.Equal([4.0, 5.0, 3.0], c.FrameTimesMs);
        Assert.Equal(new double?[] { 2.0, 2.5, 1.5 }, c.GpuBusyMs);
        Assert.Equal([18.5], c.ClickToPhotonMs);
        Assert.Equal("Hardware: Independent Flip", c.PresentMode);
    }

    [Fact]
    public void Parses_v1_column_names()
    {
        const string csv = "Application,SwapChainAddress,msBetweenPresents,msGPUActive\napp.exe,0x1,8.0,6.0\n";
        var c = PresentMonCsv.Parse(new StringReader(csv));
        Assert.Equal([8.0], c.FrameTimesMs);
        Assert.Equal(new double?[] { 6.0 }, c.GpuBusyMs);
    }

    [Fact]
    public void Frames_without_gpu_data_do_not_hide_the_gpu_share()
    {
        var frames = Enumerable.Repeat(4d, 100).ToList();
        var gpu = frames.Select((f, i) => i % 2 == 0 ? (double?)3 : null).ToList();
        var r = FrameStats.Compute(new PresentMonCapture(frames, gpu, [], null), "x", "y");
        Assert.Equal(75, r.GpuBusyPct!.Value, 3);
    }

    [Fact]
    public void Short_rows_and_na_present_mode_are_tolerated()
    {
        const string csv = "Application,PresentMode,FrameTime,SwapChainAddress\napp.exe,NA,8.0\napp.exe,NA,9.0\n";
        var c = PresentMonCsv.Parse(new StringReader(csv));
        Assert.Equal([8.0, 9.0], c.FrameTimesMs);
        Assert.Null(c.PresentMode);
    }

    [Fact]
    public void Csv_without_frame_time_is_rejected() =>
        Assert.Throws<InvalidDataException>(() => PresentMonCsv.Parse(new StringReader("A,B\n1,2\n")));
}
