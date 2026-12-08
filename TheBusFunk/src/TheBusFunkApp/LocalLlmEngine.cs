using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TheBusFunkApp;

public sealed class LocalLlmEngine : IDisposable
{
    private const int Port = 38470;
    private static readonly string BaseUrl = $"http://127.0.0.1:{Port}";

    private readonly string _llmDir;
    private readonly string _serverExe;
    private readonly string _modelPath;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly SemaphoreSlim _genLock = new(1, 1);
    private readonly object _bgLock = new();
    private CancellationTokenSource _bgCts;
    private volatile int _priorityWaiting;
    private readonly List<(string role, string content)> _micHistory = new();
    private readonly List<string> _lastLeitstelleCalls = new();
    private DateTime _lastOpenMicUtc = DateTime.MinValue;
    private DateTime _lastDeadZoneUtc = DateTime.MinValue;
    private readonly List<int> _topicBag = new();
    private int _lastTopicIdx = -1;
    private readonly List<int> _lsTopicBag = new();
    private int _lastLsTopicIdx = -1;

    private Process _proc;
    private bool _disposed;

    private static string Pick(params string[] items) => items[Random.Shared.Next(items.Length)];

    public bool IsInstalled => File.Exists(_serverExe) && File.Exists(_modelPath);
    public bool IsPlayerPriorityActive => _priorityWaiting > 0;

    public string ModelLabel
    {
        get
        {
            if (string.IsNullOrEmpty(_modelPath)) return "Lokal-KI";
            string fn = Path.GetFileNameWithoutExtension(_modelPath).ToLowerInvariant();
            if (fn.Contains("gemma") && fn.Contains("4") && fn.Contains("e4b")) return "Gemma-4-E4B";
            if (fn.Contains("gemma") && fn.Contains("4") && fn.Contains("e2b")) return "Gemma-4-E2B";
            if (fn.Contains("gemma") && fn.Contains("12b")) return "Gemma-3-12B";
            if (fn.Contains("gemma")) return "Gemma-3-4B";
            if (fn.Contains("qwen3")) return "Qwen3-4B";
            if (fn.Contains("qwen") && fn.Contains("3b")) return "Qwen2.5-3B";
            return "Lokal-KI";
        }
    }

    public volatile bool IsReady;
    public volatile bool IsGenerating;
    private long _genStartTick;
    public long GeneratingMs => IsGenerating && _genStartTick > 0 ? Math.Max(0, Environment.TickCount64 - _genStartTick) : 0;
    public volatile string Status = "Aus";

    public LocalLlmEngine(string menuDir)
    {
        _llmDir = Path.Combine(menuDir, "llm");
        _serverExe = Path.Combine(_llmDir, "llama-server.exe");

        string gemma4 = Directory.Exists(_llmDir) ? Directory.GetFiles(_llmDir, "*gemma*4*.gguf").OrderByDescending(f => f).FirstOrDefault() : null;
        string gemma12 = Directory.Exists(_llmDir) ? Directory.GetFiles(_llmDir, "*gemma*12b*.gguf").FirstOrDefault() : null;
        string qwen3 = Directory.Exists(_llmDir) ? Directory.GetFiles(_llmDir, "*qwen3*.gguf").FirstOrDefault() : null;
        string gemma = Path.Combine(_llmDir, "gemma-3-4b-it-Q4_K_M.gguf");
        string qwen3b = Path.Combine(_llmDir, "qwen2.5-3b-instruct-q4_k_m.gguf");

        if (!string.IsNullOrEmpty(gemma4) && File.Exists(gemma4)) _modelPath = gemma4;
        else if (!string.IsNullOrEmpty(gemma12) && File.Exists(gemma12)) _modelPath = gemma12;
        else if (!string.IsNullOrEmpty(qwen3) && File.Exists(qwen3)) _modelPath = qwen3;
        else if (File.Exists(gemma)) _modelPath = gemma;
        else if (File.Exists(qwen3b)) _modelPath = qwen3b;
        else if (Directory.Exists(_llmDir))
        {
            var any = Directory.GetFiles(_llmDir, "*.gguf");
            _modelPath = any.Length > 0 ? any[0] : gemma;
        }
        else _modelPath = gemma;
    }

    public void SetEnabled(bool enabled)
    {
        if (_disposed) return;
        if (!enabled)
        {
            StopServer();
            Status = "Aus";
            return;
        }
        if (!IsInstalled)
        {
            Status = "Nicht installiert (Menu\\llm)";
            return;
        }
        if (_proc != null && !_proc.HasExited) return;

        Status = "Lade KI-Modell...";
        IsReady = false;

        Task.Run(async () =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _serverExe,
                    Arguments = $"-m \"{_modelPath}\" --host 127.0.0.1 --port {Port} -c 4096 -np 2 -t 3 -ngl 0 --reasoning-budget 0 --log-disable",
                    WorkingDirectory = _llmDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                _proc = Process.Start(psi);
                if (_proc != null)
                {
                    try { _proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                }

                for (int i = 0; i < 50 && !_disposed; i++)
                {
                    if (_proc == null || _proc.HasExited) break;
                    try
                    {
                        using var resp = await _http.GetAsync($"{BaseUrl}/health");
                        if (resp.IsSuccessStatusCode)
                        {
                            IsReady = true;
                            FunkDebugLog.Write("LLM_BOOT", $"model={_modelPath} args={psi.Arguments}");
                            Status = $"Bereit ({ModelLabel} Offline)";
                            return;
                        }
                    }
                    catch { }
                    await Task.Delay(500);
                }
                if (!IsReady) Status = "KI-Start fehlgeschlagen (Fallback aktiv)";
            }
            catch (Exception ex)
            {
                Status = $"KI-Fehler: {ex.Message}";
                IsReady = false;
            }
        });
    }

    public void StopServer()
    {
        IsReady = false;
        var p = _proc;
        _proc = null;
        if (p != null)
        {
            try { if (!p.HasExited) p.Kill(true); } catch { }
            try { p.Dispose(); } catch { }
        }
    }

    public void RememberLeitstelleCall(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        lock (_micHistory)
        {
            _lastLeitstelleCalls.Add(text);
            while (_lastLeitstelleCalls.Count > 2)
                _lastLeitstelleCalls.RemoveAt(0);
        }
    }

    private async Task<string> ChatMessagesAsync(
        List<object> messages, int maxTokens, double temp, bool isPriority = false, bool allowDu = true)
    {
        if (!IsReady || _disposed) return null;

        if (isPriority)
        {
            Interlocked.Increment(ref _priorityWaiting);
            lock (_bgLock) { try { _bgCts?.Cancel(); } catch { } }
        }
        else if (_priorityWaiting > 0)
        {
            return null;
        }

        bool acquired = false;
        CancellationTokenSource localBgCts = null;
        try
        {
            acquired = await _genLock.WaitAsync(isPriority ? 40000 : 45000);
            if (!acquired) { FunkDebugLog.Write("LLM_SKIP", $"lock timeout prio={isPriority}"); return null; }
            if (!isPriority && _priorityWaiting > 0) return null;

            CancellationToken ct = CancellationToken.None;
            if (!isPriority)
            {
                localBgCts = new CancellationTokenSource();
                lock (_bgLock) { _bgCts = localBgCts; }
                ct = localBgCts.Token;
            }

            bool isGemma = _modelPath != null && _modelPath.Contains("gemma", StringComparison.OrdinalIgnoreCase);
            var payload = new
            {
                model = isGemma ? "gemma" : "local",
                messages,
                temperature = isGemma ? 0.35 : temp,
                top_p = 0.85,
                repeat_penalty = isGemma ? 1.00 : 1.03,
                max_tokens = maxTokens,
                cache_prompt = true,
                id_slot = isPriority ? 0 : 1,
                reasoning_budget = 0,
                chat_template_kwargs = new { enable_thinking = false },
                stop = new[] { "###", "\nFahrer:", "\nLeitstelle:" }
            };
                        IsGenerating = true;
            Interlocked.Exchange(ref _genStartTick, Environment.TickCount64);
            var swLlm = Stopwatch.StartNew();
            string json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await _http.PostAsync($"{BaseUrl}/v1/chat/completions", content, ct);
            if (!resp.IsSuccessStatusCode)
            {
                string errBody = "";
                try { errBody = await resp.Content.ReadAsStringAsync(ct); } catch { }
                FunkDebugLog.Write("LLM_HTTP", $"status={(int)resp.StatusCode} ms={swLlm.ElapsedMilliseconds} body={errBody}");
                return null;
            }
            string body = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            var choice = doc.RootElement.GetProperty("choices")[0];
            string finishReason = choice.TryGetProperty("finish_reason", out var fr) ? (fr.GetString() ?? "?") : "?";
            string txt = choice.GetProperty("message").GetProperty("content").GetString();
            string cleaned = CleanOutput(txt, forceDu: allowDu);
            FunkDebugLog.Write("LLM", $"ms={swLlm.ElapsedMilliseconds} prio={isPriority} maxTok={maxTokens} finish={finishReason} raw=\"{txt}\" clean=\"{cleaned}\"");
            return cleaned;
        }
        catch (Exception ex)
        {
            FunkDebugLog.Write("LLM_ERR", $"{ex.GetType().Name}: {ex.Message}");
            return null;
        }
        finally
        {
            IsGenerating = false;
            Interlocked.Exchange(ref _genStartTick, 0);
            if (localBgCts != null)
            {
                lock (_bgLock) { if (_bgCts == localBgCts) _bgCts = null; }
                try { localBgCts.Dispose(); } catch { }
            }
            if (acquired) _genLock.Release();
            if (isPriority) Interlocked.Decrement(ref _priorityWaiting);
        }
    }

    private Task<string> ChatAsync(string systemPrompt, string userPrompt, int maxTokens, double temp, bool isPriority = false, bool allowDu = true)
    {
        var msgs = new List<object>
        {
            new { role = "system", content = systemPrompt },
            new { role = "user", content = userPrompt }
        };
        return ChatMessagesAsync(msgs, maxTokens, temp, isPriority, allowDu);
    }

    private static string CleanOutput(string s, bool forceDu = true)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";

        s = Regex.Replace(s, @"(?s)<think>.*?</think>", " ");
        s = Regex.Replace(s, @"(?s)<\|thought\|>.*?<\|/thought\|>", " ");
        s = Regex.Replace(s, @"(?s)<\|channel\|>thought.*?<channel\|>", " ");
        if (Regex.IsMatch(s.TrimStart(), @"^Here'?s a thinking process", RegexOptions.IgnoreCase)) return "";
        s = Regex.Replace(s, @"\*[^*\r\n]{1,100}\*", " ");
        s = Regex.Replace(s, @"^\s*\([^)]+\)\s*", "");
        s = Regex.Replace(s, @"\([^)]*(?:rauschen|stimme|lacht|schmunzelt|seufzt|klick|piep|atmet|hustet|gehetzt|pause|stille|leise|trocken|funkger|regie)[^)]*\)", " ", RegexOptions.IgnoreCase);

        s = s.Replace("\"", "").Replace("*", "").Replace("„", "").Replace("“", "").Trim();
        if (s.StartsWith("'") && s.EndsWith("'") && s.Length > 2) s = s[1..^1].Trim();
        s = Regex.Replace(s, @"[\u2600-\u27BF\uD83C-\uDBFF\uDC00-\uDFFF]+", "");
        s = Regex.Replace(s, @"\([^)]*\s\)|\(\s*\)", " ");

        s = Regex.Replace(s, @"^(?:(?:Leitstelle(?:\s+(?!an\b)[A-ZÄÖÜa-zäöüß0-9-]+)?)|Disponent|Fahrer|Antwort|Du|Kollege|Funkspruch|(?:Wagen(?:\s+[0-9A-Za-z-]+)?))\s*:(?!\d)\s*", "", RegexOptions.IgnoreCase).Trim();
        s = Regex.Replace(s, @"^(?:Funke|Rufe)\s+(?=\d)", "Wagen ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"^(?:Ich\s+(?:teile\s+(?:dir|Ihnen)\s+mit|informiere\s+(?:dich|Sie)|gebe\s+(?:dir|Ihnen)\s+bescheid|bestätige\s+(?:dir|Ihnen))\s*,?\s*dass\s+|Ich\s+nehme\s+(?:deine|Ihre)\s+Meldung\s+entgegen\s*[,.]?\s*)", "", RegexOptions.IgnoreCase).Trim();

        if (forceDu)
        {
            s = Regex.Replace(s, @"\bbei Ihnen\b", "bei dir", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bfür Sie\b", "für dich", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bmit Ihnen\b", "mit dir", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bIhnen\b", "dir");
        }

        s = Regex.Replace(s, @"\bin meinen\s+(?:Kofferraum|Gepäckraum|Laderaum)\b", "hinten im Fahrgastraum", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(?:Kofferraum|Gepäckraum|Laderaum)\b", "Fahrgastraum", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+", " ").Trim();
        s = Regex.Replace(s, @"\b(Enden|End|Over)\s*[.!]?$", "Ende.", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(Come|Coming)\s*[.!]?$", "Kommen.", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @",?\s*\bkommen[!,.]*\s*Ende\.$", ". Ende.", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\?\s*Ende\.$", "? Kommen.", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\bgib\s+(?:mal\s+)?Gas\b", "fahr vorsichtig weiter", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @",\s*Feierabend\s+ist\.", " und mache Feierabend.", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @",\s*Fahrer(?=[.!?,])", "", RegexOptions.IgnoreCase);

        if (s.Length > 1 && char.IsLower(s[0]))
            s = char.ToUpper(s[0]) + s[1..];

        return s.Trim();
    }

    private readonly object _insiderLock = new();
    private DateTime _insiderLastWrite = DateTime.MinValue;
    private readonly List<(string[] keys, string hint, bool isRandom)> _insiderRules = new();

    private void RefreshInsiderFileIfNeeded()
    {
        try
        {
            string modRoot = Path.GetFullPath(Path.Combine(_llmDir, "..", ".."));
            string path = Path.Combine(modRoot, "insider.txt");
            if (!File.Exists(path)) return;
            var wt = File.GetLastWriteTimeUtc(path);
            if (wt == _insiderLastWrite) return;

            var parsed = new List<(string[] keys, string hint, bool isRandom)>();
            foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0 || colon >= line.Length - 1) continue;
                var keys = line[..colon].Split(',').Select(k => k.Trim().ToLowerInvariant()).Where(k => k.Length > 0).ToArray();
                string hint = line[(colon + 1)..].Trim();
                if (keys.Length > 0 && !string.IsNullOrEmpty(hint))
                    parsed.Add((keys, hint, keys.Contains("zufall")));
            }
            lock (_insiderLock)
            {
                _insiderRules.Clear();
                _insiderRules.AddRange(parsed);
                _insiderLastWrite = wt;
            }
        }
        catch { }
    }

    public string GetRandomInsiderTopic()
    {
        RefreshInsiderFileIfNeeded();
        lock (_insiderLock)
        {
            var pool = _insiderRules.Where(r => r.isRandom).ToList();
            if (pool.Count == 0) return null;
            return pool[Random.Shared.Next(pool.Count)].hint;
        }
    }

    private string BuildDynamicFunHint(string spoken)
    {
        if (string.IsNullOrWhiteSpace(spoken)) return "";
        RefreshInsiderFileIfNeeded();
        string low = spoken.ToLowerInvariant();
        lock (_insiderLock)
        {
            foreach (var r in _insiderRules)
            {
                foreach (string k in r.keys)
                {
                    if (k == "zufall") continue;
                    if (Regex.IsMatch(low, $@"\b{Regex.Escape(k)}\b", RegexOptions.IgnoreCase))
                        return "Insider-Hinweis: " + r.hint;
                }
            }
        }
        return "";
    }

    public async Task<string> GenerateMicReplyAsync(
        string spoken, string map, string myWagonSpoken, string line,
        string curStop, string nextStop, string offset, string time,
        string lastCtx, DispatcherMood mood, bool funMode = true, string telemetryContext = "")
    {
        if (!IsReady || string.IsNullOrWhiteSpace(spoken)) return null;

        string moodTxt = mood switch
        {
            DispatcherMood.Entspannt => "entspannt, freundlich, locker",
            DispatcherMood.Gestresst => "kurz angebunden, leicht im Stress, kollegial",
            _ => "trocken, direkt, leicht genervt, professionell"
        };

        string sys =
            $"Du bist ein menschlicher Disponent in der ÖPNV-Leitstelle (Linienbusse) von {map} (offline, ohne Internet).\n" +
            "Führe ein natürliches Funkgespräch auf Deutsch (1 bis 2 kurze Sätze, Einzahl, per Du, niemals Sie, nenne den Fahrer niemals 'Fahrer').\n" +
            "WICHTIG: Reagiere direkt auf das, was der Fahrer gesagt hat! Zähle Live-Daten (Fahrgäste, Akku, Zeit) NUR auf, wenn er ausdrücklich danach fragt.\n" +
            "Stelle KEINE unnötigen Füll-Rückfragen am Ende (wie 'alles ruhig?' oder 'alles passt so?')! Wenn die Sache geklärt ist, beende IMMER sauber mit 'Ende.'. Nur bei einer wirklich offenen Rückfrage mit 'Kommen.' beenden.\n\n" +
            "Beispiele:\n" +
            "Fahrer: \"Hallo, hörst du mich?\"\n" +
            "Du: \"Moin! Klar, du kommst laut und deutlich rein. Gute Fahrt dir, Ende.\"\n" +
            "Fahrer: \"Wir haben die Wand leicht berührt.\"\n" +
            "Du: \"Alles klar, solange niemand verletzt ist und der Bus weiterfährt, pass beim Abbiegen gut auf. Ende.\"\n" +
            "Fahrer: \"Wie liege ich in der Zeit und wie voll ist der Bus?\"\n" +
            "Du: \"Du hast 4 Minuten Verspätung und 18 Fahrgäste drin, Anschlüsse warten. Ende.\"\n" +
            "Fahrer: \"Schwerer Verkehrsunfall!\"\n" +
            "Du: \"Sofort anhalten und Warnblinker an! Gibt es Verletzte? Ich schicke direkt Polizei und Rettungswagen zu dir. Kommen.\"\n" +
            "Fahrer: \"Meine Haltestellenbremse geht nicht raus!\"\n" +
            "Du: \"Mach die Türfreigabe aus, prüf alle Türen und tritt kurz auf die Bremse, dann löst sie. Ende.\"";


        string lastCallSnapshot;
        var msgs = new List<object>
        {
            new { role = "system", content = sys }
        };
        lock (_micHistory)
        {
            lastCallSnapshot = _lastLeitstelleCalls.Count > 0 ? string.Join(" | ", _lastLeitstelleCalls) : null;
            foreach (var (r, c) in _micHistory)
                msgs.Add(new { role = r, content = c });
        }

        string funHint = funMode ? BuildDynamicFunHint(spoken) : "";
        string ctxLine = !string.IsNullOrWhiteSpace(lastCtx) && lastCtx != "normal" && lastCtx != "normaler Betrieb"
            ? $"Kontext: {lastCtx}."
            : "";
        string callLine = !string.IsNullOrWhiteSpace(lastCallSnapshot)
            ? $"Letzte Meldung der Leitstelle an den Fahrer: \"{lastCallSnapshot}\"."
            : "";
        string extraLine = string.Join(" ", new[] { ctxLine, callLine, funHint }.Where(x => !string.IsNullOrWhiteSpace(x)));

        string liveBlock = !string.IsNullOrWhiteSpace(telemetryContext)
            ? telemetryContext
            : $"Strecke: Linie {line}, Halt {curStop}, nächster Halt {nextStop}. Uhrzeit {time}, Abweichung {(string.IsNullOrWhiteSpace(offset) ? "pünktlich" : offset)}.";

        string user =
            $"=== LIVE-TELEMETRIE AM LEITSTAND ===\n" +
            $"Wagen {myWagonSpoken} | Stimmung: {moodTxt}\n" +
            $"{liveBlock}\n" +
            (string.IsNullOrWhiteSpace(extraLine) ? "" : $"{extraLine}\n") +
            $"=== FUNKSPRUCH VOM FAHRER ===\n\"{spoken}\"";

        msgs.Add(new { role = "user", content = user });

        string res = await ChatMessagesAsync(msgs, 210, 0.55, isPriority: true);
        if (string.IsNullOrWhiteSpace(res) || res.Length < 8 || res.Length > 950) return null;

        lock (_micHistory)
        {
            _lastLeitstelleCalls.Clear();
            _micHistory.Add(("user", spoken));
            _micHistory.Add(("assistant", res));
            while (_micHistory.Count > 4)
            {
                _micHistory.RemoveAt(0);
                if (_micHistory.Count > 0) _micHistory.RemoveAt(0);
            }
        }
        return res;
    }

    private static int DrawFromBag(List<int> bag, ref int lastIdx, int count)
    {
        if (count <= 0) return 0;
        lock (bag)
        {
            if (bag.Count == 0 || bag.Any(i => i >= count))
            {
                bag.Clear();
                for (int i = 0; i < count; i++) bag.Add(i);
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Shared.Next(i + 1);
                    (bag[i], bag[j]) = (bag[j], bag[i]);
                }
                if (bag.Count > 1 && bag[0] == lastIdx)
                {
                    (bag[0], bag[^1]) = (bag[^1], bag[0]);
                }
            }
            int idx = bag[0];
            bag.RemoveAt(0);
            lastIdx = idx;
            return idx;
        }
    }

    public async Task<(string firstLine, string secondLine, bool leitstelleStarts, bool replyIsColleague)?> GenerateAiDialogueAsync(
        string map, string sw1, string sw2, string line, string stop,
        int hour, bool isRaining, bool funMode, DispatcherMood mood, string customTopic = null, int month = 6, string extraDest = null, string ingameTime = null, string altLine = null, string altDest = null)
    {
        if (!IsReady) return null;

        string cleanStop = string.IsNullOrWhiteSpace(stop) ? "der Haltestelle" : Regex.Replace(stop.Trim().TrimEnd('.'), @"\bStr$", "Straße");
        if (cleanStop.Length > 1 && char.IsLower(cleanStop[0])) cleanStop = char.ToUpper(cleanStop[0]) + cleanStop[1..];
        bool isWinter = month is 11 or 12 or 1 or 2;
        bool isNight = hour >= 22 || hour < 5;
        bool isEarly = hour >= 5 && hour < 7;
        bool isRushHour = (hour >= 7 && hour <= 9) || (hour >= 15 && hour <= 18);
        bool isDayOps = hour >= 7 && hour < 21;
        bool isSchoolHours = hour >= 7 && hour <= 15;
        bool isRailHub = cleanStop.Contains("bahnhof", StringComparison.OrdinalIgnoreCase) || cleanStop.Contains("hbf", StringComparison.OrdinalIgnoreCase) || cleanStop.Contains("zob", StringComparison.OrdinalIgnoreCase);

        string lostItem = Pick(
            "einen blauen Rucksack", "einen schwarzen Regenschirm", "eine graue Laptoptasche",
            "ein Schlüsselbund mit rotem Band", "eine dunkle Jacke", "einen Turnbeutel",
            "ein schwarzes Brillenetui", "eine Einkaufstüte", "ein paar Kopfhörer",
            "einen grauen Wollschal", "eine gestrickte Mütze", "einen braunen Geldbeutel",
            "eine grüne Trinkflasche", "ein Kuscheltier", "eine rote Brotdose");
        string blocker = Pick("ein Paketdienst-Transporter", "ein Liefer-LKW", "ein falsch parkender PKW", "ein Handwerker-Sprinter");
        string emergencyVeh = Pick("ein Rettungswagen", "ein Löschfahrzeug", "ein Streifenwagen");
        string techMinor = Pick("die Haltestellenansage", "die hintere Lichtschranke", "der Fahrschein-Drucker", "die Innenanzeige");
        string techWarn = Pick("eine Luftdruck-Warnmeldung", "eine Brems-Störungsmeldung", "eine Elektronik-Fehlermeldung");
        string stopDamage = Pick("eine kaputte Verglasung am Haltestellen-Häuschen (Gebäudeschaden, kein Bus-Schaden)", "eine defekte Lampe am Haltestellen-Schild (kein Bus-Schaden)", "ein umgekipptes Haltestellenschild (kein Bus-Schaden)", "eine ausgefallene Abfahrtsanzeige am Haltestellen-Häuschen (Gebäudeschaden, kein Bus-Schaden)");
        string delayMins = Pick("zwei", "drei", "vier", "fünf");
        string groupType = isSchoolHours ? Pick("eine Schulklasse", "eine Wandergruppe", "eine Ausflugsgruppe") : Pick("eine Wandergruppe", "eine Ausflugsgruppe", "ein Sportverein", "eine Reisegruppe");

        // === MODUS E: TRAEGERDRUECKER / OFFENES MIKRO (~2 %, 15 Min Cooldown) ===
        if (string.IsNullOrWhiteSpace(customTopic) &&
            (DateTime.UtcNow - _lastOpenMicUtc).TotalMinutes >= 15 &&
            Random.Shared.Next(100) < 2)
        {
            _lastOpenMicUtc = DateTime.UtcNow;
            string sysOpenLs =
                $"Du bist Disponent in der ÖPNV-Leitstelle von {map}.\n" +
                $"Jemand blockiert gerade versehentlich die Sendetaste (offenes Mikrofon). Rufe leicht genervt in die Runde bzw. an Wagen {sw1}, er soll das Mikro loslassen. Beende mit \"Kommen.\".\n\n" +
                "Beispiel:\n" +
                "\"Wer drückt denn da dauernd die Taste?! Bitte mal das Mikrofon loslassen auf dem Kanal! Kommen.\"";
            string fOpen = await ChatAsync(sysOpenLs, "Jemand drückt versehentlich die Funktaste und blockiert den Kanal.", 130, 0.55, isPriority: false);
            if (!string.IsNullOrWhiteSpace(fOpen) && fOpen.Length >= 10)
            {
                string sysOpenDrv =
                    $"Du bist Stadtbus-Fahrer von Wagen {sw1}.\n" +
                    "Du bist versehentlich mit dem Ärmel auf die Sendetaste gekommen. Entschuldige dich kurz und verlegen in einem Satz. Beende mit \"Ende.\".\n\n" +
                    "Beispiel:\n" +
                    $"\"Oh sorry Leitstelle, hier {sw1} – bin mit dem Ärmel auf die Taste gekommen, war keine Absicht. Ende.\"";
                string sOpen = await ChatAsync(sysOpenDrv, $"Leitstelle meckert: \"{fOpen}\"", 130, 0.55, isPriority: false);
                if (!string.IsNullOrWhiteSpace(sOpen) && sOpen.Length >= 8)
                    return (fOpen, sOpen, true, false);
            }
        }

        // === MODUS D: FUNKLOCH / ABGEHACKTER FUNK (~3 %, 15 Min Cooldown) ===
        if (string.IsNullOrWhiteSpace(customTopic) &&
            (DateTime.UtcNow - _lastDeadZoneUtc).TotalMinutes >= 15 &&
            Random.Shared.Next(100) < 3)
        {
            _lastDeadZoneUtc = DateTime.UtcNow;
            string sysDeadLs =
                $"Du bist Disponent in der ÖPNV-Leitstelle von {map}.\n" +
                $"Wagen {sw1} (Linie {line}) kam gerade total abgehackt rein. Bitte ihn kurz, locker und leicht genervt per Du um Wiederholung von Standort und Grund. Formuliere frei und abwechslungsreich (schreib nicht das Beispiel ab!). Beende mit \"Kommen.\".\n\n" +
                "Beispiel:\n" +
                $"\"Wagen {sw1}, du bist im Funkloch total abgehackt reingekommen – wiederhol bitte nochmal, wo du stehst und was los ist! Kommen.\"";
            string fLine = await ChatAsync(sysDeadLs, $"Wagen {sw1} auf Linie {line} war bei {cleanStop} kaum zu verstehen.", 150, 0.55, isPriority: false);
            if (!string.IsNullOrWhiteSpace(fLine) && fLine.Length >= 12)
            {
                string sysDeadDrv =
                    $"Du bist Stadtbus-Fahrer (Linie {line}) von Wagen {sw1}.\n" +
                    $"Antworte aus dem Funkloch bei {cleanStop} leicht genervt wegen des schlechten Empfangs und melde kurz einen echten Grund (z. B. {blocker}, Ampel oder Rückstau). Formuliere frei und abwechslungsreich (schreib nicht das Beispiel ab!). Beende mit \"Ende.\".\n\n" +
                    "Beispiel:\n" +
                    $"\"Ja sorry, hier draußen ist mieser Empfang! Ich stehe bei {cleanStop} hinter einem Falschparker fest, etwa 4 Minuten Verzug. Ende.\"";
                string sLine = await ChatAsync(sysDeadDrv, $"Leitstelle funkt: \"{fLine}\"", 150, 0.55, isPriority: false);
                if (!string.IsNullOrWhiteSpace(sLine) && sLine.Length >= 8)
                    return (fLine, sLine, true, false);
            }
        }

        // === MODUS C: LEITSTELLE RUFT ZUERST (~32 %) ===
        if (string.IsNullOrWhiteSpace(customTopic) && Random.Shared.Next(100) < 32)
        {
            string[] lsStartsPool =
            {
                $"Leitstelle sagt Wagen {sw1} (Linie {line}), dass er wegen 10 Minuten Verspätung ab {cleanStop} bitte Haltestellen ohne neuen Einstieg überspringen soll (nur Ausstieg auf Wunsch), weil der zweite Bus direkt hinter ihm fährt.",
                $"Leitstelle bittet Wagen {sw1} (Linie {line}), bei {cleanStop} kurz ein bis zwei Minuten länger zu warten, weil er sonst auf seinen Vordermann aufläuft.",
                $"Leitstelle warnt Wagen {sw1} (Linie {line}), dass vor {cleanStop} gerade ein Liefer-LKW quer steht und er dort vorsichtig vorbeifahren soll.",
                $"Leitstelle fragt Wagen {sw1} (Linie {line}), ob er den Anschluss bei {cleanStop} noch pünktlich schafft, {(isRailHub ? "weil dort Umsteiger vom Zug warten." : "weil dort Umsteiger von einer anderen Buslinie warten.")}",
                $"Leitstelle fragt Wagen {sw1} (Linie {line}), ob ein Fahrgast auf den hinteren Sitzplätzen im Fahrgastraum vielleicht {lostItem} vergessen hat – der Fahrgast fragt gerade am Schalter danach.",
                $"Leitstelle informiert Wagen {sw1} (Linie {line}), dass sein Ablöser schon bei {cleanStop} auf ihn wartet, damit er dort gleich Pause machen kann."
            };
            string lsSit = lsStartsPool[DrawFromBag(_lsTopicBag, ref _lastLsTopicIdx, lsStartsPool.Length)];

            string moodHint = mood == DispatcherMood.Gereizt ? " Du bist leicht gereizt und sprichst besonders knapp." : "";
            string sysLs1 =
                $"Du bist Disponent in der ÖPNV-Leitstelle (Linienbusse) von {map}.{moodHint}\n" +
                $"Sprich Wagen {sw1} auf Linie {line} am Funk direkt per Du an (Einzahl, niemals Sie). Nenne immer den Grund und die echte Haltestelle {cleanStop}! Formuliere frei und beende mit \"Kommen.\".\n\n" +
                "Beispiele:\n" +
                $"- Durchfahren: \"Hier Leitstelle an {sw1}, du liegst 10 Minuten hinten – fahr ab {cleanStop} bitte ohne neuen Einstieg durch, wenn niemand raus muss, der nächste Bus nimmt die Leute mit. Kommen.\"\n" +
                $"- Abstand: \"Hier Leitstelle an {sw1}, warte bei {cleanStop} mal kurz eine Minute länger, du kommst deinem Vordermann sonst zu nah. Kommen.\"\n" +
                $"- Warnung: \"Hier Leitstelle an {sw1}, vor {cleanStop} steht ein LKW quer, fahr da bitte vorsichtig vorbei. Kommen.\"\n" +
                $"- Anschluss: \"Hier Leitstelle an {sw1}, schaffst du den Anschluss bei {cleanStop} noch rechtzeitig, dort warten Umsteiger? Kommen.\"\n" +
                $"- Fundsache: \"Hier Leitstelle an {sw1}, bei uns am Schalter vermisst ein Fahrgast seine Tasche – liegt bei dir hinten vielleicht noch was? Kommen.\"";
            string firstLine = await ChatAsync(sysLs1, $"Situation: {lsSit}", 160, 0.50, isPriority: false);
            if (string.IsNullOrWhiteSpace(firstLine) || firstLine.Length < 12 || firstLine.Length > 420) return null;

            string sysDrv2 =
                $"Du bist Stadtbus-Fahrer (Linienbus) von Wagen {sw1} auf Linie {line} in {map}.\n" +
                "Antworte der Leitstelle in einem kurzen, logischen, freundlichen deutschen Satz (Einzahl, per Du). Beende mit \"Ende.\".\n\n" +
                "Beispiele:\n" +
                $"- Durchfahren: \"Alles klar, ich lasse ab {cleanStop} niemanden mehr einsteigen und hole die Zeit wieder auf. Ende.\"\n" +
                $"- Abstand: \"Verstanden, ich lasse mir bei {cleanStop} eine Minute mehr Zeit. Ende.\"\n" +
                "- Fundsache: \"Moment, ich schau am nächsten Halt kurz hinten im Fahrgastraum bei den Sitzplätzen nach. Ende.\"\n" +
                "- Frage: \"Ja Leitstelle, den Anschluss schaffe ich noch pünktlich. Ende.\"";
            string secondLine = await ChatAsync(sysDrv2, $"Leitstelle funkt dir: \"{firstLine}\"", 150, 0.50, isPriority: false);
            if (string.IsNullOrWhiteSpace(secondLine) || secondLine.Length < 8 || secondLine.Length > 420) return null;

            return (firstLine, secondLine, true, false);
        }

        // === MODUS A/B: FAHRER RUFT ZUERST ===
        bool hasColleague = !string.IsNullOrWhiteSpace(sw2) && sw1 != sw2;
        var normalPool = new List<string>
        {
            $"Wagen {sw1} (Linie {line}) fragt die Leitstelle, ob nach dieser Runde auf dem Betriebshof eine Ladesäule frei ist.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass sein Bus dreckig ist und er nach Schichtende noch in die Waschanlage fährt.",
            $"Wagen {sw1} (Linie {line}) fragt die Leitstelle, ob sein Werkstatt-Termin nach der Schicht heute noch steht.",
            $"Wagen {sw1} (Linie {line}) fragt die Leitstelle, auf welchem Stellplatz er den Bus nachher auf dem Hof parken soll.",
            $"Wagen {sw1} (Linie {line}) fragt die Leitstelle, ob sein Ablöser an {cleanStop} schon da ist.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass sein Ablöser an {cleanStop} noch nicht da ist, und fragt ob er kurz warten soll.",
            $"Wagen {sw1} (Linie {line}) fragt die Leitstelle, welchen Kurs er nach seiner nächsten Pause fährt.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass er gleich nach dieser Haltestelle planmäßig auf den Hof einrückt.",

            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass {blocker} kurz die Haltebucht an {cleanStop} blockiert.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle eine zu kurze Ampelphase vor der Haltestelle {cleanStop}, wodurch er Zeit verliert.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass der Bahnübergang bei {cleanStop} gerade zu ist.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass er an der Haltestelle {cleanStop} gerade {emergencyVeh} mit Blaulicht durchgelassen hat.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass die Straße bei {cleanStop} stellenweise rutschig ist wegen {(isWinter ? "Schnee und Glätte" : "nassem Laub")}.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass {techMinor} bei {cleanStop} kurz gehangen hat, nach Neustart aber wieder läuft.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass die Außen-Zielanzeige an seinem Bus (aktuell bei {cleanStop}) hängt, und fragt die Leitstelle, ob nach der Runde ein Techniker draufschauen kann.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass ein Fahrgast {lostItem} im Bus liegen lassen hat und er es nach der Tour abgibt.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass er an der Haltestelle {cleanStop} einem Rollstuhlfahrer beim Einsteigen geholfen hat und jetzt weiterfährt.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, {(isRailHub ? $"dass der Ticket-Automat bei {cleanStop} gerade kein Bargeld annimmt." : $"dass seine Kasse im Bus bei {cleanStop} gerade beim Wechselgeld hakt.")}",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle {stopDamage} bei {cleanStop}."
        };

        if (hasColleague)
        {
            normalPool.Add($"Wagen {sw1} (Linie {line}) fragt seinen Kollegen in Wagen {sw2} direkt, ob er an {cleanStop} kurz eine Minute auf umsteigende Fahrgäste warten kann.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) funkt seinen Kollegen in Wagen {sw2} direkt an und warnt ihn vor {blocker} bei {cleanStop}.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) spricht seinen Kollegen in Wagen {sw2} im Gegenverkehr direkt an und fragt ihn, ob die Strecke Richtung {cleanStop} frei ist.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) funkt seinen Kollegen in Wagen {sw2} an und bittet ihn, an {cleanStop} kurz eine Minute auf Umsteiger für Wagen {sw2} zu warten.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) warnt seinen Kollegen in Wagen {sw2} kurz, dass an {cleanStop} die Ampel hakt.");
        }

        if (isNight)
        {
            if (hasColleague)
                normalPool.Add($"Wagen {sw1} (Linie {line}) funkt seinem Kollegen in Wagen {sw2}, dass er am Knotenpunkt {cleanStop} noch zwei Minuten auf den Nachtanschluss wartet.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass die Strecke bei {cleanStop} leer ist und er kurz die Abfahrtszeit abwartet.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) fragt die Leitstelle, ob er an {cleanStop} noch {(isRailHub ? "auf die verspätete letzte Bahn warten soll." : "auf den verspäteten Anschlussbus warten soll.")}");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass an der Endhaltestelle {cleanStop} noch ein Fahrgast geschlafen hat, jetzt aber alles geklärt ist.");
        }
        if (isEarly)
        {
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle vom frühen Umlauf bei {cleanStop}, dass auf der Strecke noch alles ruhig ist.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass vor {cleanStop} ein früher Liefer-LKW entlädt und es kurz eng wird.");
        }
        if (isRushHour)
        {
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle starken Berufsverkehr vor {cleanStop} und etwa {delayMins} Minuten Rückstau.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle viele Pendler an {cleanStop}, der Bus ist jetzt richtig voll.");
        }
        if (isDayOps)
        {
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle kurzen Rückstau von etwa {delayMins} Minuten vor {cleanStop}, es rollt aber langsam weiter.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass die Müllabfuhr kurz vor {cleanStop} auf der Spur steht.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle einen liegengebliebenen PKW mit Warnblinker vor {cleanStop}, an dem er vorsichtig vorbeifährt.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass an {cleanStop} {groupType} zugestiegen ist und der Bus jetzt gut voll ist.");
            normalPool.Add($"Wagen {sw1} (Linie {line}) fragt die Leitstelle, ob er nach dieser Runde noch eine kurze Verstärker-Fahrt übernehmen soll.");
        }

        string[] rareEmergencyPool =
        {
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass die hintere Bus-Tür bei {cleanStop} dauerhaft klemmt, und bittet um den Werkstattwagen.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle {techWarn} im Display bei {cleanStop} und bittet um einen Tauschbus.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass {(isWinter ? "die Bus-Heizung" : "die Klimaanlage")} ausgefallen ist, er fährt die Runde aber noch zu Ende.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass die Klapprampe an der Mitteltür klemmt und die Werkstatt nachsehen muss.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle, dass sich ein Fahrgast bei {cleanStop} unwohl fühlt, und bittet sicherheitshalber um einen Rettungswagen.",
            $"Wagen {sw1} (Linie {line}) meldet der Leitstelle streitende Fahrgäste im Bus bei {cleanStop} und bittet um den Sicherheitsdienst."
        };

        string[] funSituations = isWinter
            ? new[]
            {
                $"Wagen {sw1} (Linie {line}) meldet der Leitstelle schmunzelnd, dass an {cleanStop} gerade jemand mit einem Holzschlitten einsteigen wollte.",
                $"Wagen {sw1} (Linie {line}) fragt die Leitstelle gut gelaunt, ob im Aufenthaltsraum noch frischer heißer Kaffee für die Pause steht.",
                $"Wagen {sw1} (Linie {line}) erzählt der Leitstelle schmunzelnd, dass ein Fahrgast an {cleanStop} ein Ticket direkt nach Mallorca kaufen wollte."
            }
            : new[]
            {
                $"Wagen {sw1} (Linie {line}) meldet der Leitstelle schmunzelnd, dass bei {cleanStop} eine Entenfamilie gemütlich über den Zebrastreifen watschelt.",
                $"Wagen {sw1} (Linie {line}) fragt die Leitstelle gut gelaunt, ob im Aufenthaltsraum noch frischer Kaffee für die Pause steht.",
                $"Wagen {sw1} (Linie {line}) erzählt der Leitstelle schmunzelnd, dass ein Fahrgast an {cleanStop} ein Ticket direkt nach Mallorca kaufen wollte."
            };

        bool isEmergency = false;
        bool isFunTopic = false;
        string situation;
        if (!string.IsNullOrWhiteSpace(customTopic) || isFunTopic)
        {
            situation = $"Wagen {sw1} (Linie {line}) bei {cleanStop}: {customTopic}";
        }
        else if (funMode && Random.Shared.Next(12) == 0)
        {
            isFunTopic = true;
            situation = funSituations[Random.Shared.Next(funSituations.Length)];
        }
        else if (Random.Shared.Next(100) < 10)
        {
            isEmergency = true;
            situation = rareEmergencyPool[Random.Shared.Next(rareEmergencyPool.Length)];
        }
        else
        {
            situation = normalPool[DrawFromBag(_topicBag, ref _lastTopicIdx, normalPool.Count)];
        }

        bool colleagueReplies = hasColleague && situation.Contains($"Wagen {sw2}");

        string sysDrv =
            $"Du bist Stadtbus-Fahrer (Linienbus) von Wagen {sw1} auf Linie {line} in {map}.\n" +
            $"WICHTIG: DU selbst bist Wagen {sw1}. Sprich immer in der Einzahl (ich/mir, nicht wir/uns) und nenne nur den Ort {cleanStop} (keine andere Haltestelle erfinden!).\n" +
            "Schreibe genau einen kurzen, grammatikalisch sauberen und lockeren deutschen Funkspruch. Formuliere frei und natürlich (schreib nicht die Beispiele ab!). Beende mit \"Kommen.\".\n\n" +
            "Beispiele:\n" +
            "- Meldung: \"Hier Wagen 1602 auf der 100. Vor dem Bismarckplatz blockiert ein Lieferwagen die Haltebucht, ich komme kaum vorbei. Kommen.\"\n" +
            "- Kollege (Strecke): \"Hey Wagen 1605, hier ist 1602. Ist die Strecke an der Kreuzung frei oder staut es sich dort? Kommen.\"\n" +
            "- Kollege (Warten): \"Hey Wagen 1605, hier ist 1602. Kannst du am Bahnhof kurz eine Minute auf meine Umsteiger warten? Kommen.\"";
        string userDrv = $"Situation: {situation}";

        string drv = await ChatAsync(sysDrv, userDrv, 160, 0.50, isPriority: false);
        if (string.IsNullOrWhiteSpace(drv) || drv.Length < 12 || drv.Length > 420) return null;

        string sitLow = situation.ToLowerInvariant();
        string fact = "";
        if (!colleagueReplies && string.IsNullOrWhiteSpace(customTopic))
        {
            string vDest = (!string.IsNullOrWhiteSpace(extraDest) && !extraDest.Equals(cleanStop, StringComparison.OrdinalIgnoreCase)) ? extraDest : cleanStop;
            string aLine = !string.IsNullOrWhiteSpace(altLine) ? altLine : line;
            string aDest = !string.IsNullOrWhiteSpace(altDest) ? altDest : vDest;
            string depTxt = "";
            var tm = Regex.Match(ingameTime ?? "", @"^(\d{1,2}):(\d{2})");
            if (tm.Success && int.TryParse(tm.Groups[1].Value, out int th) && int.TryParse(tm.Groups[2].Value, out int tmin))
            {
                int tot = (th * 60 + tmin + Random.Shared.Next(10, 22)) % 1440;
                depTxt = $" um {tot / 60:00}:{tot % 60:00} Uhr";
            }

            if (sitLow.Contains("noch nicht da") && sitLow.Contains("ablöser"))
                fact = "Antwort-Inhalt: Warte bitte kurz fünf Minuten, dein Ablöser steckt noch im Verkehr.";
            else if (sitLow.Contains("ablöser") && sitLow.Contains("fragt"))
                fact = Pick("Antwort-Inhalt: Dein Ablöser hat sich an der Haltestelle schon angemeldet.", "Antwort-Inhalt: Dein Ablöser hängt im Verkehr und kommt fünf Minuten später, warte bitte kurz.");
            else if (sitLow.Contains("ladesäule"))
                fact = Pick("Antwort-Inhalt: Ladesäule zwei auf dem Betriebshof ist frei.", "Antwort-Inhalt: Säule eins ist belegt, nimm bitte Platz drei.");
            else if (sitLow.Contains("stellplatz"))
                fact = "Antwort-Inhalt: Stellplatz vier in der Halle ist frei.";
            else if (sitLow.Contains("werkstatt-termin"))
                fact = "Antwort-Inhalt: Ja, dein Werkstatt-Termin nach der Schicht steht noch im Plan.";
            else if (sitLow.Contains("kurs") && sitLow.Contains("fragt"))
                fact = Pick(
                    $"Antwort-Inhalt: Nach der Pause übernimmst du{depTxt} die reguläre Tour auf Linie {aLine} Richtung {aDest}.",
                    $"Antwort-Inhalt: Nach der Pause fährst du{depTxt} planmäßig auf Linie {line} Richtung {vDest} weiter.",
                    "Antwort-Inhalt: Nach der Pause hast du heute Schluss – kannst danach direkt auf den Betriebshof einrücken.");
            else if (sitLow.Contains("verstärker"))
                fact = Pick(
                    $"Antwort-Inhalt: Ja super, auf der Linie {aLine} Richtung {aDest} fehlt gerade ein Fahrer – übernimm{depTxt} bitte diese reguläre Tour!",
                    $"Antwort-Inhalt: Ja gerne, fahr{depTxt} noch eine Runde auf Linie {line} Richtung {vDest}.",
                    "Antwort-Inhalt: Nein danke, alle Kurse sind besetzt und es gibt heute keine Überstunden – rück nach der Runde einfach planmäßig ein.",
                    "Antwort-Inhalt: Danke fürs Angebot, aber wir sind komplett abgedeckt – mach nach deiner Runde pünktlich Feierabend.");
            else if (sitLow.Contains("warten") && !sitLow.Contains("ablöser"))
                fact = Pick("Antwort-Inhalt: Die Bahn hat drei Minuten Verspätung, warte bitte kurz.", "Antwort-Inhalt: Der Anschluss ist schon durch, du kannst pünktlich abfahren.");
        }

        string replyHint;
        if (!colleagueReplies)
        {
            if (!string.IsNullOrWhiteSpace(customTopic) || isFunTopic)
                replyHint = " Reagiere kurz und schmunzelnd auf den Spruch und wünsche gute Weiterfahrt (niemals Kollegen, Werkstatt oder Unterstützung schicken!).";
            else if (sitLow.Contains("automat") || sitLow.Contains("haltestellen-häuschen") || sitLow.Contains("haltestellen-schild") || sitLow.Contains("gebäudeschaden"))
                replyHint = " Sag direkt per Du: Danke, das gebe ich an den Haltestellen-Service weiter.";
            else if (sitLow.Contains("zielanzeige") || sitLow.Contains("matrix") || sitLow.Contains("entwerter") || sitLow.Contains("drucker") || sitLow.Contains("kasse") || sitLow.Contains("display") || sitLow.Contains("hängt"))
                replyHint = " Sag direkt per Du, dass du einen Techniker bzw. die Werkstatt nach der Runde auf dem Betriebshof für ihn einplanst (nicht selbst draufschauen!).";
            else if (sitLow.Contains("klemmt") || sitLow.Contains("werkstattwagen") || sitLow.Contains("tauschbus") || sitLow.Contains("ausgefallen") || sitLow.Contains("bus-heizung") || sitLow.Contains("klimaanlage"))
                replyHint = " Entscheide direkt per Du: Weiterfahren bis zum Endpunkt oder du schickst einen Ersatzwagen / Techniker.";
            else if (sitLow.Contains("verstärker"))
                replyHint = " Antworte direkt per Du exakt mit dem vorgegebenen Antwort-Inhalt (konkrete Linie/Ziel/Uhrzeit nennen bzw. freundlich ablehnen, nicht selbst zurückfragen!).";
            else if (sitLow.Contains("einrückt") || sitLow.Contains("feierabend"))
                replyHint = " Sag direkt per Du: Alles klar, komm gut rein auf den Hof und schönen Feierabend!";
            else if (sitLow.Contains("liegen lassen") || sitLow.Contains("abgibt"))
                replyHint = " Sag direkt per Du: Danke, gib das einfach nach der Schicht auf dem Hof ab.";
            else if (sitLow.Contains("stau") || sitLow.Contains("berufsverkehr") || sitLow.Contains("blockiert") || sitLow.Contains("bahnübergang") || sitLow.Contains("ampel"))
                replyHint = Pick(
                    " Reagiere kurz und trocken (z. B. 'Steht im System, schau wie du vorbeikommst').",
                    " Seufze kurz genervt über die Verkehrslage heute und wünsch ruhige Weiterfahrt.",
                    " Gib kurz zurück, dass die Folgekurse schon Bescheid wissen.");
            else if (!string.IsNullOrEmpty(fact))
                replyHint = " Antworte direkt und natürlich mit dem vorgegebenen Inhalt per Du.";
            else if (sitLow.Contains("unwohl") || sitLow.Contains("rettungswagen") || sitLow.Contains("streitende") || sitLow.Contains("sicherheitsdienst"))
                replyHint = " Sag direkt per Du: Verstanden, Hilfe ist schon unterwegs zu dir.";
            else if (sitLow.Contains("rutschig") || sitLow.Contains("glätte") || sitLow.Contains("laub"))
                replyHint = " Bedanke dich knapp für die Warnung und sag ihm, er soll vorsichtig um die Kurven fahren.";
            else
                replyHint = Pick(
                    " Bestätige ganz knapp und betrieblich (z. B. 'Ist vermerkt', 'Steht im System', 'Gebongt').",
                    " Reagiere locker mit einem kurzen kollegialen Kommentar dazu.",
                    " Sag kurz, dass du es für die nächsten Kurse mit aufnimmst.");

            if (mood == DispatcherMood.Gereizt && !isEmergency)
                replyHint += " Kurz und knapp bleiben.";
        }
        else
        {
            if (sitLow.Contains("warten") || sitLow.Contains("umsteiger") || sitLow.Contains("nachtanschluss"))
                replyHint = " Sag direkt per Du zu, dass du eine Minute am Halt auf die Umsteiger wartest.";
            else if (sitLow.Contains("frei") || sitLow.Contains("gegenverkehr"))
                replyHint = " Antworte direkt per Du, ob die Strecke bei dir frei ist.";
            else
                replyHint = " Bedanke dich direkt per Du für die Warnung und sag, dass du dort aufpasst.";
        }

        string rolleText = colleagueReplies
            ? $"Busfahrer-Kollege in Wagen {sw2}"
            : $"Disponent in der ÖPNV-Leitstelle (Linienbusse) von {map}";

        string sysRep =
            $"Du bist {rolleText} (immer locker per Du, niemals Sie!).\n" +
            "Sprich immer in der Einzahl (ich/mir/du/dir, nicht wir/uns/euch). Antworte direkt und abwechslungsreich ohne steife Einleitungsfloskeln.\n" +
            $"Antworte in einem kurzen, sauberen deutschen Satz und schreibe kein 'Kommen' vor 'Ende'.{replyHint} Beende mit \"Ende.\".\n\n" +
            "Beispiele (Stil variieren!):\n" +
            $" - Betrieblich: \"Vermerkt {sw1}, steht jetzt im System. Ende.\"\n" +
            $" - Menschlich: \"Oh Mann {sw1}, schon wieder Ärger dort? Komm sicher durch. Ende.\"\n" +
            $" - Frage: \"Ja {sw1}, dein Ablöser steht schon an der Haltestelle bereit. Ende.\"\n" +
            $" - Kollege: \"Gebongt {sw1}, gut zu wissen – halt die Augen offen. Ende.\"";
        string userRep = string.IsNullOrEmpty(fact)
            ? $"Wagen {sw1} funkt: \"{drv}\""
            : $"Wagen {sw1} funkt: \"{drv}\"\n{fact}";

        string rep = await ChatAsync(sysRep, userRep, 160, 0.50, isPriority: false);
        if (string.IsNullOrWhiteSpace(rep) || rep.Length < 8 || rep.Length > 420)
        {
            if (_priorityWaiting > 0) return null;
            rep = colleagueReplies ? $"Alles klar {sw1}, danke dir für die Info. Ende." : $"Verstanden {sw1}, ist notiert und gute Weiterfahrt. Ende.";
        }

        return (drv, rep, false, colleagueReplies);
    }

    public async Task<string> GenerateEventCallAsync(
        string map, string myWagonSpoken, string line, string stop,
        string time, DispatcherMood mood, bool funMode,
        string eventSituation, bool asColleague = false, string colleagueWagonSpoken = "",
        bool isPriority = false, bool isBroadcast = false)
    {
        if (!IsReady) return null;

        string moodTxt = mood switch
        {
            DispatcherMood.Entspannt => "entspannt, freundlich, locker",
            DispatcherMood.Gestresst => "kurz angebunden, leicht im Stress, kollegial",
            _ => "trocken, direkt, professionell"
        };

        string sys = asColleague
            ? (eventSituation.Contains("vorbei")
                ? $"Du bist Stadtbus-Fahrer (Linie {line}) von Wagen {colleagueWagonSpoken} und fährst gerade an deinem Kollegen in Wagen {myWagonSpoken} vorbei.\n" +
                  "Sprich ihn kurz und kumpelhaft per Du an (1 kurzer, sauberer deutscher Satz). Beende mit \"Ende.\".\n\n" +
                  "Beispiel:\n" +
                  "Hey 1000, hier ist 1701 – gute Fahrt und ruhige Schicht noch! Ende."
                : (eventSituation.Contains("antwortet dir")
                    ? $"Du bist Stadtbus-Fahrer (Linie {line}) von Wagen {colleagueWagonSpoken} und reagierst kurz auf die Funk-Antwort deines Kollegen in Wagen {myWagonSpoken}.\n" +
                      "Antworte in EINEM ganz kurzen, sauberen, natürlichen deutschen Satz per Du und beende immer mit \"Ende.\".\n\n" +
                      "Beispiele:\n" +
                      "- Auf Gruß: \"Super 1000, freut mich – dir auch noch eine ruhige Schicht! Ende.\"\n" +
                      "- Auf Anschluss-Zusage: \"Top 1000, danke dir fürs Warten – meine Leute sind gleich bei dir! Ende.\"\n" +
                      "- Auf Absage: \"Alles klar 1000, kein Problem – dann nehmen sie den nächsten Bus. Gute Fahrt! Ende.\""
                    : $"Du bist Stadtbus-Fahrer (Linie {line}) von Wagen {colleagueWagonSpoken} und funkst direkt deinen Kollegen in Wagen {myWagonSpoken} an.\n" +
                      "Sprich ihn kurz, locker und direkt per Du an (1 kurzer, sauberer deutscher Satz). Bei einer Frage mit \"Kommen.\" beenden, sonst mit \"Ende.\".\n\n" +
                      "Beispiel:\n" +
                      "Hey 1000, hier ist 1605 am Bahnhof – ich hab noch zwei Umsteiger für dich, wartest du kurz? Kommen."))
            : isBroadcast
                ? $"Du bist Disponent in der ÖPNV-Leitstelle (Linienbusse) von {map} (Stimmung: {moodTxt}).\n" +
                  "Mache eine kurze, lockere Sammel-Durchsage an alle Fahrer im Netz (keine einzelne Wagennummer nennen, 1 bis 2 saubere deutsche Sätze). Schreibe Zahlen als Ziffern (z. B. 1000, 15, 30) und beende mit \"Ende.\".\n\n" +
                  "Beispiele:\n" +
                  "- Regen: \"Achtung an alle Wagen: Es fängt gerade an zu regnen, rechnet mit nassem Asphalt und mehr Fahrgästen. Gute Fahrt euch allen, Ende.\"\n" +
                  "- Feiertag: \"Allgemeine Info der Leitstelle an alle Linien: Schöne Feiertage euch allen und danke für euren Einsatz heute! Ende.\""
                : $"Du bist Disponent in der ÖPNV-Leitstelle (Linienbusse) von {map} (Stimmung: {moodTxt}).\n" +
                  $"Sprich Wagen {myWagonSpoken} (Linie {line}) am Funk kurz, locker und immer in der Einzahl per Du an (niemals Sie, niemals Ihr/wartet!).\n" +
                  "Nenne den konkreten Grund immer sofort im selben Spruch (keine geheimnisvollen Rätselfragen wie 'stimmts?'). Bei einer Frage mit \"Kommen.\" beenden, sonst mit \"Ende.\".\n\n" +
                  "Beispiele:\n" +
                  "- Tour-Start: \"Guten Abend Wagen 4201. Deine Linie ist freigegeben, gute Fahrt. Ende.\"\n" +
                  "- Vollbremsung: \"Leitstelle an 4201. Das System meldet eine Vollbremsung, ist bei dir alles in Ordnung? Kommen.\"\n" +
                  "- Verspätung: \"Hier Zentrale an 4201. Du liegst 5 Minuten hinter Plan, hängst du im Verkehr? Kommen.\"\n" +
                  "- Fahrgast-Anruf: \"Hier Leitstelle an 4201. In der Zentrale hat sich ein Fahrgast gemeldet – was war denn vorhin los? Kommen.\"";

        string user = isBroadcast
            ? $"Stadt: {map}, Uhrzeit: {time}. Anlass für Sammelruf an alle Wagen: {eventSituation}"
            : $"Ort: {stop}, Uhrzeit: {time}. Anlass: {eventSituation}";

        string res = await ChatAsync(sys, user, 160, 0.50, isPriority: isPriority, allowDu: !isBroadcast);
        if (string.IsNullOrWhiteSpace(res) || res.Length < 10 || res.Length > 420) return null;
        return res;
    }

    public async Task<(string drv, string ls)?> GenerateButtonExchangeAsync(
        string map, string myWagonSpoken, string line, string stop,
        string time, DispatcherMood mood, string actionSituation, bool includeLeitstelleReply = true)
    {
        if (!IsReady) return null;

        if (!includeLeitstelleReply)
        {
            string sysOne =
                $"Du bist Stadtbus-Fahrer (Linienbus) von Wagen {myWagonSpoken} auf Linie {line} in {map}.\n" +
                "Schreibe eine ultrakurze deutsche Funk-Quittierung (max. 8 Wörter). Schreibe Zahlen als Ziffern (z. B. 1000, 15, 30) und beende mit \"Ende.\".\n\n" +
                "Beispiel:\n" +
                "Verstanden Leitstelle, geht klar. Ende.";
            string one = await ChatAsync(sysOne, $"Situation: {actionSituation}", 140, 0.50, isPriority: true);
            if (string.IsNullOrWhiteSpace(one) || one.Length < 6 || one.Length > 160) return null;
            return (one, "");
        }

        string sysDrv =
            $"Du bist Stadtbus-Fahrer (Linienbus) von Wagen {myWagonSpoken} auf Linie {line} in {map}.\n" +
            "Melde der Leitstelle kurz, locker und in der Einzahl per Du das Problem (1 kurzer Satz auf natürlichem Deutsch). Formuliere frei und natürlich (schreib nicht die Beispiele ab!). Beende mit \"Kommen.\".\n\n" +
            "Beispiel:\n" +
            "Leitstelle von 4201, stehe hier komplett im Stau, nichts geht mehr. Kommen.";
        string drv = await ChatAsync(sysDrv, $"Meldungstyp: {actionSituation}, Ort: {stop}, Uhrzeit: {time}.", 140, 0.50, isPriority: true);
        if (string.IsNullOrWhiteSpace(drv) || drv.Length < 8) return null;

        string sysLs =
            $"Du bist Disponent in der ÖPNV-Leitstelle (Linienbusse) von {map} (Stimmung: {mood}).\n" +
            "Antworte deinem Fahrer kurz, kollegial und in der Einzahl per Du (1 kurzer Satz auf natürlichem Deutsch). Schreibe Zahlen als Ziffern (z. B. 1000, 15, 30) und beende mit \"Ende.\".\n\n" +
            "Beispiel:\n" +
            "Verstanden 4201, danke für die Info und komm gut durch. Ende.";
        string ls = await ChatAsync(sysLs, $"Wagen {myWagonSpoken} funkt: \"{drv}\"", 140, 0.50, isPriority: true);
        if (string.IsNullOrWhiteSpace(ls) || ls.Length < 8) return null;

        return (drv, ls);
    }

    public async Task<string> GenerateQuickDriverReplyAsync(
        string myWagon, string line, string stop, string incomingSpeaker, string incomingText,
        bool confirm, bool toColleague, string colleagueWagon)
    {
        if (!IsReady) return null;
        string intent = confirm
            ? "ZUSTIMMUNG / JA / POSITIV / ALLES KLAR"
            : "ABLEHNUNG / NEIN / NEGATIV / GEHT LEIDER NICHT";
        string sys = toColleague
            ? $"Du bist Stadtbus-Fahrer von Wagen {myWagon} (Linie {line}). Dein Busfahrer-Kollege (Wagen {colleagueWagon}) hat dich gerade angefunkt.\n" +
              $"Antworte ihm direkt, locker und in sauberem, natürlichem Deutsch per Du in EINEM kurzen Satz mit klarer Tendenz: {intent}.\n" +
              "Geh genau auf das ein, was er gesagt hat (kein Warten versprechen, wenn er nicht danach gefragt hat!). Beende IMMER mit \"Kommen.\".\n\n" +
              "Beispiele:\n" +
              $"- Gruß (Ja): \"Ja {colleagueWagon}, hier {myWagon} – alles bestens bei mir, gute Fahrt dir auch! Kommen.\"\n" +
              $"- Anschluss (Ja): \"Alles klar {colleagueWagon}, ich warte kurz auf deine Umsteiger. Kommen.\"\n" +
              $"- Anschluss (Nein): \"Sorry {colleagueWagon}, ich hänge selbst in der Zeit und muss leider direkt weiter. Kommen.\""
            : $"Du bist Stadtbus-Fahrer von Wagen {myWagon} (Linie {line}) bei {stop}. Die Leitstelle hat dich gerade angefunkt.\n" +
              $"Antworte ihr direkt, locker und in sauberem, natürlichem Deutsch per Du in EINEM kurzen Satz mit klarer Tendenz: {intent}.\n" +
              "Geh genau auf die Nachricht der Leitstelle ein und beende IMMER mit \"Kommen.\".\n\n" +
              "Beispiele:\n" +
              $"- Fahrbereit (Ja): \"Verstanden Leitstelle, hier {myWagon} – alles in Ordnung, der Bus ist fahrbereit. Kommen.\"\n" +
              $"- Verstärker (Nein): \"Danke Leitstelle, hier {myWagon} – kein Verstärker nötig, ich schaffe das noch. Kommen.\"\n" +
              $"- Fundsache (Ja): \"Ja Leitstelle, hier {myWagon} – hab ich hinten gefunden, gebe ich nachher auf dem Hof ab. Kommen.\"";
        string user = !string.IsNullOrWhiteSpace(incomingText)
            ? $"{incomingSpeaker} hat gerade gefunkt: \"{incomingText}\"\n" +
              (confirm
                ? "WICHTIG: Antworte eindeutig mit JA / ZUSTIMMUNG / POSITIV! Deine kurze Antwort:"
                : "WICHTIG: Antworte eindeutig mit NEIN / NEGATIV / ABLEHNUNG (NICHT zustimmen, NICHT 'ja' oder 'klar' sagen)! Deine kurze Absage-Antwort:")
            : $"Kurze {(confirm ? "Verstanden-/Bestätigungs-" : "Negativ-/Absage-")}Meldung an die Leitstelle von Wagen {myWagon}.";

        string res = await ChatAsync(sys, user, 120, 0.35, isPriority: true);
        if (string.IsNullOrWhiteSpace(res) || res.Length < 5 || res.Length > 220) return null;
        res = Regex.Replace(res, @",?\s*komm\s+ich[.!]?$", "", RegexOptions.IgnoreCase).Trim();
        if (!Regex.IsMatch(res, @"\b(Kommen|Ende)[.!?]?$", RegexOptions.IgnoreCase))
            res = res.TrimEnd('.', '!', ',', ' ') + ". Kommen.";
        return res;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopServer();
        _http.Dispose();
        _genLock.Dispose();
    }
}