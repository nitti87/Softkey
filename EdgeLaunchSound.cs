using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

static class EdgeLaunchSound
{
    internal const string LaunchArgument = "--from-edge";
    static readonly Lazy<byte[]> chime = new(CreateChime);
    static int playing;

    internal static void Preview() => _ = PlayAsync(null, PlayChime);
    internal static void PlayAfterLaunch() => _ = PlayAsync(EdgeLaunch.ReadConfiguration, PlayChime);

    internal static Task PlayAsync(Func<EdgeLaunchConfiguration> readConfiguration, Action play)
    {
        if (Interlocked.Exchange(ref playing, 1) != 0) return Task.CompletedTask;
        return Task.Run(() =>
        {
            try
            {
                if (readConfiguration != null && readConfiguration() is not { Enabled: true, Settings.PlayStartupSound: true })
                    return;
                play();
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                Trace.TraceWarning("SoftKey edge sound failed ({0}).", ex.GetType().Name);
            }
            finally { Volatile.Write(ref playing, 0); }
        });
    }

    static void PlayChime()
    {
        // Synchronous playback on a worker keeps the buffer alive. Never substitute the Windows beep.
        const uint memory = 0x0004, noDefault = 0x0002;
        if (!PlaySound(chime.Value, IntPtr.Zero, memory | noDefault))
            Trace.TraceWarning("SoftKey edge sound unavailable.");
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
    static extern bool PlaySound(byte[] data, IntPtr module, uint flags);

    // Two soft notes, with short attacks and a fading tail. Mono, 16-bit PCM.
    internal static byte[] CreateChime()
    {
        const int rate = 24000, samples = rate / 2, bytes = samples * sizeof(short);
        using var buffer = new MemoryStream(44 + bytes);
        using var writer = new BinaryWriter(buffer);
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * sizeof(short));
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        static double Note(double t, double hz) => t <= 0 ? 0 :
            Math.Sin(Math.Tau * hz * t) * (1 - Math.Exp(-180 * t)) * Math.Exp(-10 * t);
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / rate;
            double tone = Note(t, 523.25) + 0.8 * Note(t - 0.095, 784);
            writer.Write((short)(9200 * tone * Math.Min(1, (0.5 - t) / 0.04)));
        }
        return buffer.ToArray();
    }
}
