using System.Runtime.InteropServices;
using System.Text;
using Quest.Core.Services;

namespace Quest.Console;

/// <summary>
/// Synthesizes authentic Dragon 32 square-wave audio in memory (16-bit PCM WAV)
/// and plays cues via Windows winmm.dll PlaySound with zero external dependencies.
/// </summary>
public sealed class SoundPlayer : IDisposable
{
    private const int SampleRate = 44100;
    private const short SquareAmplitude = 9500; // ~29% full-scale: punchy 8-bit bite without clipping
    private const uint SndSync = 0x0000;
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    private readonly bool _mute;
    private readonly Dictionary<SoundCue, GCHandle> _buffers = new();
    private bool _disposed;

    public SoundPlayer(bool mute)
    {
        _mute = mute;
        if (_mute || System.Console.IsOutputRedirected || !OperatingSystem.IsWindows())
        {
            return;
        }

        // Pre-bake Dragon 32 square-wave WAV buffers matching QUEST.bas SOUND calls.
        // Dragon 32 ROM $BBB5 frequency: f(T) ≈ 894886 / (2 * (37 + 16 * (255 - T))), duration ≈ 65 ms/unit.
        Register(SoundCue.Footstep, BuildSequence(
            // Line 1150: SOUND 10,1 : SOUND 10,1 : SOUND 7,2
            (DragonFreq(10), 75),
            (0, 25),
            (DragonFreq(10), 75),
            (0, 25),
            (DragonFreq(7), 150)));

        Register(SoundCue.Encounter, BuildSequence(
            // Line 7300: SOUND 110,3 : GOSUB 20000 : SOUND 10,4
            (DragonFreq(110), 210),
            (0, 50),
            (DragonFreq(10), 280)));

        Register(SoundCue.LuckTick, BuildSequence(
            // Line 7480: SOUND 250,1 (~65 ms duration unit)
            (1200, 65)));

        Register(SoundCue.BattleVictory, BuildSequence(
            // Line 7950: 2x (SOUND 32,3 : GOSUB 20000 : SOUND 147,5 : GOSUB 20000)
            (DragonFreq(32), 200), (0, 45), (DragonFreq(147), 325), (0, 45),
            (DragonFreq(32), 200), (0, 45), (DragonFreq(147), 325)));

        Register(SoundCue.GameVictory, BuildSequence(
            // Line 9500: 5x (SOUND 89,4 : GOSUB 20000 : SOUND 176,4 : GOSUB 20000)
            (DragonFreq(89), 260), (0, 45), (DragonFreq(176), 260), (0, 45),
            (DragonFreq(89), 260), (0, 45), (DragonFreq(176), 260), (0, 45),
            (DragonFreq(89), 260), (0, 45), (DragonFreq(176), 260), (0, 45),
            (DragonFreq(89), 260), (0, 45), (DragonFreq(176), 260), (0, 45),
            (DragonFreq(89), 260), (0, 45), (DragonFreq(176), 260)));
    }

    public void Play(SoundCue cue)
    {
        if (_mute || _disposed || !_buffers.TryGetValue(cue, out var handle))
        {
            return;
        }

        try
        {
            uint flags = SndMemory | SndNoDefault | (cue == SoundCue.LuckTick ? SndAsync : SndSync);
            _ = PlaySound(handle.AddrOfPinnedObject(), IntPtr.Zero, flags);
        }
        catch
        {
            // Ignore audio device errors in headless or virtualized consoles.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                _ = PlaySound(IntPtr.Zero, IntPtr.Zero, 0);
            }
            catch
            {
                // Ignore.
            }
        }

        foreach (var handle in _buffers.Values)
        {
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }

        _buffers.Clear();
    }

    private void Register(SoundCue cue, byte[] wavBytes)
    {
        _buffers[cue] = GCHandle.Alloc(wavBytes, GCHandleType.Pinned);
    }

    private static double DragonFreq(int tone) =>
        894_886.0 / (2.0 * (37.0 + 16.0 * (255 - Math.Clamp(tone, 1, 255))));

    private static byte[] BuildSequence(params (double FreqHz, int DurationMs)[] notes)
    {
        int totalSamples = 0;
        foreach (var (_, ms) in notes)
        {
            totalSamples += SampleRate * ms / 1000;
        }

        int dataBytes = totalSamples * sizeof(short);
        var wav = new byte[44 + dataBytes];

        // Standard 44-byte RIFF PCM WAV header (16-bit mono, 44.1 kHz)
        Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
        BitConverter.TryWriteBytes(wav.AsSpan(4, 4), 36 + dataBytes);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav, 8);
        BitConverter.TryWriteBytes(wav.AsSpan(16, 4), 16); // PCM chunk size
        BitConverter.TryWriteBytes(wav.AsSpan(20, 2), (short)1); // PCM format
        BitConverter.TryWriteBytes(wav.AsSpan(22, 2), (short)1); // Mono
        BitConverter.TryWriteBytes(wav.AsSpan(24, 4), SampleRate);
        BitConverter.TryWriteBytes(wav.AsSpan(28, 4), SampleRate * sizeof(short)); // Byte rate
        BitConverter.TryWriteBytes(wav.AsSpan(32, 2), (short)sizeof(short)); // Block align
        BitConverter.TryWriteBytes(wav.AsSpan(34, 2), (short)16); // Bits per sample
        Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
        BitConverter.TryWriteBytes(wav.AsSpan(40, 4), dataBytes);

        int offset = 44;
        const int fadeSamples = 64; // ~1.5 ms edge ramp avoids DC click while preserving square-wave harmonics

        foreach (var (freqHz, ms) in notes)
        {
            int count = SampleRate * ms / 1000;
            for (int i = 0; i < count; i++)
            {
                short sample = 0;
                if (freqHz > 0)
                {
                    double phase = (i * freqHz / SampleRate) % 1.0;
                    double sq = phase < 0.5 ? 1.0 : -1.0;

                    double env = 1.0;
                    if (i < fadeSamples)
                    {
                        env = (double)i / fadeSamples;
                    }
                    else if (i >= count - fadeSamples)
                    {
                        env = (double)(count - 1 - i) / fadeSamples;
                    }

                    sample = (short)(sq * env * SquareAmplitude);
                }

                BitConverter.TryWriteBytes(wav.AsSpan(offset, 2), sample);
                offset += 2;
            }
        }

        return wav;
    }

    [DllImport("winmm.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);
}
