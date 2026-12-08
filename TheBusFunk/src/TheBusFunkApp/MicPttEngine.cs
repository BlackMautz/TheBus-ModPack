using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TheBusFunkApp;

public sealed class MicPttEngine : IDisposable
{
    // --- Windows winmm.dll waveIn P/Invoke (100% nativ, funktioniert mit jedem Mischpult!) ---
    private const int WAVE_FORMAT_PCM = 1;
    private const int CALLBACK_FUNCTION = 0x00030000;
    private const int WIM_DATA = 0x3C0;

    private delegate void WaveInProc(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WAVEINCAPSW
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szPname;
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [DllImport("winmm.dll")] private static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] private static extern int waveInGetDevCapsW(UIntPtr uDeviceID, out WAVEINCAPSW pwic, uint cbwic);
    [DllImport("winmm.dll")] private static extern int waveInOpen(out IntPtr phwi, uint uDeviceID, ref WAVEFORMATEX pwfx, WaveInProc dwCallback, IntPtr dwInstance, uint fdwOpen);
    [DllImport("winmm.dll")] private static extern int waveInPrepareHeader(IntPtr hwi, IntPtr pwh, uint cbwh);
    [DllImport("winmm.dll")] private static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr pwh, uint cbwh);
    [DllImport("winmm.dll")] private static extern int waveInAddBuffer(IntPtr hwi, IntPtr pwh, uint cbwh);
    [DllImport("winmm.dll")] private static extern int waveInStart(IntPtr hwi);
    [DllImport("winmm.dll")] private static extern int waveInStop(IntPtr hwi);
    [DllImport("winmm.dll")] private static extern int waveInReset(IntPtr hwi);
    [DllImport("winmm.dll")] private static extern int waveInClose(IntPtr hwi);

    private readonly string _whisperDir;
    private readonly string _whisperExe;
    private readonly string _whisperModel;
    private readonly string _recWavPath;

    private readonly object _lock = new();
    private readonly MemoryStream _pcmStream = new();
    private readonly WaveInProc _waveCallback; // GC-rooted delegate!
    private IntPtr _hWaveIn = IntPtr.Zero;
    private readonly List<(IntPtr hdrPtr, IntPtr dataPtr)> _buffers = new();
    private bool _recording;
    private bool _disposed;
    private uint _selectedDeviceId = 0;

    public List<string> MicDevices { get; } = new();
    public string SelectedMic { get; private set; } = "";
    public bool IsAvailable { get; private set; }
    public string StatusMessage { get; private set; } = "Initialisiere Whisper...";
    public volatile string DynamicContext = "";

    public event Action<string> OnPttFinished;
    public event Action<string> OnPttPartial;

    public MicPttEngine(string menuDir, string preferredMic = "")
    {
        _waveCallback = OnWaveInCallback;
        _whisperDir = Path.Combine(menuDir, "whisper");
        _whisperExe = Path.Combine(_whisperDir, "whisper-cli.exe");
        string smQ = Path.Combine(_whisperDir, "ggml-small-q5_1.bin");
        string smF = Path.Combine(_whisperDir, "ggml-small.bin");
        _whisperModel = File.Exists(smQ) ? smQ : (File.Exists(smF) ? smF : Path.Combine(_whisperDir, "ggml-base.bin"));
        _recWavPath = Path.Combine(_whisperDir, "ptt_rec.wav");

        RefreshDevices();

        if (!string.IsNullOrWhiteSpace(preferredMic))
            SelectMicDevice(preferredMic);
        else if (MicDevices.Count > 0)
            SelectMicDevice(MicDevices[0]);

        if (!File.Exists(_whisperExe) || !File.Exists(_whisperModel))
        {
            IsAvailable = false;
            StatusMessage = "Whisper fehlt in Menu\\whisper";
            return;
        }
        if (MicDevices.Count == 0)
        {
            IsAvailable = false;
            StatusMessage = "Kein Mikrofon gefunden";
            return;
        }

        IsAvailable = true;
        StatusMessage = $"Whisper Offline bereit ({SelectedMic})";
    }

    public void RefreshDevices()
    {
        MicDevices.Clear();
        uint count = waveInGetNumDevs();
        uint cb = (uint)Marshal.SizeOf<WAVEINCAPSW>();
        for (uint i = 0; i < count; i++)
        {
            if (waveInGetDevCapsW((UIntPtr)i, out var caps, cb) == 0 && !string.IsNullOrWhiteSpace(caps.szPname))
                MicDevices.Add(caps.szPname.Trim());
        }
    }

    public bool SelectMicDevice(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName)) return false;
        // Exact match first, then prefix match (winmm truncates names at 31 chars)
        int idx = MicDevices.FindIndex(d => d.Equals(deviceName, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            idx = MicDevices.FindIndex(d => deviceName.StartsWith(d, StringComparison.OrdinalIgnoreCase) || d.StartsWith(deviceName, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            _selectedDeviceId = (uint)idx;
            SelectedMic = MicDevices[idx];
            if (IsAvailable) StatusMessage = $"Whisper Offline bereit ({SelectedMic})";
            return true;
        }
        return false;
    }

    private void OnWaveInCallback(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2)
    {
        if (uMsg != WIM_DATA || dwParam1 == IntPtr.Zero) return;
        try
        {
            var hdr = Marshal.PtrToStructure<WAVEHDR>(dwParam1);
            int bytes = (int)hdr.dwBytesRecorded;
            if (bytes > 0 && hdr.lpData != IntPtr.Zero)
            {
                byte[] chunk = new byte[bytes];
                Marshal.Copy(hdr.lpData, chunk, 0, bytes);
                lock (_lock)
                {
                    if (_recording && _pcmStream.Length < 16000 * 2 * 20) // max 20s
                        _pcmStream.Write(chunk, 0, bytes);
                }
            }
            lock (_lock)
            {
                if (_recording && _hWaveIn != IntPtr.Zero)
                    waveInAddBuffer(_hWaveIn, dwParam1, (uint)Marshal.SizeOf<WAVEHDR>());
            }
        }
        catch { }
    }

    public void StartPtt(int volumePct)
    {
        if (!IsAvailable || _disposed) return;
        lock (_lock)
        {
            if (_recording) return;
            _pcmStream.SetLength(0);
            _recording = true;
        }

        PlayPttClick(true, volumePct);

        try
        {
            var fmt = new WAVEFORMATEX
            {
                wFormatTag = WAVE_FORMAT_PCM,
                nChannels = 1,
                nSamplesPerSec = 16000,
                wBitsPerSample = 16,
                nBlockAlign = 2,
                nAvgBytesPerSec = 32000,
                cbSize = 0
            };

            int res = waveInOpen(out _hWaveIn, _selectedDeviceId, ref fmt, _waveCallback, IntPtr.Zero, CALLBACK_FUNCTION);
            if (res != 0 || _hWaveIn == IntPtr.Zero)
            {
                lock (_lock) { _recording = false; }
                return;
            }

            uint hdrSize = (uint)Marshal.SizeOf<WAVEHDR>();
            int bufBytes = 3200; // 100ms chunks at 16kHz 16-bit mono
            for (int i = 0; i < 4; i++)
            {
                IntPtr dataPtr = Marshal.AllocHGlobal(bufBytes);
                IntPtr hdrPtr = Marshal.AllocHGlobal((int)hdrSize);
                var hdr = new WAVEHDR { lpData = dataPtr, dwBufferLength = (uint)bufBytes };
                Marshal.StructureToPtr(hdr, hdrPtr, false);
                waveInPrepareHeader(_hWaveIn, hdrPtr, hdrSize);
                waveInAddBuffer(_hWaveIn, hdrPtr, hdrSize);
                _buffers.Add((hdrPtr, dataPtr));
            }
            waveInStart(_hWaveIn);
            OnPttPartial?.Invoke("Aufnahme läuft...");
        }
        catch
        {
            CleanupWaveIn();
        }
    }

    public void StopPtt(int volumePct)
    {
        if (!IsAvailable || _disposed) return;
        byte[] pcmBytes;
        lock (_lock)
        {
            if (!_recording) return;
            _recording = false;
        }

        System.Threading.Thread.Sleep(140);
        PlayPttClick(false, volumePct);
        CleanupWaveIn();

        lock (_lock)
        {
            pcmBytes = _pcmStream.ToArray();
            _pcmStream.SetLength(0);
        }

        if (pcmBytes.Length < 4800) // < 0.15s
        {
            OnPttFinished?.Invoke("");
            return;
        }

        Task.Run(() =>
        {
            string transcript = RunWhisperOnPcm(pcmBytes);
            OnPttFinished?.Invoke(transcript);
        });
    }

    private void CleanupWaveIn()
    {
        IntPtr h = _hWaveIn;
        _hWaveIn = IntPtr.Zero;
        if (h != IntPtr.Zero)
        {
            try { waveInStop(h); } catch { }
            try { waveInReset(h); } catch { }
            uint hdrSize = (uint)Marshal.SizeOf<WAVEHDR>();
            foreach (var (hdrPtr, dataPtr) in _buffers)
            {
                try { waveInUnprepareHeader(h, hdrPtr, hdrSize); } catch { }
                try { Marshal.FreeHGlobal(hdrPtr); } catch { }
                try { Marshal.FreeHGlobal(dataPtr); } catch { }
            }
            _buffers.Clear();
            try { waveInClose(h); } catch { }
        }
    }

    private string RunWhisperOnPcm(byte[] pcm)
    {
        try
        {
                        // Audio normalisieren (hilft enorm bei leiserem Mischpult!) + 120ms Stille davor/danach
            int sampCount = pcm.Length / 2;
            short maxAbs = 1;
            for (int i = 0; i < sampCount; i++)
            {
                short s = BitConverter.ToInt16(pcm, i * 2);
                short a = s == short.MinValue ? short.MaxValue : Math.Abs(s);
                if (a > maxAbs) maxAbs = a;
            }
            byte[] normPcm = new byte[pcm.Length];
            float gain = maxAbs > 300 ? Math.Clamp(25000f / maxAbs, 1.0f, 5.5f) : 1.0f;
            for (int i = 0; i < sampCount; i++)
            {
                short s = BitConverter.ToInt16(pcm, i * 2);
                int scaled = Math.Clamp((int)MathF.Round(s * gain), -32767, 32767);
                Buffer.BlockCopy(BitConverter.GetBytes((short)scaled), 0, normPcm, i * 2, 2);
            }
            byte[] pad = new byte[3840]; // 120ms Stille bei 16kHz 16-bit
            int totalBytes = pad.Length + normPcm.Length + pad.Length;

            using (var fs = new FileStream(_recWavPath, FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + totalBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(16000);
                bw.Write(32000);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(totalBytes);
                bw.Write(pad);
                bw.Write(normPcm);
                bw.Write(pad);
            }

            string outPrefix = Path.Combine(_whisperDir, "ptt_out");
            string outTxtPath = outPrefix + ".txt";
            try { if (File.Exists(outTxtPath)) File.Delete(outTxtPath); } catch { }

            string dyn = (DynamicContext ?? "").Replace("\"", "").Trim();
            string prompt = $"Betriebsfunk Leitstelle Zentrale Wagen Linie Haltestelle Endhaltestelle Betriebshof. {dyn} " +
                            "Jap, alles in Ordnung, alles klar, verstanden, negativ, fahrbereit, kein Problem, gute Fahrt, Kommen, Ende. " +
                            "rote Ampel, Ampel, Stau, Rückstau, Falschparker, Baustelle, Umleitung, Sperrung, Blitzer, Gegenverkehr, Bahnübergang, Glätte, Regen. " +
                            "Vollbremsung, Haltestellenbremse, Warnblinker, Türstörung, Druckluft, Ladekabel, Bordstein, Lackkratzer, Sachschaden, Unfall, Werkstattwagen, Abschleppwagen, Tauschbus, einrücken. " +
                            "Verspätung, Verfrühung, pünktlich, Pause, Wendezeit, Ablöser, Feierabend, Verstärker, Umsteiger, Anschluss, Fahrgäste, Rollstuhl, Schulklasse, Fundsache, Regenschirm, Rucksack, Polizei, Rettungswagen, Kontrolleure, Lagebericht, Briefing.";
            var psi = new ProcessStartInfo
            {
                FileName = _whisperExe,
                Arguments = $"-m \"{_whisperModel}\" -l de -t 4 -bs 5 --no-timestamps -otxt -of \"{outPrefix}\" --prompt \"{prompt}\" -f \"{_recWavPath}\"",
                WorkingDirectory = _whisperDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            using var proc = Process.Start(psi);
            if (proc == null) return "";
            string stdout = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(15000))
            {
                try { proc.Kill(); } catch { }
                return "";
            }

            string rawText = File.Exists(outTxtPath)
                ? File.ReadAllText(outTxtPath, Encoding.UTF8)
                : stdout;
            try { if (File.Exists(outTxtPath)) File.Delete(outTxtPath); } catch { }

            // Whisper-Rauschtags entfernen ([BLANK_AUDIO], (Musik), [Stille], etc.)
            string cleaned = Regex.Replace(rawText ?? "", @"\[[^\]]*\]|\([^\)]*\)", " ");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
            // Typische Whisper-Halluzinationen bei Stille ignorieren
            string low = cleaned.ToLowerInvariant();
            if (low.Contains("untertitel") || low.Contains("vielen dank fürs zuschauen") || low.Contains("amara.org") || low.Length < 2)
                return "";
            return cleaned;
        }
        catch
        {
            return "";
        }
        finally
        {
            try { if (File.Exists(_recWavPath)) File.Delete(_recWavPath); } catch { }
        }
    }

    private static void PlayPttClick(bool open, int volumePct)
    {
        try
        {
            float vol = Math.Clamp(volumePct / 100f, 0.1f, 1f) * 0.35f;
            int sr = 16000;
            int samples = (int)(sr * (open ? 0.045 : 0.055));
            byte[] wav = new byte[44 + samples * 2];
            using var ms = new MemoryStream(wav);
            using var bw = new BinaryWriter(ms);
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + samples * 2);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(sr);
            bw.Write(sr * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(samples * 2);

            var rng = new Random(Environment.TickCount);
            float freq = open ? 1480f : 980f;
            for (int i = 0; i < samples; i++)
            {
                float env = MathF.Sin(MathF.PI * i / samples);
                float tone = MathF.Sin(2f * MathF.PI * freq * i / sr) * 0.45f;
                float click = ((float)rng.NextDouble() * 2f - 1f) * 0.35f;
                float s = Math.Clamp((tone + click) * env * vol, -1f, 1f);
                bw.Write((short)(s * 32767f));
            }
            ms.Position = 0;
            using var sp = new SoundPlayer(ms);
            sp.Play();
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CleanupWaveIn();
        _pcmStream.Dispose();
    }
}
