using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TheBusFunkApp;

public sealed class OverlaySnapshot
{
    public string Line { get; set; } = "----";
    public string StatusCode { get; set; } = "S1 BEREIT";
    public string LcdLine1 { get; set; } = "S1 BEREIT";
    public string LcdLine2 { get; set; } = "KANAL ----";
    public string LedMode { get; set; } = "idle";
    public string Speaker { get; set; } = "";
    public string Text { get; set; } = "";
    public bool ShowBubble { get; set; }
    public bool HasImage { get; set; }
}

public sealed class OverlayServer : IDisposable
{
    public const int Port = 38471;
    private readonly string _menuDir;
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly object _lock = new();
    private OverlaySnapshot _snap = new();
    private string _lastSpeaker = "";
    private string _lastText = "";
    private DateTime _msgUntil = DateTime.MinValue;
    private bool _running;

    public OverlayServer(string menuDir)
    {
        _menuDir = menuDir;
        try
        {
            _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
            _listener.Start();
            _running = true;
            Task.Run(ListenLoop);
        }
        catch { _running = false; }
    }

    public void NotifyMessage(string speaker, string text)
    {
        lock (_lock)
        {
            _lastSpeaker = speaker ?? "";
            _lastText = text ?? "";
            _msgUntil = DateTime.UtcNow.AddSeconds(5);
        }
    }

    public OverlaySnapshot UpdateAndGet(string line, string fmsStatus, string ledMode, string lcd2, bool isSpeaking, string activeSpeaker, bool isPtt, string myWagon)
    {
        lock (_lock)
        {
            if (isSpeaking || isPtt) _msgUntil = DateTime.UtcNow.AddSeconds(4);
            string ch = string.IsNullOrWhiteSpace(line) ? "----" : line.Trim();
            string curSpk = !string.IsNullOrWhiteSpace(activeSpeaker) ? activeSpeaker : _lastSpeaker;

            string l1;
            if (isPtt) l1 = $"TX: DU ({myWagon})";
            else if (isSpeaking && !string.IsNullOrEmpty(curSpk)) l1 = FormatLcdSpeaker(curSpk, myWagon);
            
            else l1 = fmsStatus;

            string l2 = (string.IsNullOrWhiteSpace(lcd2) ? $"KANAL {ch}" : lcd2).ToUpperInvariant();
            bool showBubble = !string.IsNullOrWhiteSpace(_lastText) && (isSpeaking || DateTime.UtcNow < _msgUntil);

            _snap = new OverlaySnapshot
            {
                Line = ch,
                StatusCode = fmsStatus,
                LcdLine1 = TrimLcd(l1),
                LcdLine2 = TrimLcd(l2),
                LedMode = ledMode,
                Speaker = _lastSpeaker,
                Text = _lastText,
                ShowBubble = showBubble,
                HasImage = File.Exists(Path.Combine(_menuDir, "funkgeraet.png"))
            };
            return _snap;
        }
    }

    private static string FormatLcdSpeaker(string s, string myWagon)
    {
        if (s.Contains("(DU)", StringComparison.OrdinalIgnoreCase)) return $"TX: WAGEN {myWagon}";
        if (s.StartsWith("LEITSTELLE", StringComparison.OrdinalIgnoreCase)) return "RX: LEITSTELLE";
        int idx = s.IndexOf('(');
        string c = idx > 0 ? s[..idx].Trim() : s;
        return "RX: " + c;
    }

    private static string TrimLcd(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Length > 21 ? s[..21] : s;
    }

    private async Task ListenLoop()
    {
        while (_running && !_cts.IsCancellationRequested)
        {
            try
            {
                var ctx = await _listener.GetContextAsync();
                _ = Task.Run(() => HandleRequest(ctx));
            }
            catch { break; }
        }
    }

    private void HandleRequest(HttpListenerContext ctx)
    {
        try
        {
            string path = ctx.Request.Url?.AbsolutePath ?? "/";
            if (path.Equals("/state", StringComparison.OrdinalIgnoreCase))
            {
                OverlaySnapshot copy;
                lock (_lock) { copy = _snap; }
                byte[] buf = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(copy));
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.AddHeader("Cache-Control", "no-store");
                ctx.Response.OutputStream.Write(buf, 0, buf.Length);
            }
            else if (path.Equals("/funkgeraet.png", StringComparison.OrdinalIgnoreCase))
            {
                string img = Path.Combine(_menuDir, "funkgeraet.png");
                if (File.Exists(img))
                {
                    byte[] bytes = File.ReadAllBytes(img);
                    ctx.Response.ContentType = "image/png";
                    ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                }
                else { ctx.Response.StatusCode = 404; }
            }
            else
            {
                byte[] html = Encoding.UTF8.GetBytes(BuildHtml());
                ctx.Response.ContentType = "text/html; charset=utf-8";
                ctx.Response.OutputStream.Write(html, 0, html.Length);
            }
        }
        catch { }
        finally { try { ctx.Response.Close(); } catch { } }
    }

    private static string BuildHtml() => """
<!DOCTYPE html>
<html lang="de">
<head>
<meta charset="utf-8">
<title>TheBusFunk OBS Overlay</title>
<style>
  * { box-sizing: border-box; margin: 0; padding: 0; }
  html, body { background: transparent; overflow: hidden; font-family: 'Segoe UI', Arial, sans-serif; }
  .wrap { display: flex; align-items: flex-start; gap: 16px; padding: 14px; }
  .handset { position: relative; width: 205px; height: 650px; flex-shrink: 0; }
  .handset img { position: relative; width: 100%; height: 100%; object-fit: contain; z-index: 2; pointer-events: none; display: block; }
  .lcd {
    position: absolute; left: 16.5%; top: 8.4%; width: 66.5%; height: 13.8%;
    background: linear-gradient(180deg, #8ccf52 0%, #6eb43b 100%);
    border-radius: 3px; padding: 6px 6px; z-index: 3;
    display: flex; flex-direction: column; justify-content: center; gap: 4px;
    font-family: 'Consolas', 'Courier New', monospace; font-weight: 700; color: #102408;
    text-shadow: 0 1px 0 rgba(255,255,255,0.22);
    box-shadow: inset 0 2px 7px rgba(0,0,0,0.65);
    transition: filter 0.15s;
  }
  .lcd.lit { filter: brightness(1.16); box-shadow: inset 0 2px 7px rgba(0,0,0,0.5), 0 0 14px rgba(130, 235, 80, 0.55); }
  .lcd-l1 { font-size: 11.5px; letter-spacing: 0.2px; white-space: nowrap; overflow: hidden; }
  .lcd-l2 { font-size: 10.5px; opacity: 0.92; white-space: nowrap; overflow: hidden; }
  .led {
    position: absolute; left: 21.5%; top: 5.2%; width: 37.0%; height: 2.2%;
    border-radius: 2px; z-index: 4; background: rgba(20,24,32,0.55); transition: all 0.12s;
  }
  .led.rx { background: #34d399; box-shadow: 0 0 14px #34d399, 0 0 4px #fff; }
  .led.tx { background: #ff3b3b; box-shadow: 0 0 16px #ff3b3b, 0 0 5px #fff; }
  .led.think { background: #fbbf24; box-shadow: 0 0 12px #fbbf24; animation: blink 0.6s infinite alternate; }
  .led.alarm { background: #ff2222; box-shadow: 0 0 18px #ff2222; animation: blink 0.35s infinite alternate; }
  @keyframes blink { from { opacity: 0.35; } to { opacity: 1; } }

  .fallback-body {
    width: 200px; background: linear-gradient(160deg, #272b33 0%, #15181e 100%);
    border: 2px solid #3a404d; border-radius: 18px; padding: 16px 14px 20px;
    box-shadow: 0 12px 30px rgba(0,0,0,0.65); color: #cbd5e1;
  }
  .fb-led { width: 64px; height: 9px; border-radius: 3px; background: #1c2029; margin-bottom: 10px; }
  .fb-led.rx { background: #34d399; box-shadow: 0 0 12px #34d399; }
  .fb-led.tx { background: #ff3b3b; box-shadow: 0 0 14px #ff3b3b; }
  .fb-led.think { background: #fbbf24; box-shadow: 0 0 12px #fbbf24; animation: blink 0.6s infinite alternate; }
  .fb-lcd {
    background: linear-gradient(180deg, #8ccf52 0%, #6eb43b 100%); border: 3px solid #0d0f13;
    border-radius: 5px; padding: 8px; margin-bottom: 14px; font-family: 'Consolas', monospace;
    font-weight: 700; color: #102408; min-height: 54px; display: flex; flex-direction: column; justify-content: center;
  }
  .fb-grid { display: grid; grid-template-columns: repeat(3, 1fr); gap: 7px; }
  .fb-key { background: #bfc5ce; color: #111; border-radius: 4px; text-align: center; font-size: 11px; font-weight: 700; padding: 6px 0; box-shadow: 0 2px 0 #555; }

  .bubble {
    margin-top: 44px; max-width: 420px; min-width: 260px;
    background: rgba(14, 17, 24, 0.90); border: 1.5px solid #334155;
    border-left: 4px solid #f59e0b; border-radius: 10px; padding: 12px 15px;
    color: #f1f5f9; box-shadow: 0 10px 26px rgba(0,0,0,0.55);
    opacity: 0; transform: translateX(-10px); transition: all 0.25s ease;
  }
  .bubble.show { opacity: 1; transform: translateX(0); }
  .bubble.rx { border-left-color: #34d399; }
  .bubble.tx { border-left-color: #f87171; }
  .b-head { display: flex; justify-content: space-between; font-size: 11px; font-weight: 700; letter-spacing: 0.6px; color: #f59e0b; margin-bottom: 5px; }
  .bubble.rx .b-head { color: #38bdf8; }
  .bubble.tx .b-head { color: #34d399; }
  .b-text { font-size: 15px; line-height: 1.38; color: #f8fafc; }
</style>
</head>
<body>
<div class="wrap">
  <div id="hsReal" class="handset" style="display:none;">
    <div id="led" class="led"></div>
    <div style="position:absolute;left:14.0%;top:7.8%;width:71.5%;height:15.2%;background:#6eb43b;border-radius:4px;z-index:1;"></div>
    <div id="lcd" class="lcd">
      <div id="l1" class="lcd-l1">S1 BEREIT</div>
      <div id="l2" class="lcd-l2">KANAL ----</div>
    </div>
    <img id="hsImg" src="/funkgeraet.png" alt="Funkgeraet">
  </div>

  <div id="hsFb" class="fallback-body" style="display:none;">
    <div id="fbLed" class="fb-led"></div>
    <div class="fb-lcd">
      <div id="fbL1" class="lcd-l1">S1 BEREIT</div>
      <div id="fbL2" class="lcd-l2">KANAL ----</div>
    </div>
    <div class="fb-grid">
      <div class="fb-key">Z1</div><div class="fb-key">Z2</div><div class="fb-key">R I</div>
      <div class="fb-key">Z3</div><div class="fb-key">Z4</div><div class="fb-key">R II</div>
      <div class="fb-key">SPV</div><div class="fb-key">◄</div><div class="fb-key">►</div>
      <div class="fb-key">1</div><div class="fb-key">2</div><div class="fb-key">3</div>
      <div class="fb-key">4</div><div class="fb-key">5</div><div class="fb-key">6</div>
      <div class="fb-key">7</div><div class="fb-key">8</div><div class="fb-key">9</div>
      <div class="fb-key">*</div><div class="fb-key">0</div><div class="fb-key">#</div>
    </div>
  </div>

  <div id="bubble" class="bubble">
    <div class="b-head"><span id="bSpk">LEITSTELLE</span><span id="bCh">L----</span></div>
    <div id="bTxt" class="b-text">Bereit auf Kanal.</div>
  </div>
</div>
<script>
  const qs = new URLSearchParams(location.search);
  const showText = qs.get('text') !== '0';
  const alwaysBubble = qs.get('always') === '1';
  const hsImg = document.getElementById('hsImg');
  const hsReal = document.getElementById('hsReal');
  const hsFb = document.getElementById('hsFb');
  const lcd = document.getElementById('lcd');

  hsImg.onload = () => {
    hsReal.style.display = 'block';
    hsFb.style.display = 'none';
    try {
      const c = document.createElement('canvas');
      c.width = hsImg.naturalWidth; c.height = hsImg.naturalHeight;
      const ctx = c.getContext('2d');
      ctx.drawImage(hsImg, 0, 0);
      const px = ctx.getImageData(Math.floor(c.width * 0.45), Math.floor(c.height * 0.16), 1, 1).data;
      lcd.style.zIndex = (px[3] < 180) ? '1' : '3';
    } catch { lcd.style.zIndex = '3'; }
  };
  hsImg.onerror = () => { hsReal.style.display = 'none'; hsFb.style.display = 'block'; };

  async function poll() {
    try {
      const r = await fetch('/state', { cache: 'no-store' });
      const s = await r.json();
      document.getElementById('l1').textContent = s.LcdLine1 || 'S1 BEREIT';
      document.getElementById('l2').textContent = s.LcdLine2 || '';
      document.getElementById('fbL1').textContent = s.LcdLine1 || 'S1 BEREIT';
      document.getElementById('fbL2').textContent = s.LcdLine2 || '';
      document.getElementById('led').className = 'led ' + (s.LedMode || '');
      document.getElementById('fbLed').className = 'fb-led ' + (s.LedMode || '');
      lcd.className = 'lcd' + ((s.LedMode === 'rx' || s.LedMode === 'tx') ? ' lit' : '');

      const bub = document.getElementById('bubble');
      if (showText && (s.ShowBubble || alwaysBubble) && s.Text) {
        document.getElementById('bSpk').textContent = s.Speaker || 'FUNK';
        document.getElementById('bCh').textContent = 'KANAL ' + (s.Line || '--');
        document.getElementById('bTxt').textContent = s.Text;
        bub.className = 'bubble show ' + (s.LedMode === 'tx' ? 'tx' : (s.Speaker.includes('WAGEN') ? 'rx' : ''));
      } else { bub.className = 'bubble'; }
    } catch {}
  }
  setInterval(poll, 250);
  poll();
</script>
</body>
</html>
""";

    public void Dispose()
    {
        _running = false;
        _cts.Cancel();
        try { _listener.Stop(); } catch { }
        try { _listener.Close(); } catch { }
    }
}