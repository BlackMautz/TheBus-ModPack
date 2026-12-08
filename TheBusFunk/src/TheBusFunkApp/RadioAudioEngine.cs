using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.SpeechSynthesis;

namespace TheBusFunkApp;

public enum FunkVoiceRole
{
    Leitstelle,
    FahrerMann,
    FahrerFrau,
    EigenerFahrer
}

public sealed class VoiceOption
{
    public string Label { get; init; } = "";
    public string Id { get; init; } = ""; // "piper:<file.onnx>:<speakerId>" or "piper:<file.onnx>:random" or "win:<displayName>"
    public string ModelPath { get; init; } = "";
    public int SpeakerId { get; init; } = -1; // -1 = none/random
    public int NumSpeakers { get; init; } = 1;
    public bool IsPiper { get; init; }
    public override string ToString() => Label;
}

public sealed record WagonVoiceAssignment(
    string ModelPath,
    FunkVoiceRole Role,
    float PitchRatio,
    double RateFactor,
    DateTime AssignedAt,
    int SpeakerId = -1);

public sealed class RadioAudioEngine : IDisposable
{
    private readonly BlockingCollection<(string text, FunkVoiceRole role, double rate, int seed, DispatcherMood mood, int distM, string wagonId, bool forceRole, int delayBeforeMs, Action<string> onPlaybackStart, string speaker)> _queue = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _worker;
    private readonly List<VoiceInformation> _deVoices;
    private readonly List<VoiceInformation> _allVoices;
    private readonly string _piperExe;
    private readonly string _voicesDir;
    private string _mlsModelPath = "";
    private int _mlsNumSpeakers = 0;
    private readonly List<string> _cleanMaleModels = new();
    private readonly List<string> _cleanFemaleModels = new();
    private readonly Dictionary<string, int> _emotionMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _wagonVoiceLock = new();
    private readonly Dictionary<string, WagonVoiceAssignment> _wagonVoices = new(StringComparer.OrdinalIgnoreCase);

    public List<VoiceOption> VoiceOptions { get; } = new();
    public volatile int Volume = 85;
    public volatile bool Muted = false;
    public volatile bool RadioEffect = true;
    public volatile string LeitstelleVoiceId = "";
    public volatile string DriverVoiceId = "";
    public volatile string LastSynthEngine = "Bereit";
    public volatile bool IsSpeaking = false;
    public volatile string ActiveSpeaker = "";

    public RadioAudioEngine(string menuDir)
    {
        _piperExe = Path.Combine(menuDir, "piper", "piper.exe");
        _voicesDir = Path.Combine(menuDir, "voices");

        _allVoices = SpeechSynthesizer.AllVoices.ToList();
        _deVoices = _allVoices.Where(v => v.Language.StartsWith("de", StringComparison.OrdinalIgnoreCase)).ToList();

        LoadVoiceOptions();

        _worker = new Thread(WorkerLoop) { IsBackground = true };
        _worker.Start();
    }

    public void LoadVoiceOptions()
    {
        VoiceOptions.Clear();
        _mlsModelPath = "";
        _mlsNumSpeakers = 0;
        _cleanMaleModels.Clear();
        _cleanFemaleModels.Clear();
        _emotionMap.Clear();

        if (File.Exists(_piperExe) && Directory.Exists(_voicesDir))
        {
            foreach (string onnx in Directory.GetFiles(_voicesDir, "*.onnx").OrderBy(f => f))
            {
                string fileName = Path.GetFileName(onnx);
                string baseName = Path.GetFileNameWithoutExtension(onnx);
                int numSpeakers = 1;
                bool isEmotional = baseName.Contains("emotional", StringComparison.OrdinalIgnoreCase);
                string jsonPath = onnx + ".json";
                if (File.Exists(jsonPath))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath, Encoding.UTF8));
                        if (doc.RootElement.TryGetProperty("num_speakers", out var ns))
                            numSpeakers = ns.GetInt32();
                        if (isEmotional && doc.RootElement.TryGetProperty("speaker_id_map", out var smap) && smap.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in smap.EnumerateObject())
                                if (prop.Value.TryGetInt32(out int eid))
                                    _emotionMap[prop.Name] = eid;
                        }
                    }
                    catch { }
                }

                string pretty = baseName.Replace("de_DE-", "").Replace("_", " ").Replace("-", " ");
                if (pretty.Length > 0) pretty = char.ToUpperInvariant(pretty[0]) + pretty[1..];

                if (isEmotional && numSpeakers > 1)
                {
                    VoiceOptions.Insert(0, new VoiceOption
                    {
                        Label = "Thorsten Emotional (Auto-Stimmung: Locker/Stress/Wütend)",
                        Id = $"piper:{fileName}:mood",
                        ModelPath = onnx,
                        SpeakerId = -1,
                        NumSpeakers = numSpeakers,
                        IsPiper = true
                    });
                }

                if (numSpeakers > 1)
                {
                    if (baseName.Contains("mls", StringComparison.OrdinalIgnoreCase))
                    {
                        _mlsModelPath = onnx;
                        _mlsNumSpeakers = numSpeakers;
                    }
                    VoiceOptions.Add(new VoiceOption
                    {
                        Label = $"{pretty} – Feste Stimme (ID 0–{numSpeakers - 1})",
                        Id = $"piper:{fileName}:custom",
                        ModelPath = onnx,
                        SpeakerId = 0,
                        NumSpeakers = numSpeakers,
                        IsPiper = true
                    });
                    VoiceOptions.Add(new VoiceOption
                    {
                        Label = $"{pretty} (Zufällig aus {numSpeakers} Stimmen)",
                        Id = $"piper:{fileName}:random",
                        ModelPath = onnx,
                        SpeakerId = -1,
                        NumSpeakers = numSpeakers,
                        IsPiper = true
                    });
                }
                else
                {
                    if (!isEmotional && !baseName.Contains("mls", StringComparison.OrdinalIgnoreCase))
                    {
                        if (baseName.Contains("kerstin", StringComparison.OrdinalIgnoreCase) ||
                            baseName.Contains("ramona", StringComparison.OrdinalIgnoreCase) ||
                            baseName.Contains("eva", StringComparison.OrdinalIgnoreCase))
                            _cleanFemaleModels.Add(onnx);
                        else
                            _cleanMaleModels.Add(onnx);
                    }

                    VoiceOptions.Add(new VoiceOption
                    {
                        Label = $"{pretty} (Piper Neural)",
                        Id = $"piper:{fileName}:0",
                        ModelPath = onnx,
                        SpeakerId = 0,
                        NumSpeakers = 1,
                        IsPiper = true
                    });
                }
            }
        }

        // Local Windows OneCore fallback voices
        foreach (var v in (_deVoices.Count > 0 ? _deVoices : _allVoices))
        {
            string shortName = v.DisplayName.Replace("Microsoft ", "").Split('-')[0].Trim();
            string g = v.Gender == VoiceGender.Male ? "Mann" : "Frau";
            VoiceOptions.Add(new VoiceOption
            {
                Label = $"{shortName} (Windows Fallback - {g})",
                Id = "win:" + v.DisplayName,
                IsPiper = false
            });
        }

        // Sensible defaults
        if (string.IsNullOrEmpty(LeitstelleVoiceId))
        {
            var kerstin = VoiceOptions.FirstOrDefault(o => o.Id.Contains("kerstin", StringComparison.OrdinalIgnoreCase));
            var thorsten = VoiceOptions.FirstOrDefault(o => o.Id.Contains("thorsten", StringComparison.OrdinalIgnoreCase));
            LeitstelleVoiceId = (kerstin ?? thorsten ?? VoiceOptions.FirstOrDefault())?.Id ?? "";
        }
        if (string.IsNullOrEmpty(DriverVoiceId))
        {
            var thorsten = VoiceOptions.FirstOrDefault(o => o.Id.Contains("thorsten", StringComparison.OrdinalIgnoreCase));
            var pavoque = VoiceOptions.FirstOrDefault(o => o.Id.Contains("pavoque", StringComparison.OrdinalIgnoreCase));
            DriverVoiceId = (thorsten ?? pavoque ?? VoiceOptions.FirstOrDefault())?.Id ?? "";
        }
    }

    public static string NormalizeWagonId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        // Entferne Klammerzusätze wie "(L023)", "(KOLLEGE)", "(15m)" und Präfix "WAGEN"
        string s = System.Text.RegularExpressions.Regex.Replace(raw, @"\([^)]*\)", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bWAGEN\b", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        var m = System.Text.RegularExpressions.Regex.Match(s, @"\b([A-Za-z0-9]{2,8})\b");
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : s.ToUpperInvariant();
    }

    public void ResetWagonVoices()
    {
        lock (_wagonVoiceLock)
        {
            _wagonVoices.Clear();
        }
    }

    public WagonVoiceAssignment GetOrAssignWagonVoice(string rawWagonId)
    {
        string key = NormalizeWagonId(rawWagonId);
        if (string.IsNullOrEmpty(key)) return null;

        lock (_wagonVoiceLock)
        {
            var now = DateTime.UtcNow;
            string prevModel = null;
            if (_wagonVoices.TryGetValue(key, out var existing))
            {
                if ((now - existing.AssignedAt) < TimeSpan.FromHours(4) && File.Exists(existing.ModelPath))
                    return existing;
                prevModel = existing.ModelPath;
            }

            // Alle sauberen Fahrerstimmen sammeln (thorsten_emotional bleibt exklusiv für die Leitstelle!)
            var allDrivers = new List<(string path, FunkVoiceRole role)>();
            foreach (string mp in _cleanMaleModels) allDrivers.Add((mp, FunkVoiceRole.FahrerMann));
            foreach (string fp in _cleanFemaleModels) allDrivers.Add((fp, FunkVoiceRole.FahrerFrau));
            int h = 23;
            foreach (char c in key) h = (h * 31) + c;

            // Wenn de_DE-mls-medium.onnx (236 echte Stimmen) vorhanden ist -> bevorzugt eine feste MLS-Stimme pro Wagen!
            bool hasMls = !string.IsNullOrEmpty(_mlsModelPath) && _mlsNumSpeakers > 1 && File.Exists(_mlsModelPath);
            if (hasMls && (allDrivers.Count == 0 || (prevModel == null ? (Math.Abs(h) % 100 < 85) : Random.Shared.Next(100) < 85)))
            {
                int spId = prevModel == null ? (Math.Abs(h * 17 + 7) % _mlsNumSpeakers) : Random.Shared.Next(_mlsNumSpeakers);
                double mlsRate = 0.98 + ((Math.Abs(h) % 5) * 0.01);
                var mlsCreated = new WagonVoiceAssignment(_mlsModelPath, FunkVoiceRole.FahrerMann, 1.0f, mlsRate, now, spId);
                _wagonVoices[key] = mlsCreated;
                return mlsCreated;
            }

            if (allDrivers.Count == 0) return null;

            int idx;
            if (prevModel == null)
            {
                idx = Math.Abs(h) % allDrivers.Count;
            }
            else
            {
                // Nach 4 Stunden echter Schichtwechsel -> bevorzugt eine andere Stimme wählen
                var alt = allDrivers.Where(x => !x.path.Equals(prevModel, StringComparison.OrdinalIgnoreCase)).ToList();
                if (alt.Count > 0)
                {
                    var chosenAlt = alt[Random.Shared.Next(alt.Count)];
                    idx = allDrivers.IndexOf(chosenAlt);
                }
                else idx = Random.Shared.Next(allDrivers.Count);
            }

            var chosen = allDrivers[idx];
            int variationSeed = prevModel == null ? Math.Abs(h * 73 + 19) : Random.Shared.Next(0, 10000);
            float pitch = 0.95f + ((variationSeed % 11) * 0.01f); // 0.95x – 1.05x konstant für diesen Wagen
            double rateFactor = 0.97 + (((variationSeed / 11) % 9) * 0.01); // 0.97x – 1.05x konstant

            var created = new WagonVoiceAssignment(chosen.path, chosen.role, pitch, rateFactor, now);
            _wagonVoices[key] = created;
            return created;
        }
    }

    public void Enqueue(string text, FunkVoiceRole role, double rate = 1.0, int seed = 0, DispatcherMood mood = DispatcherMood.Entspannt, int distM = -1, string wagonId = null, bool forceRole = false, int delayBeforeMs = 0, Action<string> onPlaybackStart = null, string speaker = "")
    {
        if (Muted || string.IsNullOrWhiteSpace(text)) return;
        if (_queue.Count >= 6) return;
        _queue.Add((text, role, rate, seed, mood, distM, wagonId ?? "", forceRole, delayBeforeMs, onPlaybackStart, speaker ?? ""));
    }

    private (int speakerId, string label) PickEmotionSpeaker(DispatcherMood mood)
    {
        int Get(string key, int fallback) => _emotionMap.TryGetValue(key, out int id) ? id : fallback;
        return mood switch
        {
            DispatcherMood.Gereizt => Random.Shared.Next(100) < 82
                ? (Get("angry", 1), "Wütend")
                : (Get("disgusted", 2), "Genervt"),
            DispatcherMood.Gestresst => Random.Shared.Next(100) < 55
                ? (Get("surprised", 6), "Hektisch")
                : (Get("neutral", 4), "Gestresst"),
            _ => Random.Shared.Next(100) < 65
                ? (Get("amused", 0), "Locker")
                : (Get("neutral", 4), "Entspannt")
        };
    }

    private void WorkerLoop()
    {
        try
        {
            foreach (var item in _queue.GetConsumingEnumerable(_cts.Token))
            {
                if (Muted) continue;
                try
                {
                    byte[] rawWav = null;
                    WagonVoiceAssignment assignedVoice = null;
                    FunkVoiceRole effRole = item.role;
                    string usedVoice = "";

                    if (item.role is FunkVoiceRole.FahrerMann or FunkVoiceRole.FahrerFrau && File.Exists(_piperExe))
                    {
                        if (!item.forceRole && !string.IsNullOrWhiteSpace(item.wagonId))
                        {
                            assignedVoice = GetOrAssignWagonVoice(item.wagonId);
                        }

                        if (assignedVoice != null)
                        {
                            effRole = assignedVoice.Role;
                            string mName = Path.GetFileNameWithoutExtension(assignedVoice.ModelPath).Replace("de_DE-", "");
                            usedVoice = assignedVoice.SpeakerId >= 0 ? $"MLS #{assignedVoice.SpeakerId}" : mName;
                            string who = !string.IsNullOrWhiteSpace(item.speaker) ? item.speaker : $"Wagen {item.wagonId}";
                            LastSynthEngine = $"Aktiv: {who} → {usedVoice}";
                            rawWav = SynthesizePiperWav(item.text, assignedVoice.ModelPath, assignedVoice.SpeakerId, assignedVoice.RateFactor, item.mood);
                        }
                        else
                        {
                            // Explizite Rolle (z.B. RareEasterEgg) oder Fallback ohne Wagennummer
                            bool hasMls = !string.IsNullOrEmpty(_mlsModelPath) && _mlsNumSpeakers > 1 && File.Exists(_mlsModelPath);
                            if (hasMls && !item.forceRole)
                            {
                                int spId = item.seed > 0 ? (Math.Abs(item.seed) % _mlsNumSpeakers) : Random.Shared.Next(_mlsNumSpeakers);
                                string who = !string.IsNullOrWhiteSpace(item.speaker) ? item.speaker : "Fahrer";
                                usedVoice = $"MLS #{spId}";
                                LastSynthEngine = $"Aktiv: {who} → {usedVoice}";
                                rawWav = SynthesizePiperWav(item.text, _mlsModelPath, spId, item.rate, item.mood);
                            }
                            else
                            {
                                var pool = item.role == FunkVoiceRole.FahrerFrau
                                    ? (_cleanFemaleModels.Count > 0 ? _cleanFemaleModels : _cleanMaleModels)
                                    : (_cleanMaleModels.Count > 0 ? _cleanMaleModels : _cleanFemaleModels);
                                if (pool.Count > 0)
                                {
                                    int idx = item.seed > 0 ? (Math.Abs(item.seed) % pool.Count) : Random.Shared.Next(pool.Count);
                                    string mPath = pool[idx];
                                    string mName = Path.GetFileNameWithoutExtension(mPath).Replace("de_DE-", "");
                                    string who = !string.IsNullOrWhiteSpace(item.speaker) ? item.speaker : "Fahrer";
                                    usedVoice = mName;
                                    LastSynthEngine = $"Aktiv: {who} → {usedVoice}";
                                    rawWav = SynthesizePiperWav(item.text, mPath, -1, item.rate, item.mood);
                                }
                            }
                        }
                    }
                    else
                    {
                        string wantedId = item.role == FunkVoiceRole.Leitstelle ? LeitstelleVoiceId : DriverVoiceId;
                        if (!string.IsNullOrEmpty(wantedId) && wantedId.StartsWith("piper:", StringComparison.OrdinalIgnoreCase) && File.Exists(_piperExe))
                        {
                            string[] parts = wantedId.Split(':');
                            string fileName = parts.Length >= 2 ? parts[1] : "";
                            string spPart = parts.Length >= 3 ? parts[2] : "0";
                            string modelPath = Path.Combine(_voicesDir, fileName);
                            var opt = VoiceOptions.FirstOrDefault(o => o.ModelPath.Equals(modelPath, StringComparison.OrdinalIgnoreCase));
                            int numSp = opt?.NumSpeakers ?? 1;
                            if (File.Exists(modelPath))
                            {
                                int spId = -1;
                                string emoTag = "";
                                if (numSp > 1)
                                {
                                    if (spPart.Equals("mood", StringComparison.OrdinalIgnoreCase))
                                    {
                                        var emo = PickEmotionSpeaker(item.mood);
                                        spId = emo.speakerId;
                                        emoTag = emo.label;
                                    }
                                    else if (spPart.Equals("random", StringComparison.OrdinalIgnoreCase))
                                        spId = Random.Shared.Next(numSp);
                                    else if (int.TryParse(spPart, out int parsed))
                                        spId = Math.Clamp(parsed, 0, numSp - 1);
                                    else
                                        spId = 0;
                                }
                                rawWav = SynthesizePiperWav(item.text, modelPath, spId, item.rate, item.mood);
                                if (rawWav != null)
                                {
                                    string who = item.role == FunkVoiceRole.Leitstelle ? "Leitstelle" : "Eigener Fahrer";
                                    usedVoice = !string.IsNullOrEmpty(emoTag)
                                        ? $"Thorsten {emoTag}"
                                        : (numSp > 1 ? $"MLS #{spId}" : (opt?.Label ?? fileName));
                                    LastSynthEngine = $"Aktiv: {who} → {usedVoice}";
                                }
                            }
                        }
                        else if (!string.IsNullOrEmpty(wantedId) && wantedId.StartsWith("win:", StringComparison.OrdinalIgnoreCase))
                        {
                            rawWav = SynthesizeWindowsWavAsync(item.text, item.role, wantedId[4..], item.rate).GetAwaiter().GetResult();
                            usedVoice = "Windows";
                            LastSynthEngine = "Windows Fallback";
                        }
                        else
                        {
                            var opt = VoiceOptions.FirstOrDefault();
                            if (opt != null && opt.IsPiper && File.Exists(_piperExe) && File.Exists(opt.ModelPath))
                            {
                                int spId = opt.Id.EndsWith(":mood", StringComparison.OrdinalIgnoreCase)
                                    ? PickEmotionSpeaker(item.mood).speakerId
                                    : (opt.NumSpeakers > 1 ? Math.Max(0, opt.SpeakerId) : -1);
                                rawWav = SynthesizePiperWav(item.text, opt.ModelPath, spId, item.rate, item.mood);
                                if (rawWav != null) { usedVoice = opt.Label; LastSynthEngine = $"Piper ({opt.Label})"; }
                            }
                        }
                    }

                    if (rawWav == null || rawWav.Length < 44)
                    {
                        rawWav = SynthesizeWindowsWavAsync(item.text, item.role, "", item.rate).GetAwaiter().GetResult();
                        usedVoice = "Windows";
                        LastSynthEngine = "Windows Fallback";
                    }

                    if (rawWav == null || rawWav.Length < 44) continue;
                    // Feste Stimmhöhen-Variation pro KI-Wagen aus WagonVoiceAssignment (4h konstant!)
                    float pitchRatio = assignedVoice != null
                        ? assignedVoice.PitchRatio
                        : ((effRole is FunkVoiceRole.FahrerMann or FunkVoiceRole.FahrerFrau && item.seed > 0)
                            ? 0.94f + ((Math.Abs(item.seed * 37) % 13) * 0.01f)
                            : 1.0f);
                    byte[] processed = ApplyRadioDsp(rawWav, effRole, item.distM, pitchRatio);
                                        if (item.delayBeforeMs > 0)
                    {
                        for (int w = 0; w < item.delayBeforeMs && !_cts.IsCancellationRequested; w += 100)
                            Thread.Sleep(Math.Min(100, item.delayBeforeMs - w));
                    }
                    if (_cts.IsCancellationRequested) break;
                    FunkDebugLog.Write("TTS", $"role={effRole} wagon={item.wagonId} delay={item.delayBeforeMs}ms pitch={pitchRatio:0.00} rawBytes={rawWav.Length} dspBytes={processed.Length} piperTxt=\"{HumanizeForPiper(item.text)}\"");
                    item.onPlaybackStart?.Invoke(usedVoice);
                    using var ms = new MemoryStream(processed);
                    using var sp = new SoundPlayer(ms);
                    IsSpeaking = true; ActiveSpeaker = item.speaker;
                    try { sp.PlaySync(); } finally { IsSpeaking = false; ActiveSpeaker = ""; }
                    Thread.Sleep(750);
                }
                catch { }
            }
        }
        catch (OperationCanceledException) { }
    }

    private static string HumanizeForPiper(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;

        // 1. Unsichtbare / fremde Unicode-Zeichen aus Map-Haltestellen entfernen (z.B. U+3164 Hangul Filler auf Wegberg!)
        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ||
                "äöüÄÖÜß .,!?:;-–—()".IndexOf(c) >= 0)
            {
                sb.Append(c);
            }
            else if (c == '/' || c == '\\' || c == '_')
            {
                sb.Append(' ');
            }
            // Alle anderen (z.B. U+3164 Hangul Filler, Zero-Width-Spaces, Emojis, CJK) komplett ignorieren!
        }

        string s = sb.ToString()
            .Replace(" – ", ", ")
            .Replace(" - ", ", ")
            .Replace("…", "... ")
            .Replace("Hbf", "Hauptbahnhof")
            .Replace("HBF", "Hauptbahnhof")
            .Replace("Bhf", "Bahnhof")
            
            .Replace("MG ", "Mönchengladbach ")
            .Replace("S+U ", "S und U ")
            .Replace("TXL", "T X L")
                        .Replace("SEV", "S E V")
            .Replace("ZOB", "Z O B")
            .Replace("VHS", "V H S")
            .Replace("km/h", "Kilometer pro Stunde").Replace("km h", "Kilometer pro Stunde")
            .Replace("%", " Prozent")
            .Replace("ca.", "zirka")
            
            .Replace("z. B.", "zum Beispiel")
            .Replace("z.B.", "zum Beispiel");

        // "U " am Wortanfang -> "U-Bahnhof ", "min" -> "Minuten", Linien-Kürzel wie "EK2" / "SB8" sauber buchstabieren
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bU\s+(?=[A-ZÄÖÜ])", "U-Bahnhof ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bmin\.?\b", "Minuten", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\b([A-Z]{2,3})(\d{1,2})\b", m =>
        {
            string letters = string.Join(" ", m.Groups[1].Value.ToCharArray());
            string num = m.Groups[2].Value == "2" ? "zwo" : m.Groups[2].Value;
            return $"{letters} {num}";
        });

        // Mehrfache Leerzeichen glätten
                s = System.Text.RegularExpressions.Regex.Replace(s, @"\b(\d)(\d)(\d)(\d)\b", m =>
        {
            if (m.Value.StartsWith("202")) return m.Value;
            string D(string x) => x switch
            {
                "0" => "null", "1" => "eins", "2" => "zwo", "3" => "drei", "4" => "vier",
                "5" => "fünf", "6" => "sechs", "7" => "sieben", "8" => "acht", "9" => "neun", _ => x
            };
            return $"{D(m.Groups[1].Value)} {D(m.Groups[2].Value)}, {D(m.Groups[3].Value)} {D(m.Groups[4].Value)}";
        });

        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s*[.!?,]+\s*(Ende|Kommen)\s*[.!]?$", ", $1.", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bStr\.?(?=\s|$|,)", "Straße");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bAbzw\.?", "Abzweig", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bbzw\.", "beziehungsweise", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                s = System.Text.RegularExpressions.Regex.Replace(s, @"\b(Wagen|hier|ist|an|auf)\s+(\d)(\d)(\d)\b", m =>
        {
            string D(string x) => x switch
            {
                "0" => "null", "1" => "eins", "2" => "zwo", "3" => "drei", "4" => "vier",
                "5" => "fünf", "6" => "sechs", "7" => "sieben", "8" => "acht", "9" => "neun", _ => x
            };
            return $"{m.Groups[1].Value} {D(m.Groups[2].Value)} {D(m.Groups[3].Value)} {D(m.Groups[4].Value)}";
        }, System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        while (s.Contains("  ")) s = s.Replace("  ", " ");
        return s.Trim();
    }

    private byte[] SynthesizePiperWav(string text, string modelPath, int speakerId, double rate, DispatcherMood mood)
    {
        string tmpDir = Path.Combine(Path.GetDirectoryName(_piperExe) ?? _voicesDir, "_tmp");
        Directory.CreateDirectory(tmpDir);
        string tmpWav = Path.Combine(tmpDir, $"tbfunk_{Guid.NewGuid():N}.wav");
        try
        {
            bool isMls = modelPath.Contains("mls", StringComparison.OrdinalIgnoreCase);
            double jitter = (Random.Shared.NextDouble() * 0.04) - 0.02;
            // MLS nutzt zwingend sein eigenes 0.333/0.333 aus der .onnx.json (sonst halluziniert VITS Geräusche!)
            double lenScale = isMls
                ? Math.Clamp(0.92 + jitter, 0.88, 0.98)
                : Math.Clamp((1.0 / Math.Clamp(rate, 0.88, 1.18)) + jitter, 0.82, 1.15);

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string spArg = speakerId >= 0 ? $" --speaker {speakerId}" : "";
            string noiseArgs = isMls
                ? "" // exakt die trainierten 0.333 / 0.333 aus de_DE-mls-medium.onnx.json verwenden!
                : $" --noise_scale {(mood == DispatcherMood.Gereizt ? 0.74 : 0.68).ToString("0.00", inv)} --noise_w 0.80";
            double sentSilence = mood == DispatcherMood.Gestresst ? 0.18 : 0.25;
            string args = $"--model \"{modelPath}\"{spArg}" +
                          $" --length_scale {lenScale.ToString("0.00", inv)}" +
                          noiseArgs +
                          $" --sentence_silence {sentSilence.ToString("0.00", inv)}" +
                          $" --output_file \"{tmpWav}\"";

            var psi = new ProcessStartInfo
            {
                FileName = _piperExe,
                Arguments = args,
                WorkingDirectory = Path.GetDirectoryName(_piperExe),
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardInputEncoding = new UTF8Encoding(false)
            };

            using var proc = Process.Start(psi);
            if (proc == null) return null;
            string piperInput = HumanizeForPiper(text);
            if (isMls)
            {
                // MLS wurde auf langen Einzelsätzen trainiert: mittlere Punkte/Gedankenstriche -> Kommas,
                // damit Piper alles in einem einzigen sauberen Durchgang spricht (kein Nuscheln im 2. Satz!).
                piperInput = System.Text.RegularExpressions.Regex.Replace(piperInput, @"\s*[–—-]\s+", ", ");
                piperInput = System.Text.RegularExpressions.Regex.Replace(piperInput, @"[.!]+(?=\s+\S)", ",");
                piperInput = System.Text.RegularExpressions.Regex.Replace(piperInput, @",\s*,+", ",");
            }
            proc.StandardInput.WriteLine(piperInput);
            proc.StandardInput.Close();
            if (!proc.WaitForExit(12000))
            {
                try { proc.Kill(); } catch { }
                return null;
            }
            if (File.Exists(tmpWav) && new FileInfo(tmpWav).Length > 44)
                return File.ReadAllBytes(tmpWav);
            return null;
        }
        finally
        {
            try { if (File.Exists(tmpWav)) File.Delete(tmpWav); } catch { }
        }
    }

    private async Task<byte[]> SynthesizeWindowsWavAsync(string text, FunkVoiceRole role, string preferredDisplayName, double rate)
    {
        using var synth = new SpeechSynthesizer();
        var pool = _deVoices.Count > 0 ? _deVoices : _allVoices;
        VoiceInformation v = null;
        if (!string.IsNullOrEmpty(preferredDisplayName))
            v = pool.FirstOrDefault(x => x.DisplayName.Equals(preferredDisplayName, StringComparison.OrdinalIgnoreCase));
        if (v == null && pool.Count > 0)
        {
            bool wantMale = role is FunkVoiceRole.FahrerMann or FunkVoiceRole.EigenerFahrer;
            v = pool.FirstOrDefault(x => (x.Gender == VoiceGender.Male) == wantMale) ?? pool[0];
        }
        if (v != null) synth.Voice = v;
        synth.Options.SpeakingRate = Math.Clamp(rate, 0.85, 1.25);

        using var stream = await synth.SynthesizeTextToStreamAsync(text);
        byte[] buf = new byte[stream.Size];
        await stream.ReadAsync(buf.AsBuffer(), (uint)buf.Length, Windows.Storage.Streams.InputStreamOptions.None);
        return buf;
    }

    private byte[] ApplyRadioDsp(byte[] wav, FunkVoiceRole role, int distM = -1, float pitchRatio = 1.0f)
    {
        bool isLeitstelle = role == FunkVoiceRole.Leitstelle;
        bool isMovingBus = role is FunkVoiceRole.FahrerMann or FunkVoiceRole.FahrerFrau;

        int sampleRate = 22050;
        short channels = 1;
        short bitsPerSample = 16;
        int dataOffset = -1;
        int dataLen = 0;

        int pos = 12;
        while (pos + 8 <= wav.Length)
        {
            string id = Encoding.ASCII.GetString(wav, pos, 4);
            int size = BitConverter.ToInt32(wav, pos + 4);
            if (id == "fmt " && pos + 24 <= wav.Length)
            {
                channels = BitConverter.ToInt16(wav, pos + 10);
                sampleRate = BitConverter.ToInt32(wav, pos + 12);
                bitsPerSample = BitConverter.ToInt16(wav, pos + 22);
            }
            else if (id == "data")
            {
                dataOffset = pos + 8;
                dataLen = Math.Min(size, wav.Length - dataOffset);
                break;
            }
            pos += 8 + size + (size & 1);
        }

        if (dataOffset < 0 || bitsPerSample != 16 || dataLen <= 0) return wav;

        int frameCount = dataLen / (2 * channels);
        float[] mono = new float[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            int idx = dataOffset + i * 2 * channels;
            short s = BitConverter.ToInt16(wav, idx);
            mono[i] = s / 32768f;
        }

        // Dezentes Resampling für individuelle Stimmfarbe je KI-Kollege (ohne Stottern!)
        if (MathF.Abs(pitchRatio - 1.0f) > 0.005f && mono.Length > 100)
        {
            int newLen = Math.Max(100, (int)(mono.Length / pitchRatio));
            float[] resampled = new float[newLen];
            for (int i = 0; i < newLen; i++)
            {
                float srcPos = i * pitchRatio;
                int i0 = (int)srcPos;
                int i1 = Math.Min(mono.Length - 1, i0 + 1);
                float frac = srcPos - i0;
                resampled[i] = mono[i0] * (1f - frac) + mono[i1] * frac;
            }
            mono = resampled;
        }

                float maxIn = 0.01f;
        for (int i = 0; i < mono.Length; i++) { float a = MathF.Abs(mono[i]); if (a > maxIn) maxIn = a; }
        float normGain = Math.Clamp(0.88f / maxIn, 0.8f, 3.2f);
        for (int i = 0; i < mono.Length; i++) mono[i] *= normGain;
        float volScale = Math.Clamp(Volume / 100f, 0f, 1f) * 2.4f;
        var rng = new Random(Environment.TickCount ^ frameCount);

        int quality = 0;
        if (RadioEffect)
        {
                        if (isMovingBus && distM >= 0)
                quality = distM < 500 ? 0 : (distM < 1150 ? 1 : 2);
            else if (!isMovingBus && distM >= 0)
                quality = distM < 2500 ? 0 : (distM < 5500 ? 1 : 2);
            else
            {
                int roll = rng.Next(100);
                if (isMovingBus) quality = roll < 75 ? 0 : (roll < 95 ? 1 : 2);
                else quality = roll < 92 ? 0 : 1;
            }

            string distInfo = distM >= 0 ? (distM >= 1000 ? $" ({(distM / 1000.0):0.1}km)" : $" ({distM}m)") : "";
            string qTag = (quality == 0 ? "Empfang: Gut" : (quality == 1 ? "Empfang: Mittel" : "Empfang: Schwach")) + distInfo;
            if (!string.IsNullOrEmpty(LastSynthEngine))
            {
                int cut = LastSynthEngine.IndexOf(" | Empfang:", StringComparison.Ordinal);
                string baseEng = cut >= 0 ? LastSynthEngine[..cut] : LastSynthEngine;
                LastSynthEngine = $"{baseEng} | {qTag}";
            }
        }

        int preSamples = (int)(sampleRate * 0.14);
        int postSamples = (int)(sampleRate * 0.55);
        float[] full = new float[preSamples + mono.Length + postSamples];

        if (RadioEffect)
        {
            // 1. Echter trockener PTT-Taster-Impuls + kurzer Traeger-Start (noch vor dem Lautsprecher-Filter!)
            int thumpLen = Math.Min(preSamples, (int)(sampleRate * 0.014));
            for (int i = 0; i < thumpLen; i++)
            {
                float t = (float)i / sampleRate;
                float n = (float)rng.NextDouble() * 2f - 1f;
                full[i] = MathF.Exp(-t * 360f) * (n * 0.28f + MathF.Sin(2f * MathF.PI * 320f * t) * 0.22f);
            }
            int sqOpenStart = (int)(sampleRate * 0.015);
            int sqOpenLen = (int)(sampleRate * 0.028);
            for (int i = 0; i < sqOpenLen && sqOpenStart + i < preSamples; i++)
            {
                float env = 1f - (float)i / sqOpenLen;
                full[sqOpenStart + i] += ((float)rng.NextDouble() * 2f - 1f) * 0.06f * env;
            }

            // 2. Sprache leicht vorkomprimieren (wie Funkmikrofon-Limiter) und in full[] kopieren
            float agcEnv = 0.06f;
            float hiss = quality == 0 ? 0.0018f : (quality == 1 ? 0.0055f : 0.012f);
            for (int i = 0; i < mono.Length; i++)
            {
                float x = mono[i];
                float ax = MathF.Abs(x);
                agcEnv += (ax > agcEnv ? 0.018f : 0.0012f) * (ax - agcEnv);
                float gain = Math.Clamp(0.24f / (agcEnv + 0.055f), 0.75f, 1.85f);
                float carrier = ((float)rng.NextDouble() * 2f - 1f) * hiss;
                full[preSamples + i] = x * gain + carrier;
            }

            // 3. Echte Rauschsperre ("Kschk!") beim Loslassen + mechanischer Aus-Klick
            int tailStart = preSamples + mono.Length + (int)(sampleRate * 0.018);
            int tailLen = (int)(sampleRate * 0.052);
            for (int i = 0; i < tailLen && tailStart + i < full.Length; i++)
            {
                float envT = MathF.Sin(MathF.PI * i / tailLen);
                full[tailStart + i] += ((float)rng.NextDouble() * 2f - 1f) * (quality == 2 ? 0.14f : 0.08f) * envT;
            }
            int relStart = tailStart + tailLen + (int)(sampleRate * 0.005);
            for (int i = 0; i < thumpLen && relStart + i < full.Length; i++)
            {
                float t = (float)i / sampleRate;
                float n = (float)rng.NextDouble() * 2f - 1f;
                full[relStart + i] += MathF.Exp(-t * 420f) * (n * 0.22f + MathF.Sin(2f * MathF.PI * 260f * t) * 0.16f);
            }

            // 4. GESAMTES SIGNAL (Klick + Rauschen + Sprache + Squelch) durch steilen 24dB Funklautsprecher-Filter!
            static (float b0, float b1, float b2, float a1, float a2) MakeHp(float fc, float q, float sr)
            {
                float w0 = 2f * MathF.PI * fc / sr, cw = MathF.Cos(w0), al = MathF.Sin(w0) / (2f * q), a0 = 1f + al;
                return ((1f + cw) / 2f / a0, -(1f + cw) / a0, (1f + cw) / 2f / a0, (-2f * cw) / a0, (1f - al) / a0);
            }
            static (float b0, float b1, float b2, float a1, float a2) MakeLp(float fc, float q, float sr)
            {
                float w0 = 2f * MathF.PI * fc / sr, cw = MathF.Cos(w0), al = MathF.Sin(w0) / (2f * q), a0 = 1f + al;
                return ((1f - cw) / 2f / a0, (1f - cw) / a0, (1f - cw) / 2f / a0, (-2f * cw) / a0, (1f - al) / a0);
            }
            static (float b0, float b1, float b2, float a1, float a2) MakePeak(float fc, float q, float db, float sr)
            {
                float A = MathF.Pow(10f, db / 40f), w0 = 2f * MathF.PI * fc / sr, cw = MathF.Cos(w0), al = MathF.Sin(w0) / (2f * q);
                float a0 = 1f + al / A;
                return ((1f + al * A) / a0, (-2f * cw) / a0, (1f - al * A) / a0, (-2f * cw) / a0, (1f - al / A) / a0);
            }

            float hpFc = quality == 0 ? 420f : (quality == 1 ? 470f : 530f);
            float lpFc = quality == 0 ? 2550f : (quality == 1 ? 2250f : 1950f);
            var hp1 = MakeHp(hpFc, 0.707f, sampleRate);
            var hp2 = MakeHp(hpFc, 0.707f, sampleRate);
            var lp1 = MakeLp(lpFc, 0.707f, sampleRate);
            var lp2 = MakeLp(lpFc, 0.707f, sampleRate);
            var pk = MakePeak(1550f, 1.25f, 5.5f, sampleRate);

            float[] z1 = new float[5], z2 = new float[5];
            static float Bq(float x, (float b0, float b1, float b2, float a1, float a2) c, ref float s1, ref float s2)
            {
                float y = c.b0 * x + s1;
                s1 = c.b1 * x - c.a1 * y + s2;
                s2 = c.b2 * x - c.a2 * y;
                return y;
            }

            float fadeFreq = 0.65f + (float)rng.NextDouble() * 0.8f;
            float fadePhase = (float)(rng.NextDouble() * Math.PI * 2.0);
            for (int i = 0; i < full.Length; i++)
            {
                float s = full[i];
                s = Bq(s, hp1, ref z1[0], ref z2[0]);
                s = Bq(s, hp2, ref z1[1], ref z2[1]);
                s = Bq(s, lp1, ref z1[2], ref z2[2]);
                s = Bq(s, lp2, ref z1[3], ref z2[3]);
                s = Bq(s, pk,  ref z1[4], ref z2[4]);
                s = MathF.Tanh(s * 1.25f) * 0.92f;
                if (quality >= 1)
                {
                    float depth = quality == 1 ? 0.12f : 0.28f;
                    s *= 1f - depth * (0.5f + 0.5f * MathF.Sin(2f * MathF.PI * fadeFreq * i / sampleRate + fadePhase));
                }
                full[i] = s;
            }
        }
        else
        {
            Array.Copy(mono, 0, full, preSamples, mono.Length);
        }

        int outDataLen = full.Length * 2;
        byte[] outWav = new byte[44 + outDataLen];
        using var ms = new MemoryStream(outWav);
        using var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + outDataLen);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(outDataLen);

        for (int i = 0; i < full.Length; i++)
        {
            float s = Math.Clamp(full[i] * volScale, -1f, 1f);
            bw.Write((short)(s * 32767f));
        }
        return outWav;
    }

    public void Dispose()
    {
        _cts.Cancel();
        _queue.CompleteAdding();
    }
}
