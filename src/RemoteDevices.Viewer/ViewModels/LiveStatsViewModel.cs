using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using RemoteDevices.Adb;
using RemoteDevices.Android.Diagnostics;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Mide el video mientras está encendido. Muestra cada lectura y deja algunas en el registro.</summary>
/// <param name="probe">Pregunta al móvil por su reloj y su consumo.</param>
/// <param name="log">Registro donde quedan las mediciones, para poder compararlas después.</param>
/// <param name="interval">Tiempo entre lecturas. Un segundo si no se indica.</param>
public sealed partial class LiveStatsViewModel(IDeviceProbe probe, ILogger log, TimeSpan? interval = null) : ObservableObject
{
    // Preguntar al móvil también le cuesta trabajo, así que se hace con menos frecuencia.
    private const int ReadingsPerPhoneCheck = 5;
    private const int PhoneChecksPerClock = 12;
    private const int ReadingsPerLogLine = 10;

    private readonly TimeSpan _interval = interval ?? TimeSpan.FromSeconds(1);

    [ObservableProperty]
    public partial LiveReading? Latest { get; private set; }

    [ObservableProperty]
    public partial string? Text { get; private set; }

    /// <summary>Mide hasta que se cancele. No lanza errores: sin mediciones, el video sigue igual.</summary>
    public async Task RunAsync(string serial, VideoQuality quality, PlaybackMeter meter, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(meter);
        (Latest, Text) = (null, UiText.Measuring);
        var phone = new PhoneReading();
        try
        {
            await Task.WhenAll(
                ShowAsync(quality, meter, phone, cancellation),
                WatchPhoneAsync(serial, phone, cancellation));
        }
        catch (OperationCanceledException)
        {
            // Se apagó el video.
        }
    }

    private async Task ShowAsync(VideoQuality quality, PlaybackMeter meter, PhoneReading phone, CancellationToken cancellation)
    {
        var pc = new ProcessLoadMeter();
        for (int shown = 0; ;)
        {
            await Task.Delay(_interval, cancellation);
            PlaybackStats video = meter.Take();
            ProcessLoad load = pc.Read();
            if (video.Width == 0)
            {
                continue; // aún no llega la primera imagen
            }

            Latest = new LiveReading(video, Delay.From(video.Age, phone.Clock), load, phone.CpuPercent, phone.Temperature);
            Text = UiText.Reading(Latest);
            if (++shown % ReadingsPerLogLine == 0)
            {
                log.LogInformation("{Quality}: {Reading}", quality, Text);
            }
        }
    }

    private async Task WatchPhoneAsync(string serial, PhoneReading phone, CancellationToken cancellation)
    {
        DeviceCounters? previous = null;
        for (int check = 0; ; check++)
        {
            // Primero se espera, para no estorbar mientras el video arranca.
            await Task.Delay(_interval * (check == 0 ? 1 : ReadingsPerPhoneCheck), cancellation);
            try
            {
                if (check % PhoneChecksPerClock == 0 || phone.Clock is null)
                {
                    phone.Clock = await probe.ReadClockAsync(serial, cancellation);
                }

                DeviceCounters? counters = await probe.ReadCountersAsync(serial, cancellation);
                phone.CpuPercent = previous is { } earlier ? counters?.CpuPercentSince(earlier) : null;
                phone.Temperature = counters?.Temperature;
                previous = counters;
            }
            catch (Exception error) when (error is AdbException or IOException or SocketException)
            {
                log.LogWarning(error, "El móvil no contestó las preguntas de consumo");
            }
        }
    }

    private sealed class PhoneReading
    {
        public ClockOffset? Clock { get; set; }

        public double? CpuPercent { get; set; }

        public double? Temperature { get; set; }
    }
}
