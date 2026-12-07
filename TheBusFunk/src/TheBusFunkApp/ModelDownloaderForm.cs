using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TheBusFunkApp;

public sealed class ModelDownloaderForm : Form
{
    private readonly string _menuDir;
    private readonly Label _lblInfo;
    private readonly Label _lblStep;
    private readonly Label _lblDetail;
    private readonly ProgressBar _barFile;
    private readonly ProgressBar _barTotal;
    private readonly Button _btnStart;
    private readonly Button _btnClose;
    private CancellationTokenSource _cts;
    private bool _running;

    public bool DownloadedAnything { get; private set; }

    private static readonly (string Name, string HfPath)[] PiperVoices =
    {
        ("de_DE-thorsten-high", "de/de_DE/thorsten/high/de_DE-thorsten-high"),
        ("de_DE-thorsten_emotional-medium", "de/de_DE/thorsten_emotional/medium/de_DE-thorsten_emotional-medium"),
        ("de_DE-mls-medium", "de/de_DE/mls/medium/de_DE-mls-medium"),
        ("de_DE-pavoque-low", "de/de_DE/pavoque/low/de_DE-pavoque-low"),
        ("de_DE-karlsson-low", "de/de_DE/karlsson/low/de_DE-karlsson-low"),
        ("de_DE-kerstin-low", "de/de_DE/kerstin/low/de_DE-kerstin-low"),
        ("de_DE-ramona-low", "de/de_DE/ramona/low/de_DE-ramona-low"),
    };

    public static List<string> GetMissingSummary(string menuDir)
    {
        var missing = new List<string>();
        string piperDir = Path.Combine(menuDir, "piper");
        string voicesDir = Path.Combine(menuDir, "voices");
        string whisperDir = Path.Combine(menuDir, "whisper");
        string llmDir = Path.Combine(menuDir, "llm");

        if (!File.Exists(Path.Combine(piperDir, "piper.exe")))
            missing.Add("Piper Sprach-Engine");

        int missingVoices = PiperVoices.Count(v => !File.Exists(Path.Combine(voicesDir, v.Name + ".onnx")));
        if (missingVoices > 0)
            missing.Add($"{missingVoices} deutsche KI-Stimmen (inkl. 236 MLS-Stimmen)");

        bool hasWhisperBin = File.Exists(Path.Combine(whisperDir, "ggml-small-q5_1.bin"))
                          || File.Exists(Path.Combine(whisperDir, "ggml-small.bin"))
                          || File.Exists(Path.Combine(whisperDir, "ggml-base.bin"));
        if (!File.Exists(Path.Combine(whisperDir, "whisper-cli.exe")) || !hasWhisperBin)
            missing.Add("Whisper Offline-Mikrofon (PTT)");

        if (!File.Exists(Path.Combine(llmDir, "llama-server.exe")) || !File.Exists(Path.Combine(llmDir, "gemma-3-4b-it-Q4_K_M.gguf")))
            missing.Add("Lokale Live-KI (Gemma-3-4B, ~2,4 GB)");

        return missing;
    }

    public static bool HasMissingModels(string menuDir) => GetMissingSummary(menuDir).Count > 0;

    public ModelDownloaderForm(string menuDir)
    {
        _menuDir = menuDir;
        Text = "TheBusFunk – KI-Modelle & Stimmen einrichten";
        Size = new Size(520, 360);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(15, 20, 30);
        ForeColor = Color.FromArgb(241, 245, 249);

        var missing = GetMissingSummary(menuDir);

        Controls.Add(new Label
        {
            Text = "📻 Erst-Einrichtung: Offline-KI & Stimmen",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(245, 158, 11),
            Location = new Point(18, 16),
            AutoSize = true
        });

        _lblInfo = new Label
        {
            Text = "Folgende Offline-Komponenten fehlen noch:\n• " + string.Join("\n• ", missing) +
                   "\n\nAlles wird einmalig direkt in deinen TheBusFunk-Ordner geladen.",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(203, 213, 225),
            Location = new Point(18, 48),
            Size = new Size(468, 130)
        };
        Controls.Add(_lblInfo);

        _lblStep = new Label
        {
            Text = "Bereit zum Herunterladen.",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(56, 189, 248),
            Location = new Point(18, 186),
            Size = new Size(468, 20)
        };
        Controls.Add(_lblStep);

        _barFile = new ProgressBar
        {
            Location = new Point(18, 210),
            Size = new Size(468, 16),
            Minimum = 0,
            Maximum = 100
        };
        Controls.Add(_barFile);

        _lblDetail = new Label
        {
            Text = "Gesamtfortschritt: 0 %",
            UseMnemonic = false,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(18, 232),
            Size = new Size(468, 18)
        };
        Controls.Add(_lblDetail);

        _barTotal = new ProgressBar
        {
            Location = new Point(18, 252),
            Size = new Size(468, 12),
            Minimum = 0,
            Maximum = 100
        };
        Controls.Add(_barTotal);

        _btnStart = new Button
        {
            Text = "⬇️ Jetzt automatisch laden",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(18, 278),
            Size = new Size(235, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.Black,
            Cursor = Cursors.Hand
        };
        _btnStart.FlatAppearance.BorderSize = 0;
        _btnStart.Click += async (_, _) => await RunDownloadsAsync();
        Controls.Add(_btnStart);

        _btnClose = new Button
        {
            Text = "Später",
            Font = new Font("Segoe UI", 9f),
            Location = new Point(376, 278),
            Size = new Size(110, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(45, 53, 72),
            ForeColor = Color.FromArgb(241, 245, 249),
            Cursor = Cursors.Hand
        };
        _btnClose.FlatAppearance.BorderSize = 0;
        _btnClose.Click += (_, _) =>
        {
            if (_running) { _cts?.Cancel(); _btnClose.Enabled = false; _lblStep.Text = "Breche ab..."; }
            else Close();
        };
        Controls.Add(_btnClose);

        FormClosing += (_, e) =>
        {
            if (_running)
            {
                _cts?.Cancel();
                e.Cancel = true;
            }
        };
    }

    private async Task RunDownloadsAsync()
    {
        if (_running) return;
        _running = true;
        _btnStart.Enabled = false;
        _btnClose.Text = "Abbrechen";
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        string piperDir = Path.Combine(_menuDir, "piper");
        string voicesDir = Path.Combine(_menuDir, "voices");
        string whisperDir = Path.Combine(_menuDir, "whisper");
        string llmDir = Path.Combine(_menuDir, "llm");
        string tmpDir = Path.Combine(_menuDir, "_tmp_setup");

        Directory.CreateDirectory(piperDir);
        Directory.CreateDirectory(voicesDir);
        Directory.CreateDirectory(whisperDir);
        Directory.CreateDirectory(llmDir);
        Directory.CreateDirectory(tmpDir);

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromHours(2) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("TheBusFunk-Setup/" + Program.AppVersion);

            var tasks = new List<(string Label, Func<Task> Action)>();

            // 1. Piper Engine
            if (!File.Exists(Path.Combine(piperDir, "piper.exe")))
            {
                tasks.Add(("Piper Sprach-Engine", async () =>
                {
                    string zip = Path.Combine(tmpDir, "piper.zip");
                    await DownloadFileAsync(http, "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip", zip, "Piper TTS Engine", ct);
                    string ext = Path.Combine(tmpDir, "piper_ext");
                    if (Directory.Exists(ext)) Directory.Delete(ext, true);
                    ZipFile.ExtractToDirectory(zip, ext, true);
                    string src = Directory.Exists(Path.Combine(ext, "piper")) ? Path.Combine(ext, "piper") : ext;
                    CopyDirectory(src, piperDir);
                    DownloadedAnything = true;
                }));
            }

            // 2. Piper Voices
            const string hfVoices = "https://huggingface.co/rhasspy/piper-voices/resolve/main";
            foreach (var v in PiperVoices)
            {
                string onnxDst = Path.Combine(voicesDir, v.Name + ".onnx");
                string jsonDst = onnxDst + ".json";
                if (!File.Exists(onnxDst) || !File.Exists(jsonDst))
                {
                    var voice = v;
                    tasks.Add(($"Stimme {voice.Name}", async () =>
                    {
                        if (!File.Exists(jsonDst))
                            await DownloadFileAsync(http, $"{hfVoices}/{voice.HfPath}.onnx.json", jsonDst, $"{voice.Name}.json", ct);
                        if (!File.Exists(onnxDst))
                            await DownloadFileAsync(http, $"{hfVoices}/{voice.HfPath}.onnx", onnxDst, voice.Name, ct);
                        DownloadedAnything = true;
                    }));
                }
            }

            // 3. Whisper CLI + ggml-small-q5_1.bin
            if (!File.Exists(Path.Combine(whisperDir, "whisper-cli.exe")))
            {
                tasks.Add(("Whisper Mikrofon-Engine", async () =>
                {
                    var (wUrl, wName) = await FindGitHubReleaseAssetAsync(
                        http,
                        "https://api.github.com/repos/ggml-org/whisper.cpp/releases?per_page=10",
                        n => n.Equals("whisper-bin-x64.zip", StringComparison.OrdinalIgnoreCase),
                        "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip",
                        "whisper-bin-x64.zip",
                        ct);
                    string zip = Path.Combine(tmpDir, "whisper.zip");
                    await DownloadFileAsync(http, wUrl, zip, wName, ct);
                    string ext = Path.Combine(tmpDir, "whisper_ext");
                    if (Directory.Exists(ext)) Directory.Delete(ext, true);
                    ZipFile.ExtractToDirectory(zip, ext, true);
                    foreach (string f in Directory.GetFiles(ext, "*", SearchOption.AllDirectories))
                        File.Copy(f, Path.Combine(whisperDir, Path.GetFileName(f)), true);
                    DownloadedAnything = true;
                }));
            }

            bool hasWhisperBin = File.Exists(Path.Combine(whisperDir, "ggml-small-q5_1.bin"))
                              || File.Exists(Path.Combine(whisperDir, "ggml-small.bin"))
                              || File.Exists(Path.Combine(whisperDir, "ggml-base.bin"));
            if (!hasWhisperBin)
            {
                tasks.Add(("Whisper Sprachmodell (small-q5_1, ~181 MB)", async () =>
                {
                    await DownloadFileAsync(http,
                        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin",
                        Path.Combine(whisperDir, "ggml-small-q5_1.bin"),
                        "Whisper ggml-small-q5_1.bin", ct);
                    DownloadedAnything = true;
                }));
            }

            // 4. llama-server + Gemma-3-4B-IT
            if (!File.Exists(Path.Combine(llmDir, "llama-server.exe")))
            {
                tasks.Add(("llama.cpp Server (Windows x64)", async () =>
                {
                    SetStep("Ermittle aktuelles llama.cpp Release...");
                    var (lUrl, lName) = await FindGitHubReleaseAssetAsync(
                        http,
                        "https://api.github.com/repos/ggml-org/llama.cpp/releases?per_page=10",
                        n => n.EndsWith("bin-win-cpu-x64.zip", StringComparison.OrdinalIgnoreCase),
                        "https://github.com/ggml-org/llama.cpp/releases/download/b13041/llama-b13041-bin-win-cpu-x64.zip",
                        "llama-b13041-bin-win-cpu-x64.zip",
                        ct);
                    string zip = Path.Combine(tmpDir, "llama.zip");
                    await DownloadFileAsync(http, lUrl, zip, lName, ct);
                    ZipFile.ExtractToDirectory(zip, llmDir, true);
                    DownloadedAnything = true;
                }));
            }

            string gemmaDst = Path.Combine(llmDir, "gemma-3-4b-it-Q4_K_M.gguf");
            if (!File.Exists(gemmaDst))
            {
                tasks.Add(("Gemma-3-4B-IT Live-KI (~2,37 GB)", async () =>
                {
                    await DownloadFileAsync(http,
                        "https://huggingface.co/bartowski/google_gemma-3-4b-it-GGUF/resolve/main/google_gemma-3-4b-it-Q4_K_M.gguf",
                        gemmaDst, "Gemma-3-4B-IT (2,37 GB)", ct);
                    DownloadedAnything = true;
                }));
            }

            int total = Math.Max(1, tasks.Count);
            for (int i = 0; i < tasks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                SetStep($"({i + 1}/{total}) {tasks[i].Label}");
                SetTotalProgress((int)((i * 100.0) / total), $"Schritt {i + 1} von {total}");
                await tasks[i].Action();
            }

            SetTotalProgress(100, "Alle Downloads abgeschlossen!");
            SetStep("✅ Fertig! TheBusFunk startet jetzt mit allen KI-Modellen neu.");
            _barFile.Value = 100;
            _running = false;
            _btnClose.Text = "Fertig";
            _btnClose.Enabled = true;
            await Task.Delay(1200);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (OperationCanceledException)
        {
            SetStep("Download abgebrochen (bereits geladene Dateien bleiben erhalten).");
            _running = false;
            _btnStart.Enabled = true;
            _btnClose.Text = "Schließen";
            _btnClose.Enabled = true;
        }
        catch (Exception ex)
        {
            SetStep("Fehler beim Download – bitte Internetverbindung prüfen.");
            _lblDetail.Text = ex.Message;
            _running = false;
            _btnStart.Enabled = true;
            _btnClose.Text = "Schließen";
            _btnClose.Enabled = true;
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }
    }

    private async Task DownloadFileAsync(HttpClient http, string url, string dstPath, string label, CancellationToken ct)
    {
        string partPath = dstPath + ".part";
        try
        {
            using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            long totalBytes = resp.Content.Headers.ContentLength ?? -1;

            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using (var dst = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                byte[] buf = new byte[81920];
                long readTotal = 0;
                int lastPct = -1;
                DateTime lastUi = DateTime.MinValue;
                int n;
                while ((n = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    readTotal += n;
                    int pct = totalBytes > 0 ? (int)Math.Clamp((readTotal * 100L) / totalBytes, 0, 100) : 0;
                    if (pct != lastPct || (DateTime.UtcNow - lastUi).TotalMilliseconds >= 250)
                    {
                        lastPct = pct;
                        lastUi = DateTime.UtcNow;
                        double mb = readTotal / (1024.0 * 1024.0);
                        string detail = totalBytes > 0
                            ? $"{label}: {mb:0.1} / {totalBytes / (1024.0 * 1024.0):0.1} MB ({pct} %)"
                            : $"{label}: {mb:0.1} MB";
                        BeginInvoke(() =>
                        {
                            _barFile.Value = Math.Clamp(pct, 0, 100);
                            _lblDetail.Text = detail;
                        });
                    }
                }
            }
            if (File.Exists(dstPath)) File.Delete(dstPath);
            File.Move(partPath, dstPath);
        }
        catch
        {
            try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
            throw;
        }
    }

    private static async Task<(string Url, string Name)> FindGitHubReleaseAssetAsync(
        HttpClient http, string apiUrl, Func<string, bool> matcher, string fallbackUrl, string fallbackName, CancellationToken ct)
    {
        try
        {
            string json = await http.GetStringAsync(apiUrl, ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var rel in doc.RootElement.EnumerateArray())
                {
                    if (!rel.TryGetProperty("assets", out var assets)) continue;
                    foreach (var a in assets.EnumerateArray())
                    {
                        string name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                        if (matcher(name))
                        {
                            string url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                            if (!string.IsNullOrEmpty(url)) return (url, name);
                        }
                    }
                }
            }
        }
        catch { }
        return (fallbackUrl, fallbackName);
    }

    private static void CopyDirectory(string srcDir, string dstDir)
    {
        Directory.CreateDirectory(dstDir);
        foreach (string f in Directory.GetFiles(srcDir))
            File.Copy(f, Path.Combine(dstDir, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(srcDir))
            CopyDirectory(d, Path.Combine(dstDir, Path.GetFileName(d)));
    }

    private void SetStep(string text)
    {
        if (InvokeRequired) { BeginInvoke(() => _lblStep.Text = text); return; }
        _lblStep.Text = text;
    }

    private void SetTotalProgress(int pct, string detail)
    {
        if (InvokeRequired) { BeginInvoke(() => { _barTotal.Value = Math.Clamp(pct, 0, 100); _lblDetail.Text = detail; }); return; }
        _barTotal.Value = Math.Clamp(pct, 0, 100);
        _lblDetail.Text = detail;
    }
}
