using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using MediaPlayer = System.Windows.Media.MediaPlayer;

namespace BusStopRadarApp;

public class DoubleBufferedPanel : Panel
{
    public DoubleBufferedPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        UpdateStyles();
    }
}

public class MainForm : Form
{
    private readonly bool _autoStarted;
    private readonly string _menuDir;
    private readonly string _modDir;
    private readonly string _stopsFile;
    private readonly string _settingsFile;
    private readonly string _customCssFile;
    private readonly string _bonSoundPath;
    private readonly string _spruecheFile;

    private readonly Color _bgColor = Color.FromArgb(14, 15, 19);
    private readonly Color _headerBg = Color.FromArgb(22, 24, 30);
    private readonly Color _subHeaderBg = Color.FromArgb(18, 20, 25);
    private readonly Color _rowBg = Color.FromArgb(18, 20, 26);
    private readonly Color _rowActiveBg = Color.FromArgb(30, 34, 44);
    private readonly Color _rowPaxBg = Color.FromArgb(18, 36, 32);
    private readonly Color _borderLine = Color.FromArgb(38, 42, 52);
    private readonly Color _textColor = Color.FromArgb(243, 244, 246);
    private readonly Color _mutedColor = Color.FromArgb(127, 135, 150);
    private readonly Color _greenText = Color.FromArgb(52, 211, 153);
    private readonly Color _yellowText = Color.FromArgb(251, 191, 36);
    private readonly Color _redText = Color.FromArgb(248, 113, 113);
    private readonly Color _cyanText = Color.FromArgb(56, 189, 248);

    private readonly Font _fontHeader;
    private readonly Font _fontBold;
    private readonly Font _fontNorm;
    private readonly Font _fontSmall;
    private readonly Font _fontMono = new("Consolas", 8.5f, FontStyle.Regular);

    private readonly AppSettings _cfg = new();
    private readonly Dictionary<string, ThemePreset> _presets;
    private readonly HttpOverlayServer _httpServer;
    private readonly MediaPlayer _bonPlayer = new();

    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly System.Windows.Forms.Timer _scrollTimer = new();
    private readonly System.Windows.Forms.Timer _bonAnimTimer = new();
    private readonly System.Windows.Forms.Timer _marqueeTimer = new();

    // UI Controls
    private Panel _pnlHeader, _pnlAccent, _pnlSub, _pnlSummary, _pnlBonOverlay, _pnlBonPaper, _pnlSettings;
    private DoubleBufferedPanel _pnlList;
    private Label _lblTitle, _lblClock, _lblLineBadge, _lblBusInfo, _lblBusModelHdr;
    private Label _lblStopBadge, _lblWheelBadge, _lblQueueBadge, _lblSumValues, _lblObsUrl, _lblBonText, _lblUpdate;
    private Label _lblColTime, _lblColDev, _lblColStop, _lblColDist;
    private Label _lblSetHead, _lblVol, _lblWinOp, _lblObsOp, _lblPreset, _lblAnzeige;
    private Button _btnPrintBon, _btnSettings, _btnLang, _btnCloseSet, _btnColor, _btnUploadLogo, _btnResetLogo, _btnCss, _btnBons;
    private CheckBox _chkTopMost, _chkOverlay, _chkMute, _chkShowBoarding, _chkShowAlighting, _chkShowTickets;
    private TrackBar _trkVol, _trkWinOp, _trkObsOp;
    private ComboBox _cmbPreset;
    private Button _btnDualPcFw;

    private bool _isEn;
    private string T(string de, string en) => _isEn ? en : de;

    private void ResolveLanguage()
    {
        string p = (_cfg.Language ?? "auto").ToLowerInvariant();
        if (p == "en") _isEn = true;
        else if (p == "de") _isEn = false;
        else _isEn = !CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("de", StringComparison.OrdinalIgnoreCase);
    }

    // Row Pool
    private sealed class RowControlSet
    {
        public Panel Row;
        public Panel Accent;
        public Label LTime, LTime2, LArrOff, LDepOff, LName, LDist, LPax;
    }
    private readonly List<RowControlSet> _rowPool = new();
    private string _lastStructKey = "";

    // State
    private readonly Dictionary<string, StopHistoryEntry> _stopHistory = new();
    private string _busModelName = "";
    private string _lastTourSig = "";
    private int _lastTourIdx = -1;
    private int _reachedStopIdx = -1;
    private string _lastValidOffset = "";
    private bool _lastFinished;
    private int _tourStartAcc = -1, _tourStartProp = -1, _tourStartBrk = -1, _tourStartSpd = -1;
    private bool _bonVisible;
    private bool _bonPrintedForTour;
    private int _bonTriggerId;
    private string _currentBonCat = "bereit";
    private string _currentBonRating = "Bereit für die erste Fahrt!";
    private string _lastBonRating = "";
    private BonPayload _frozenBon;
    private ObsPayload _lastObsPayload;
    private DateTime _bonAnimStart = DateTime.UtcNow;
    private const double BonAnimDurSec = 19.0;

    private bool _sawGameRunning;
    private bool _isBusRunning;
    private bool _loadingCfg;
    private bool _manualScroll;
    private double _manualScrollRow;
    private int _lastKnownScrollY;
    private int _lastAutoScrollIdx = -1;
    private bool _isAutoScrolling;
    private double _mqPos;
    private int _mqDir = 1;
    private int _mqPause = 35;
    private Point _dragPoint = Point.Empty;
    private string _lanIp = "";
    private string _dualPcUrl = "http://localhost:38450/";
    private string _updateUrl = "";

    public MainForm(bool autoStarted)
    {
        _autoStarted = autoStarted;
        _menuDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        _modDir = Directory.GetParent(_menuDir)?.FullName ?? _menuDir;
        _stopsFile = Path.Combine(_modDir, "ipc", "stops.json");
        _settingsFile = Path.Combine(_menuDir, "settings.json");
        _customCssFile = Path.Combine(_menuDir, "custom.css");
        _bonSoundPath = Path.Combine(_menuDir, "sounds", "Druckersound.mp3");
        _spruecheFile = Path.Combine(_menuDir, "sprueche.json");

        bool hasBahn = FontFamily.Families.Any(f => f.Name.Equals("Bahnschrift", StringComparison.OrdinalIgnoreCase));
        string uiFont = hasBahn ? "Bahnschrift" : "Segoe UI";
        _fontHeader = new Font(uiFont, 11.5f, FontStyle.Bold);
        _fontBold = new Font(uiFont, 9.5f, FontStyle.Bold);
        _fontNorm = new Font(uiFont, 9f, FontStyle.Regular);
        _fontSmall = new Font(uiFont, 8f, FontStyle.Regular);

        _presets = BuildPresets();
        LoadSettings();
        ResolveLanguage();
        DetectLanIp();

        _httpServer = new HttpOverlayServer(_menuDir, 38450);
        _httpServer.Start();

        InitUI();
        ApplyAllSettings();
        ApplyLanguage();

        _timer.Interval = 250;
        _timer.Tick += (_, _) => OnMainTick();
        _timer.Start();

        _scrollTimer.Interval = 120;
        _scrollTimer.Tick += (_, _) => OnScrollTick();
        _scrollTimer.Start();

        _bonAnimTimer.Interval = 30;
        _bonAnimTimer.Tick += (_, _) => OnBonAnimTick();

        _marqueeTimer.Interval = 40;
        _marqueeTimer.Tick += (_, _) => OnMarqueeTick();
        _marqueeTimer.Start();

        _isBusRunning = IsGameRunning();
        UpdateStopUI();
        _ = CheckForUpdatesAsync();
    }

    private Dictionary<string, ThemePreset> BuildPresets() => new()
    {
        ["BSAG Bremen"]           = new() { Brand = "BSAG",        Logo = "bsag.svg",        Accent = "#E30613", Text = "#ffffff", HeaderBg = "#E30613", HeaderText = "#ffffff", CardBg = "#111217", PanelBg = "#1a1c24" },
        ["BVG Berlin"]            = new() { Brand = "BVG",         Logo = "bvg.svg",         Accent = "#FFCE00", Text = "#000000", HeaderBg = "#FFCE00", HeaderText = "#000000", CardBg = "#0d0e11", PanelBg = "#17191e" },
        ["HVV Hamburg"]           = new() { Brand = "hvv",         Logo = "hvv.svg",         Accent = "#EE1C25", Text = "#ffffff", HeaderBg = "#003B7E", HeaderText = "#ffffff", CardBg = "#081424", PanelBg = "#0f213a" },
        ["MVG München"]           = new() { Brand = "MVG",         Logo = "mvg.svg",         Accent = "#00539F", Text = "#ffffff", HeaderBg = "#00539F", HeaderText = "#ffffff", CardBg = "#0c1420", PanelBg = "#142133" },
        ["KVB Köln"]              = new() { Brand = "KVB",         Logo = "kvb.svg",         Accent = "#EE1C24", Text = "#ffffff", HeaderBg = "#EE1C24", HeaderText = "#ffffff", CardBg = "#1a1718", PanelBg = "#231F20" },
        ["NEW Mönchengladbach"]   = new() { Brand = "NEW",         Logo = "new.svg",         Accent = "#FFCC00", Text = "#00354E", HeaderBg = "#0081C3", HeaderText = "#ffffff", CardBg = "#071c29", PanelBg = "#00354E" },
        ["westVerkehr Heinsberg"] = new() { Brand = "westVerkehr", Logo = "westverkehr.svg", Accent = "#0082C3", Text = "#ffffff", HeaderBg = "#0082C3", HeaderText = "#ffffff", CardBg = "#0a1621", PanelBg = "#102436" },
        ["DB Regio"]              = new() { Brand = "DB",          Logo = "db.svg",          Accent = "#EC0016", Text = "#ffffff", HeaderBg = "#EC0016", HeaderText = "#ffffff", CardBg = "#14171d", PanelBg = "#202530" },
        ["Eigene Farbe"]          = new() { Brand = "BUS",         Logo = "",                Accent = "#E30613", Text = "#ffffff", HeaderBg = "#E30613", HeaderText = "#ffffff", CardBg = "#111217", PanelBg = "#191b22" }
    };

    private void DetectLanIp()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(ua.Address) &&
                        !ua.Address.ToString().StartsWith("169.254."))
                    {
                        _lanIp = ua.Address.ToString();
                        _dualPcUrl = $"http://{_lanIp}:38450/";
                        return;
                    }
                }
            }
        }
        catch { }
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsFile)) return;
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsFile, Encoding.UTF8));
            if (loaded != null)
            {
                _cfg.TopMost = loaded.TopMost;
                _cfg.OverlayMode = loaded.OverlayMode;
                _cfg.Muted = loaded.Muted;
                _cfg.Volume = Math.Clamp(loaded.Volume, 0, 100);
                _cfg.WinOpacity = Math.Clamp(loaded.WinOpacity, 35, 100);
                _cfg.ObsOpacity = Math.Clamp(loaded.ObsOpacity, 20, 100);
                if (!string.IsNullOrWhiteSpace(loaded.Preset)) _cfg.Preset = loaded.Preset;
                if (!string.IsNullOrWhiteSpace(loaded.AccentHex)) _cfg.AccentHex = loaded.AccentHex;
                if (!string.IsNullOrWhiteSpace(loaded.AccentTextHex)) _cfg.AccentTextHex = loaded.AccentTextHex;
                _cfg.CustomLogo = loaded.CustomLogo ?? "";
                _cfg.ShowBoarding = loaded.ShowBoarding;
                _cfg.ShowAlighting = loaded.ShowAlighting;
                _cfg.ShowTickets = loaded.ShowTickets;
                if (!string.IsNullOrWhiteSpace(loaded.Language)) _cfg.Language = loaded.Language;
            }
        }
        catch { }
    }

    private void SaveSettings()
    {
        try
        {
            File.WriteAllText(_settingsFile, JsonSerializer.Serialize(_cfg, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        catch { }
    }

    private (ThemePreset preset, string logoUrl) GetActiveTheme()
    {
        ThemePreset p;
        if (_cfg.Preset == "Eigene Farbe" || !_presets.TryGetValue(_cfg.Preset, out var found))
        {
            p = new ThemePreset
            {
                Brand = "BUS",
                Logo = "",
                Accent = _cfg.AccentHex,
                Text = _cfg.AccentTextHex,
                HeaderBg = _cfg.AccentHex,
                HeaderText = _cfg.AccentTextHex,
                CardBg = "#111217",
                PanelBg = "#191b22"
            };
        }
        else p = found;

        string logoUrl = "";
        if (!string.IsNullOrEmpty(_cfg.CustomLogo) && File.Exists(Path.Combine(_menuDir, "logos", _cfg.CustomLogo)))
            logoUrl = "/logos/" + _cfg.CustomLogo;
        else if (!string.IsNullOrEmpty(p.Logo) && File.Exists(Path.Combine(_menuDir, "logos", p.Logo)))
            logoUrl = "/logos/" + p.Logo;
        return (p, logoUrl);
    }

    private string GetRandomBonSpruch(string category)
    {
        if (_isEn)
        {
            var enMap = new Dictionary<string, string[]>
            {
                ["bereit"]    = new[] { "Ready for the first shift!", "Engine warm, doors ready!" },
                ["top"]       = new[] { "Swiss watch precision!", "On time like a pro!", "Five-star bus driver!" },
                ["zu_frueh"]  = new[] { "Speedrunner on the timetable!", "Arrived before the passengers!" },
                ["sehr_spaet"]= new[] { "Better late than never!", "Traffic was intense today!" },
                ["solide"]    = new[] { "Solid shift, safe arrival!", "Good ride, happy passengers!" },
                ["abenteuer"] = new[] { "An unforgettable adventure!", "Wild shift, everyone survived!" }
            };
            if (enMap.TryGetValue(category, out var arr) && arr.Length > 0)
                return arr[Random.Shared.Next(arr.Length)];
            return "Safe travels!";
        }
        try
        {
            if (File.Exists(_spruecheFile))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_spruecheFile, Encoding.UTF8));
                if (doc.RootElement.TryGetProperty(category, out var arr) && arr.ValueKind == JsonValueKind.Array && arr.GetArrayLength() > 0)
                {
                    var items = arr.EnumerateArray().Select(e => e.GetString()).Where(s => !string.IsNullOrEmpty(s)).ToList();
                    if (items.Count > 1) items = items.Where(s => s != _lastBonRating).ToList();
                    if (items.Count > 0)
                    {
                        string pick = items[Random.Shared.Next(items.Count)];
                        _lastBonRating = pick;
                        return pick;
                    }
                }
            }
        }
        catch { }
        return "Gute Fahrt!";
    }

    private void InitUI()
    {
        Text = $"Fahrtverlauf - The Bus  v{Program.AppVersion}";
        Size = new Size(440, 588);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _bgColor;
        ForeColor = _textColor;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        // Header
        _pnlHeader = new Panel { Location = new Point(0, 0), Size = new Size(440, 82), BackColor = _headerBg };
        Controls.Add(_pnlHeader);

        _pnlAccent = new Panel { Location = new Point(0, 0), Size = new Size(440, 3), BackColor = Color.FromArgb(225, 29, 72) };
        _pnlHeader.Controls.Add(_pnlAccent);

        _lblTitle = new Label { Text = "FAHRTVERLAUF", Font = _fontSmall, ForeColor = _textColor, Location = new Point(14, 9), Size = new Size(118, 18) };
        _pnlHeader.Controls.Add(_lblTitle);

        _lblStopBadge = new Label
        {
            Text = "STOP",
            Font = _fontSmall,
            BackColor = Color.FromArgb(220, 38, 38),
            ForeColor = Color.White,
            Location = new Point(134, 8),
            Size = new Size(38, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false
        };
                _pnlHeader.Controls.Add(_lblStopBadge);

        _lblWheelBadge = new Label
        {
            Text = "\u267F",
            Font = _fontSmall,
            BackColor = Color.FromArgb(2, 132, 199),
            ForeColor = Color.White,
            Location = new Point(175, 8),
            Size = new Size(22, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false
        };
        _pnlHeader.Controls.Add(_lblWheelBadge);

        _lblQueueBadge = new Label
        {
            Text = "KASSE: 1",
            Font = _fontSmall,
            BackColor = Color.FromArgb(217, 119, 6),
            ForeColor = Color.White,
            Location = new Point(218, 8),
            Size = new Size(64, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false
        };
        _pnlHeader.Controls.Add(_lblQueueBadge);

        _lblClock = new Label
        {
            Text = "Standby",
            Font = _fontBold,
            ForeColor = _textColor,
            Location = new Point(250, 8),
            Size = new Size(68, 18),
            TextAlign = ContentAlignment.MiddleRight
        };
        _pnlHeader.Controls.Add(_lblClock);

        _btnLang = new Button
        {
            Text = "DE",
            Font = _fontSmall,
            Location = new Point(322, 6),
            Size = new Size(34, 22),
            Padding = Padding.Empty,
            FlatStyle = FlatStyle.Flat,
            BackColor = _subHeaderBg,
            ForeColor = _textColor,
            Cursor = Cursors.Hand
        };
        _btnLang.FlatAppearance.BorderColor = _borderLine;
        _btnLang.Click += (_, _) =>
        {
            _cfg.Language = _isEn ? "de" : "en";
            ResolveLanguage();
            ApplyLanguage();
            SaveSettings();
        };
        _pnlHeader.Controls.Add(_btnLang);

        _btnPrintBon = new Button
        {
            Text = "🧾",
            Font = _fontSmall,
            Location = new Point(360, 6),
            Size = new Size(28, 22),
            FlatStyle = FlatStyle.Flat,
            BackColor = _subHeaderBg,
            ForeColor = _textColor,
            Cursor = Cursors.Hand
        };
        _btnPrintBon.FlatAppearance.BorderColor = _borderLine;
        _btnPrintBon.Click += (_, _) => SetBonVisible(!_bonVisible);
        _pnlHeader.Controls.Add(_btnPrintBon);

        _btnSettings = new Button
        {
            Text = "⚙",
            Font = _fontSmall,
            Location = new Point(392, 6),
            Size = new Size(28, 22),
            FlatStyle = FlatStyle.Flat,
            BackColor = _subHeaderBg,
            ForeColor = _textColor,
            Cursor = Cursors.Hand
        };
        _btnSettings.FlatAppearance.BorderColor = _borderLine;
        _btnSettings.Click += (_, _) =>
        {
            _pnlSettings.Visible = !_pnlSettings.Visible;
            if (_pnlSettings.Visible) _pnlSettings.BringToFront();
        };
        _pnlHeader.Controls.Add(_btnSettings);

        _lblLineBadge = new Label
        {
            Text = "--",
            Font = _fontHeader,
            BackColor = Color.FromArgb(225, 29, 72),
            ForeColor = Color.White,
            Location = new Point(14, 34),
            Size = new Size(56, 36),
            TextAlign = ContentAlignment.MiddleCenter
        };
        _pnlHeader.Controls.Add(_lblLineBadge);

        var pnlMarquee = new Panel { Location = new Point(80, 34), Size = new Size(340, 22), BackColor = Color.Transparent };
        _pnlHeader.Controls.Add(pnlMarquee);

        _lblBusInfo = new Label
        {
            Text = "Warte auf Tour...",
            Font = _fontHeader,
            ForeColor = _textColor,
            Location = new Point(0, 0),
            AutoSize = true
        };
        pnlMarquee.Controls.Add(_lblBusInfo);

        _lblBusModelHdr = new Label
        {
            Text = "",
            Font = _fontSmall,
            ForeColor = _mutedColor,
            Location = new Point(80, 57),
            Size = new Size(340, 16)
        };
        _pnlHeader.Controls.Add(_lblBusModelHdr);

        // Sub-header columns
        _pnlSub = new Panel { Location = new Point(0, 82), Size = new Size(440, 24), BackColor = _subHeaderBg };
        Controls.Add(_pnlSub);
        _lblColTime = new Label { Text = "ZEIT", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(14, 4), Size = new Size(50, 16) };
        _lblColDev = new Label { Text = "ABW.", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(66, 4), Size = new Size(44, 16) };
        _lblColStop = new Label { Text = "HALTESTELLE", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(116, 4), Size = new Size(190, 16) };
        _lblColDist = new Label { Text = "DIST / PAX", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(315, 4), Size = new Size(100, 16), TextAlign = ContentAlignment.MiddleRight };
        _pnlSub.Controls.AddRange(new Control[] { _lblColTime, _lblColDev, _lblColStop, _lblColDist });

        // Stop List
        _pnlList = new DoubleBufferedPanel
        {
            Location = new Point(0, 106),
            Size = new Size(424, 366),
            BackColor = _bgColor,
            AutoScroll = true
        };
        Controls.Add(_pnlList);

        // Summary Footer
        _pnlSummary = new Panel { Location = new Point(0, 472), Size = new Size(440, 80), BackColor = _headerBg };
        Controls.Add(_pnlSummary);

        _lblUpdate = new Label
        {
            Text = "",
            Font = _fontSmall,
            ForeColor = _greenText,
            Location = new Point(14, 4),
            Size = new Size(406, 15),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _lblUpdate.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_updateUrl))
                try { Process.Start(new ProcessStartInfo(_updateUrl) { UseShellExecute = true }); } catch { }
        };
        _pnlSummary.Controls.Add(_lblUpdate);

        _lblSumValues = new Label
        {
            Text = "Halte: 0 | Ein: 0 | Aus: 0 | Bus: 0 | Aktuell: +0:00",
            Font = _fontBold,
            ForeColor = _textColor,
            Location = new Point(14, 22),
            Size = new Size(406, 20)
        };
        _pnlSummary.Controls.Add(_lblSumValues);

        _lblObsUrl = new Label
        {
            Text = !string.IsNullOrEmpty(_lanIp) ? $"OBS / Dual-PC: {_dualPcUrl}  (Klick = Kopieren)" : "OBS Browser-Quelle: http://localhost:38450/  (Klick = Kopieren)",
            Font = _fontSmall,
            ForeColor = Color.FromArgb(125, 211, 252),
            Location = new Point(14, 46),
            Size = new Size(406, 18),
            Cursor = Cursors.Hand
        };
        _lblObsUrl.MouseClick += (_, e) =>
        {
            try
            {
                string u = e.Button == MouseButtons.Right ? "http://localhost:38450/" : _dualPcUrl;
                Clipboard.SetText(u);
                _lblObsUrl.Text = $"Kopiert: {u}";
            }
            catch { }
        };
        _pnlSummary.Controls.Add(_lblObsUrl);

        // Bon Overlay Panel (19s ATRON thermal receipt!)
        _pnlBonOverlay = new Panel
        {
            Location = new Point(0, 82),
            Size = new Size(424, 390),
            BackColor = Color.FromArgb(16, 18, 24),
            Visible = false
        };
        Controls.Add(_pnlBonOverlay);

        _pnlBonPaper = new Panel
        {
            Location = new Point(44, -330),
            Size = new Size(336, 386),
            BackColor = Color.FromArgb(247, 245, 238),
            Cursor = Cursors.Hand
        };
        _pnlBonOverlay.Controls.Add(_pnlBonPaper);

        _lblBonText = new Label
        {
            Location = new Point(12, 10),
            Size = new Size(312, 370),
            Font = _fontMono,
            ForeColor = Color.FromArgb(24, 24, 27),
            BackColor = Color.Transparent,
            Text = ""
        };
        _pnlBonPaper.Controls.Add(_lblBonText);
        _pnlBonOverlay.Click += (_, _) => SetBonVisible(false);
        _pnlBonPaper.Click += (_, _) => SetBonVisible(false);
        _lblBonText.Click += (_, _) => SetBonVisible(false);

        // Settings Panel
        InitSettingsPanel();

        // Borderless drag support
        MouseEventHandler down = (_, e) => { if (e.Button == MouseButtons.Left) _dragPoint = e.Location; };
        MouseEventHandler move = (_, e) =>
        {
            if (e.Button == MouseButtons.Left && _dragPoint != Point.Empty)
            {
                Left += e.X - _dragPoint.X;
                Top += e.Y - _dragPoint.Y;
            }
        };
        MouseEventHandler up = (_, _) => _dragPoint = Point.Empty;
        foreach (Control c in new Control[] { this, _pnlHeader, _lblTitle, _pnlSub })
        {
            c.MouseDown += down;
            c.MouseMove += move;
            c.MouseUp += up;
        }

        FormClosing += (_, _) =>
        {
            _timer.Stop();
            _scrollTimer.Stop();
            _bonAnimTimer.Stop();
            _marqueeTimer.Stop();
            StopBonSound();
            _httpServer.Dispose();
        };
    }

    private void InitSettingsPanel()
    {
        _pnlSettings = new Panel
        {
            Location = new Point(0, 82),
            Size = new Size(424, 390),
            BackColor = Color.FromArgb(18, 20, 26),
            Visible = false,
            AutoScroll = true
        };
        Controls.Add(_pnlSettings);

        _lblSetHead = new Label { Text = "EINSTELLUNGEN", Font = _fontBold, ForeColor = _textColor, Location = new Point(16, 12), AutoSize = true };
        _pnlSettings.Controls.Add(_lblSetHead);

        _btnCloseSet = new Button { Text = "Fertig", Font = _fontSmall, Location = new Point(338, 8), Size = new Size(70, 24), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        _btnCloseSet.FlatAppearance.BorderColor = _borderLine;
        _btnCloseSet.Click += (_, _) => _pnlSettings.Visible = false;
        _pnlSettings.Controls.Add(_btnCloseSet);

        _chkTopMost = new CheckBox { Text = "Immer im Vordergrund", Font = _fontNorm, ForeColor = _textColor, Location = new Point(16, 42), AutoSize = true };
        _chkTopMost.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.TopMost = _chkTopMost.Checked; ApplyAllSettings(); SaveSettings(); } };
        _pnlSettings.Controls.Add(_chkTopMost);

        _chkOverlay = new CheckBox { Text = "Overlay-Modus (rahmenlos)", Font = _fontNorm, ForeColor = _textColor, Location = new Point(200, 42), AutoSize = true };
        _chkOverlay.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.OverlayMode = _chkOverlay.Checked; ApplyAllSettings(); SaveSettings(); } };
        _pnlSettings.Controls.Add(_chkOverlay);

        _chkMute = new CheckBox { Text = "Bon-Sound stumm", Font = _fontNorm, ForeColor = _textColor, Location = new Point(16, 72), AutoSize = true };
        _chkMute.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.Muted = _chkMute.Checked; SaveSettings(); } };
        _pnlSettings.Controls.Add(_chkMute);

        _lblVol = new Label { Text = "Lautstärke:", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(16, 102), Size = new Size(140, 18) };
        _pnlSettings.Controls.Add(_lblVol);
        _trkVol = new TrackBar { AutoSize = false, Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Location = new Point(164, 98), Size = new Size(244, 24), BackColor = Color.FromArgb(18, 20, 26) };
        _trkVol.Scroll += (_, _) => { if (!_loadingCfg) { _cfg.Volume = _trkVol.Value; SaveSettings(); } };
        _pnlSettings.Controls.Add(_trkVol);

        _lblWinOp = new Label { Text = "Fenster-Deckkraft:", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(16, 134), Size = new Size(140, 18) };
        _pnlSettings.Controls.Add(_lblWinOp);
        _trkWinOp = new TrackBar { AutoSize = false, Minimum = 35, Maximum = 100, TickStyle = TickStyle.None, Location = new Point(164, 130), Size = new Size(244, 24), BackColor = Color.FromArgb(18, 20, 26) };
        _trkWinOp.Scroll += (_, _) => { if (!_loadingCfg) { _cfg.WinOpacity = _trkWinOp.Value; ApplyAllSettings(); SaveSettings(); } };
        _pnlSettings.Controls.Add(_trkWinOp);

        _lblObsOp = new Label { Text = "OBS-Deckkraft:", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(16, 166), Size = new Size(140, 18) };
        _pnlSettings.Controls.Add(_lblObsOp);
        _trkObsOp = new TrackBar { AutoSize = false, Minimum = 20, Maximum = 100, TickStyle = TickStyle.None, Location = new Point(164, 162), Size = new Size(244, 24), BackColor = Color.FromArgb(18, 20, 26) };
        _trkObsOp.Scroll += (_, _) => { if (!_loadingCfg) { _cfg.ObsOpacity = _trkObsOp.Value; SaveSettings(); } };
        _pnlSettings.Controls.Add(_trkObsOp);

        _lblPreset = new Label { Text = "Verkehrsbetrieb / Design:", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(16, 200), Size = new Size(148, 18) };
        _pnlSettings.Controls.Add(_lblPreset);
        _cmbPreset = new ComboBox { Location = new Point(170, 196), Size = new Size(156, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        foreach (string k in _presets.Keys) _cmbPreset.Items.Add(k);
        _cmbPreset.SelectedIndexChanged += (_, _) =>
        {
            if (_loadingCfg) return;
            string sel = _cmbPreset.SelectedItem as string;
            if (!string.IsNullOrEmpty(sel) && _presets.TryGetValue(sel, out var p))
            {
                _cfg.Preset = sel;
                if (sel != "Eigene Farbe") { _cfg.AccentHex = p.Accent; _cfg.AccentTextHex = p.Text; }
                ApplyAllSettings(); SaveSettings();
            }
        };
        _pnlSettings.Controls.Add(_cmbPreset);

        _btnColor = new Button { Text = "Farbe...", Font = _fontSmall, Location = new Point(332, 195), Size = new Size(76, 25), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        _btnColor.FlatAppearance.BorderColor = _borderLine;
        _btnColor.Click += (_, _) =>
        {
            using var dlg = new ColorDialog { FullOpen = true };
            try { dlg.Color = ColorTranslator.FromHtml(_cfg.AccentHex); } catch { }
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                var c = dlg.Color;
                _cfg.AccentHex = $"#{c.R:x2}{c.G:x2}{c.B:x2}";
                double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                _cfg.AccentTextHex = lum > 160 ? "#111318" : "#ffffff";
                _cfg.Preset = "Eigene Farbe";
                _loadingCfg = true; _cmbPreset.SelectedItem = "Eigene Farbe"; _loadingCfg = false;
                ApplyAllSettings(); SaveSettings();
            }
        };
        _pnlSettings.Controls.Add(_btnColor);

        _btnUploadLogo = new Button { Text = "Eigenes Logo...", Font = _fontSmall, Location = new Point(16, 234), Size = new Size(130, 26), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        _btnUploadLogo.FlatAppearance.BorderColor = _borderLine;
        _btnUploadLogo.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Title = T("Eigenes Logo wählen", "Select Custom Logo"), Filter = "Images (*.png;*.jpg;*.jpeg;*.svg;*.webp)|*.png;*.jpg;*.jpeg;*.svg;*.webp" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    string logosDir = Path.Combine(_menuDir, "logos");
                    Directory.CreateDirectory(logosDir);
                    string ext = Path.GetExtension(ofd.FileName).ToLowerInvariant();
                    string dst = $"custom_logo_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{ext}";
                    File.Copy(ofd.FileName, Path.Combine(logosDir, dst), true);
                    _cfg.CustomLogo = dst;
                    SaveSettings();
                }
                catch { }
            }
        };
        _pnlSettings.Controls.Add(_btnUploadLogo);

        _btnResetLogo = new Button { Text = "Logo Reset", Font = _fontSmall, Location = new Point(152, 234), Size = new Size(82, 26), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _mutedColor };
        _btnResetLogo.FlatAppearance.BorderColor = _borderLine;
        _btnResetLogo.Click += (_, _) => { _cfg.CustomLogo = ""; SaveSettings(); };
        _pnlSettings.Controls.Add(_btnResetLogo);

        _btnCss = new Button { Text = "custom.css öffnen", Font = _fontSmall, Location = new Point(240, 234), Size = new Size(168, 26), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        _btnCss.FlatAppearance.BorderColor = _borderLine;
        _btnCss.Click += (_, _) => { try { Process.Start("notepad.exe", $"\"{_customCssFile}\""); } catch { } };
        _pnlSettings.Controls.Add(_btnCss);

        _btnBons = new Button { Text = "Schichtbons-Ordner öffnen", Font = _fontSmall, Location = new Point(16, 268), Size = new Size(218, 26), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        _btnBons.FlatAppearance.BorderColor = _borderLine;
        _btnBons.Click += (_, _) =>
        {
            try
            {
                string bonDir = Path.Combine(_menuDir, "Schichtbons");
                Directory.CreateDirectory(bonDir);
                Process.Start("explorer.exe", $"\"{bonDir}\"");
            }
            catch { }
        };
        _pnlSettings.Controls.Add(_btnBons);

        _btnDualPcFw = new Button { Text = "Dual-PC Firewall", Font = _fontSmall, Location = new Point(240, 268), Size = new Size(168, 26), FlatStyle = FlatStyle.Flat, BackColor = _headerBg, ForeColor = _textColor };
        _btnDualPcFw.FlatAppearance.BorderColor = _borderLine;
        _btnDualPcFw.Click += (_, _) =>
        {
            try
            {
                string cmd = "if (-not (Get-NetFirewallRule -DisplayName 'TheBus BusStopRadar (Dual-PC 38450)' -ErrorAction SilentlyContinue)) { New-NetFirewallRule -DisplayName 'TheBus BusStopRadar (Dual-PC 38450)' -Direction Inbound -Protocol TCP -LocalPort 38450 -Action Allow -Profile Private,Domain | Out-Null }";
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -Command \"{cmd}\"") { Verb = "runas", UseShellExecute = true })?.WaitForExit();
                _btnDualPcFw.Text = T("Firewall aktiv ✓", "Firewall active ✓");
            }
            catch { }
        };
        _pnlSettings.Controls.Add(_btnDualPcFw);

        _lblAnzeige = new Label { Text = "Haltestellen-Anzeigen (Fenster && OBS):", Font = _fontSmall, ForeColor = _mutedColor, Location = new Point(16, 304), Size = new Size(380, 18) };
        _pnlSettings.Controls.Add(_lblAnzeige);

        _chkShowBoarding = new CheckBox { Text = "Einsteiger (+X)", Font = _fontSmall, ForeColor = _textColor, Location = new Point(16, 326), AutoSize = true };
        _chkShowBoarding.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.ShowBoarding = _chkShowBoarding.Checked; SaveSettings(); } };
        _pnlSettings.Controls.Add(_chkShowBoarding);

        _chkShowAlighting = new CheckBox { Text = "Aussteiger (-X)", Font = _fontSmall, ForeColor = _textColor, Location = new Point(140, 326), AutoSize = true };
        _chkShowAlighting.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.ShowAlighting = _chkShowAlighting.Checked; SaveSettings(); } };
        _pnlSettings.Controls.Add(_chkShowAlighting);

        _chkShowTickets = new CheckBox { Text = "Tickets / Kasse", Font = _fontSmall, ForeColor = _textColor, Location = new Point(264, 326), AutoSize = true };
        _chkShowTickets.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.ShowTickets = _chkShowTickets.Checked; SaveSettings(); } };
        _pnlSettings.Controls.Add(_chkShowTickets);
    }

    private void ApplyAllSettings()
    {
        _loadingCfg = true;
        _chkTopMost.Checked = _cfg.TopMost;
        _chkOverlay.Checked = _cfg.OverlayMode;
        _chkMute.Checked = _cfg.Muted;
        _trkVol.Value = Math.Clamp(_cfg.Volume, 0, 100);
        _trkWinOp.Value = Math.Clamp(_cfg.WinOpacity, 35, 100);
        _trkObsOp.Value = Math.Clamp(_cfg.ObsOpacity, 20, 100);
        if (_cmbPreset.Items.Contains(_cfg.Preset)) _cmbPreset.SelectedItem = _cfg.Preset;
        else if (_cmbPreset.Items.Count > 0) _cmbPreset.SelectedIndex = 0;
        _chkShowBoarding.Checked = _cfg.ShowBoarding;
        _chkShowAlighting.Checked = _cfg.ShowAlighting;
        _chkShowTickets.Checked = _cfg.ShowTickets;
        _loadingCfg = false;

        TopMost = _cfg.TopMost;
        Opacity = Math.Clamp(_cfg.WinOpacity, 35, 100) / 100.0;
        var wantedStyle = _cfg.OverlayMode ? FormBorderStyle.None : FormBorderStyle.FixedSingle;
        if (FormBorderStyle != wantedStyle) FormBorderStyle = wantedStyle;

        var (theme, _) = GetActiveTheme();
        try
        {
            var acc = ColorTranslator.FromHtml(theme.Accent);
            var accTxt = ColorTranslator.FromHtml(theme.Text);
            _pnlAccent.BackColor = acc;
            _lblLineBadge.BackColor = acc;
            _lblLineBadge.ForeColor = accTxt;
        }
        catch { }
    }

    private void ApplyLanguage()
    {
        _btnLang.Text = _isEn ? "EN" : "DE";
        Text = T($"Fahrtverlauf - The Bus  v{Program.AppVersion}", $"Route Tracker - The Bus  v{Program.AppVersion}");
        _lblTitle.Text = T("FAHRTVERLAUF", "ROUTE TRACKER");
        _lblColTime.Text = T("ZEIT", "TIME");
        _lblColDev.Text = T("ABW.", "DEV.");
        _lblColStop.Text = T("HALTESTELLE", "BUS STOP");
        _lblColDist.Text = T("DIST / PAX", "DIST / PAX");
        _lblSetHead.Text = T("EINSTELLUNGEN", "SETTINGS");
        _btnCloseSet.Text = T("Fertig", "Done");
        _chkTopMost.Text = T("Immer im Vordergrund", "Always on top");
        _chkOverlay.Text = T("Overlay-Modus (rahmenlos)", "Overlay mode (borderless)");
        _chkMute.Text = T("Bon-Sound stumm", "Mute receipt sound");
        _lblVol.Text = T("Lautstärke:", "Volume:");
        _lblWinOp.Text = T("Fenster-Deckkraft:", "Window opacity:");
        _lblObsOp.Text = T("OBS-Deckkraft:", "OBS opacity:");
        _lblPreset.Text = T("Verkehrsbetrieb / Design:", "Transit Agency / Theme:");
        _btnColor.Text = T("Farbe...", "Color...");
        _btnUploadLogo.Text = T("Eigenes Logo...", "Custom Logo...");
        _btnResetLogo.Text = T("Logo Reset", "Reset Logo");
        _btnCss.Text = T("custom.css öffnen", "Open custom.css");
        _btnBons.Text = T("Schichtbons-Ordner öffnen", "Open Receipts Folder");
        _btnDualPcFw.Text = T("Dual-PC Firewall", "Dual-PC Firewall");
        _lblAnzeige.Text = T("Haltestellen-Anzeigen (Fenster && OBS):", "Stop Badges (Window && OBS):");
        _chkShowBoarding.Text = T("Einsteiger (+X)", "Boarding (+X)");
        _chkShowAlighting.Text = T("Aussteiger (-X)", "Alighting (-X)");
        _chkShowTickets.Text = T("Tickets / Kasse", "Tickets / Cash");
        _lblObsUrl.Text = !string.IsNullOrEmpty(_lanIp)
            ? T($"OBS / Dual-PC: {_dualPcUrl}  (Klick = Kopieren)", $"OBS / Dual-PC: {_dualPcUrl}  (Click to copy)")
            : T("OBS Browser-Quelle: http://localhost:38450/  (Klick = Kopieren)", "OBS Browser Source: http://localhost:38450/  (Click to copy)");
        _currentBonRating = GetRandomBonSpruch(_currentBonCat);
        UpdateStopUI();
    }

    private void StartBonSound()
    {
        if (_cfg.Muted || !File.Exists(_bonSoundPath)) return;
        try
        {
            _bonPlayer.Stop();
            _bonPlayer.Open(new Uri(_bonSoundPath));
            _bonPlayer.Volume = Math.Clamp(_cfg.Volume / 100.0, 0.0, 1.0);
            _bonPlayer.Play();
        }
        catch { }
    }

    private void StopBonSound()
    {
        try { _bonPlayer.Stop(); } catch { }
    }

    private void SetBonVisible(bool show)
    {
        _bonVisible = show;
        if (show)
        {
            _bonTriggerId++;
            _currentBonRating = GetRandomBonSpruch(_currentBonCat);
            if (_lastObsPayload?.Bon != null)
            {
                _lastObsPayload.Bon.Rating = _currentBonRating;
                _lastObsPayload.Bon.TriggerId = _bonTriggerId;
                _lastObsPayload.Bon.Visible = true;
                _frozenBon = _lastObsPayload.Bon.Clone();
            }
            _pnlBonPaper.Top = -330;
            _bonAnimStart = DateTime.UtcNow;
            _pnlBonOverlay.Visible = true;
            _pnlBonOverlay.BringToFront();
            _bonAnimTimer.Start();
            StartBonSound();

            if (_frozenBon != null)
            {
                try
                {
                    string bonDir = Path.Combine(_menuDir, "Schichtbons");
                    Directory.CreateDirectory(bonDir);
                    string ts = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                    string safeMap = Regex.Replace(_frozenBon.Map ?? "TheBus", @"[^a-zA-Z0-9_-]", "");
                    if (string.IsNullOrWhiteSpace(safeMap)) safeMap = "TheBus";
                    SaveBonPng(_frozenBon, Path.Combine(bonDir, $"Bon_{safeMap}_{ts}.png"));
                }
                catch { }
            }
        }
        else
        {
            _frozenBon = null;
            _bonAnimTimer.Stop();
            StopBonSound();
            _pnlBonOverlay.Visible = false;
        }

        if (_lastObsPayload?.Bon != null)
        {
            _lastObsPayload.Bon.TriggerId = _bonTriggerId;
            _lastObsPayload.Bon.Visible = _bonVisible;
            _httpServer.UpdateJson(JsonSerializer.Serialize(_lastObsPayload));
        }
    }

    private static void SaveBonPng(BonPayload b, string filePath)
    {
        int w = 420, h = 650;
        using var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Color.FromArgb(247, 245, 238));

        using var fTitle = new Font("Consolas", 13f, FontStyle.Bold);
        using var fMeta = new Font("Consolas", 9.5f, FontStyle.Regular);
        using var fRow = new Font("Consolas", 10f, FontStyle.Regular);
        using var fBold = new Font("Consolas", 10f, FontStyle.Bold);
        using var fQuote = new Font("Consolas", 9.5f, FontStyle.Italic | FontStyle.Bold);
        using var bDark = new SolidBrush(Color.FromArgb(24, 24, 27));
        using var bMuted = new SolidBrush(Color.FromArgb(90, 95, 105));
        using var penDash = new Pen(Color.FromArgb(148, 163, 184), 1.5f) { DashStyle = DashStyle.Dash };

        float y = 22f;
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
        var sfRight = new StringFormat { Alignment = StringAlignment.Far };

        g.DrawString("*** ATRON SCHICHTBON ***", fTitle, bDark, new RectangleF(16, y, w - 32, 24), sfCenter);
        y += 24;
        g.DrawString($"THE BUS  |  {b.Clock}", fMeta, bMuted, new RectangleF(16, y, w - 32, 18), sfCenter);
        y += 26;
        g.DrawLine(penDash, 20, y, w - 20, y);
        y += 12;

        void DrawRow(string lbl, string val)
        {
            g.DrawString(lbl, fRow, bMuted, new RectangleF(22, y, 175, 20));
            g.DrawString(val ?? "-", fBold, bDark, new RectangleF(195, y, w - 217, 20), sfRight);
            y += 23;
        }

        DrawRow("MAP / STADT:", b.Map);
        DrawRow("BUS:", b.Bus);
        DrawRow("LINIE:", b.Line);
        DrawRow("ZIEL:", b.EndStop);
        y += 4; g.DrawLine(penDash, 20, y, w - 20, y); y += 12;

        DrawRow("HALTESTELLEN:", b.Stops.ToString());
        DrawRow("EINGESTIEGEN:", b.Boarded.ToString());
        DrawRow("AUSGESTIEGEN:", b.Alighted.ToString());
        DrawRow("MAX. IM BUS:", b.MaxOnboard.ToString());
                DrawRow("TICKETS VERK.:", b.Tickets.ToString());
        DrawRow("STEHENGELASSEN:", b.LeftBehind.ToString());
        DrawRow("BLITZER:", b.Speedings.ToString());
        DrawRow("VORFÄLLE:", b.Incidents.ToString());
        y += 4; g.DrawLine(penDash, 20, y, w - 20, y); y += 12;

        DrawRow("PÜNKTLICHKEIT:", $"{b.PunctualPct}%");
        DrawRow("MAX. ZU FRÜH:", b.Early);
        DrawRow("MAX. ZU SPÄT:", b.Late);
        string wl = (!string.IsNullOrEmpty(b.WorstLateStop) && b.WorstLateStop != "-")
            ? $"{b.WorstLateTxt} ({b.WorstLateStop[..Math.Min(14, b.WorstLateStop.Length)]})"
            : b.WorstLateTxt;
        DrawRow("MAX. VERSP.:", wl);

        y += 6; g.DrawLine(penDash, 20, y, w - 20, y); y += 14;
        g.DrawString(b.Rating ?? "Gute Fahrt!", fQuote, bDark, new RectangleF(20, y, w - 40, 44), sfCenter);

        bmp.Save(filePath, ImageFormat.Png);
    }

    private static bool IsGameRunning() =>
        Process.GetProcesses().Any(p => p.ProcessName.StartsWith("TheBus", StringComparison.OrdinalIgnoreCase));

    private static int? ParseOffsetSeconds(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var m = Regex.Match(s.Trim(), @"^([+-])?(?:(\d+):)?(\d{1,2}):(\d{2})$");
        if (!m.Success) return null;
        int sign = m.Groups[1].Value == "-" ? -1 : 1;
        int hh = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
        int mm = int.Parse(m.Groups[3].Value);
        int ss = int.Parse(m.Groups[4].Value);
        return sign * (hh * 3600 + mm * 60 + ss);
    }

    private static string FormatSeconds(int sec, bool isEarly)
    {
        int a = Math.Abs(sec);
        return $"{(isEarly ? "+" : "-")}{a / 60}:{a % 60:00}";
    }

    private void SaveStopHistoryEntry(string key, string name, string timeStr, int distM, int maxDist, string offsetStr)
    {
        if (distM < 0 || distM > maxDist || string.IsNullOrEmpty(offsetStr)) return;
        int? sec = ParseOffsetSeconds(offsetStr);
        if (sec == null) return;
        if (!_stopHistory.TryGetValue(key, out var e))
        {
            _stopHistory[key] = new StopHistoryEntry { Name = name, Time = timeStr, ArrOff = offsetStr, DepOff = offsetStr, Sec = sec.Value };
        }
        else
        {
            e.DepOff = offsetStr;
            e.Sec = sec.Value;
        }
    }

    private void OnMainTick()
    {
        _isBusRunning = IsGameRunning();
        if (_isBusRunning) _sawGameRunning = true;
        else if (_autoStarted && _sawGameRunning)
        {
            Close();
            return;
        }
        UpdateStopUI();
    }

    private void OnScrollTick()
    {
        if (_isAutoScrolling) return;
        int sy = -_pnlList.AutoScrollPosition.Y;
        if (sy != _lastKnownScrollY)
        {
            _lastKnownScrollY = sy;
            _manualScrollRow = Math.Round(sy / 44.0, 2);
            _manualScroll = sy > 0;
            if (_lastObsPayload != null)
            {
                _lastObsPayload.Scroll = new ObsScroll { Manual = _manualScroll, Row = _manualScrollRow };
                _httpServer.UpdateJson(JsonSerializer.Serialize(_lastObsPayload));
            }
        }
    }

    private void OnBonAnimTick()
    {
        double t = Math.Clamp((DateTime.UtcNow - _bonAnimStart).TotalSeconds / BonAnimDurSec, 0.0, 1.0);
        int newY = (int)Math.Round(-330 + 340 * t);
        if (_pnlBonPaper.Top != newY) _pnlBonPaper.Top = newY;
        if (t >= 1.0) _bonAnimTimer.Stop();
    }

    private void OnMarqueeTick()
    {
        int maxOver = _lblBusInfo.Width - 336;
        if (maxOver <= 4)
        {
            if (_lblBusInfo.Left != 0) _lblBusInfo.Left = 0;
            return;
        }
        if (_mqPause > 0) { _mqPause--; return; }
        _mqPos += _mqDir * 1.15;
        if (_mqPos >= maxOver) { _mqPos = maxOver; _mqDir = -1; _mqPause = 35; }
        else if (_mqPos <= 0) { _mqPos = 0; _mqDir = 1; _mqPause = 35; }
        _lblBusInfo.Left = -(int)Math.Round(_mqPos);
    }

    private void UpdateStopUI()
    {
        if (!File.Exists(_stopsFile)) return;
        StopsData data;
        try
        {
            using var fs = new FileStream(_stopsFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            data = JsonSerializer.Deserialize<StopsData>(sr.ReadToEnd());
            if (data == null) return;
        }
        catch { return; }

        if (!string.IsNullOrEmpty(data.Bus))
        {
            string b = Regex.Replace(data.Bus, @"^BP_", "");
            b = Regex.Replace(b, @"_Game.*$", "");
            b = Regex.Replace(b, @"_C$", "");
            b = b.Replace('_', ' ');
            b = Regex.Replace(b, @"\s+\dDoor\b", "");
            string cleanModel = Regex.Replace(b, @"\s+", " ").Trim();
            _busModelName = !string.IsNullOrWhiteSpace(data.Wagon) ? $"Wagen {data.Wagon} | {cleanModel}" : cleanModel;
        }

        _lblClock.Text = !data.InWorld ? "Standby" : (data.GamePaused ? "PAUSE" : (!string.IsNullOrEmpty(data.Time) ? data.Time : "--:--:--"));

        var tourStops = data.TourStops ?? new List<LuaTourStop>();
        var atronStops = data.AtronStops ?? new List<LuaAtronStop>();
        bool useTour = tourStops.Count > 0;
                int rawCurIdx = useTour ? Math.Clamp(data.CurIdx, 0, tourStops.Count - 1) : 0;
        if (useTour)
        {
            if (tourStops[rawCurIdx].DistM >= 0 && tourStops[rawCurIdx].DistM <= 40)
                _reachedStopIdx = rawCurIdx;
        }
        else _reachedStopIdx = -1;

        bool leftCurStop = useTour && rawCurIdx + 1 < tourStops.Count && (
            (_reachedStopIdx == rawCurIdx && tourStops[rawCurIdx].DistM > 45) ||
            (atronStops.Count > 0 && string.Equals(atronStops[0].Name, tourStops[rawCurIdx + 1].Name, StringComparison.OrdinalIgnoreCase)));
        int curIdx = leftCurStop ? (rawCurIdx + 1) : rawCurIdx;

        string lineText = !string.IsNullOrEmpty(data.Line) ? data.Line : "--";
        string startStop = useTour ? tourStops[0].Name : (atronStops.Count > 0 ? atronStops[0].Name : "");
        string endStop = useTour ? tourStops[^1].Name : (atronStops.Count > 0 ? atronStops[^1].Name : T("Keine aktive Tour", "No active tour"));
        string routeTitle = (!string.IsNullOrEmpty(startStop) && !string.IsNullOrEmpty(endStop) && startStop != endStop)
            ? $"{startStop} → {endStop}" : endStop;

        _lblLineBadge.Text = lineText;
        if (_lblBusInfo.Text != routeTitle)
        {
            _lblBusInfo.Text = routeTitle;
            _lblBusInfo.Left = 0;
            _mqPos = 0; _mqDir = 1; _mqPause = 35;
        }
        _lblBusModelHdr.Text = _busModelName;

        string offsetStr = data.Offset ?? "";
        if (useTour)
        {
            if (_lastTourIdx >= 0 && curIdx > _lastTourIdx && _lastTourIdx < tourStops.Count)
            {
                var prev = tourStops[_lastTourIdx];
                string pk = $"{prev.Idx}|{prev.Name}";
                if (!_stopHistory.ContainsKey(pk) && !string.IsNullOrEmpty(_lastValidOffset))
                {
                    int? sp = ParseOffsetSeconds(_lastValidOffset);
                    if (sp != null)
                        _stopHistory[pk] = new StopHistoryEntry { Name = prev.Name, Time = !string.IsNullOrEmpty(prev.Dep) ? prev.Dep : prev.Arr, ArrOff = _lastValidOffset, DepOff = _lastValidOffset, Sec = sp.Value };
                }
            }
            var cur = tourStops[curIdx];
            SaveStopHistoryEntry($"{cur.Idx}|{cur.Name}", cur.Name, !string.IsNullOrEmpty(cur.Dep) ? cur.Dep : cur.Arr, cur.DistM, 35, offsetStr);
            _lastTourIdx = curIdx;
        }
        else _lastTourIdx = -1; _reachedStopIdx = -1;

        if (!string.IsNullOrEmpty(offsetStr)) _lastValidOffset = offsetStr;

        // Auto-print Bon on tour switch or tour end
        if (useTour)
        {
            string ft = !string.IsNullOrEmpty(tourStops[0].Dep) ? tourStops[0].Dep : tourStops[0].Arr;
            string tSig = $"{data.Bus}|{tourStops[0].Name}|{tourStops[^1].Name}|{tourStops.Count}|{ft}";
            if (!string.IsNullOrEmpty(_lastTourSig) && tSig != _lastTourSig)
            {
                if (_stopHistory.Count > 0 && !_bonPrintedForTour && _lastObsPayload?.Bon != null) SetBonVisible(true);
                _stopHistory.Clear();
                _lastTourIdx = -1; _reachedStopIdx = -1;
                _bonPrintedForTour = false;
            }
            _lastTourSig = tSig;
        }
        else if (!string.IsNullOrEmpty(_lastTourSig))
        {
            if (_stopHistory.Count > 0 && !_bonPrintedForTour && _lastObsPayload?.Bon != null)
            {
                _bonPrintedForTour = true;
                SetBonVisible(true);
            }
            _stopHistory.Clear();
            _lastTourIdx = -1; _reachedStopIdx = -1;
            _bonPrintedForTour = false;
            _lastTourSig = "";
        }

        int onboard = data.Stats?.Onboard ?? 0;
        int boarded = data.Stats?.Boarded ?? 0;
        int alighted = data.Stats?.Alighted ?? 0;
        int maxOnboard = data.Stats?.MaxOnboard ?? 0;
        int tickets = data.Stats?.Tickets ?? 0;
        int ticketQueue = data.Stats?.TicketQueue ?? 0;
        bool stopReq = data.Stats?.StopReq ?? false;
        bool isFinished = data.Stats?.Finished ?? false;
        bool wheelReq = data.Stats?.WheelReq ?? false;
        int leftBehind = data.Stats?.LeftBehind ?? 0;
        if (_tourStartAcc < 0 && data.InWorld && data.Stats != null) { _tourStartAcc = data.Stats.Accidents; _tourStartProp = data.Stats.PropDamages; _tourStartBrk = data.Stats.Brakes; _tourStartSpd = data.Stats.Speedings; }
        int dSpd = data.Stats != null ? Math.Max(0, data.Stats.Speedings - Math.Max(0, _tourStartSpd)) : 0;
        int dInc = data.Stats != null ? Math.Max(0, data.Stats.Accidents - Math.Max(0, _tourStartAcc)) + Math.Max(0, data.Stats.PropDamages - Math.Max(0, _tourStartProp)) + Math.Max(0, data.Stats.Brakes - Math.Max(0, _tourStartBrk)) : 0;

        _lblStopBadge.Visible = stopReq;
        _lblWheelBadge.Visible = wheelReq;
        _lblQueueBadge.Visible = ticketQueue > 0 && _cfg.ShowTickets;
        if (ticketQueue > 0) _lblQueueBadge.Text = T($"KASSE: {ticketQueue}", $"CASH: {ticketQueue}");

        if (isFinished && !_lastFinished && !_bonPrintedForTour)
        {
            _bonPrintedForTour = true;
            SetBonVisible(true);
        }
        _lastFinished = isFinished;

        int punctual = 0, worstLateSec = 0, worstEarlySec = 0;
        string worstLateStop = "-", worstEarlyStop = "-";
        foreach (var v in _stopHistory.Values)
        {
            if (Math.Abs(v.Sec) <= 60) punctual++;
            if (v.Sec > 0 && v.Sec > worstEarlySec) { worstEarlySec = v.Sec; worstEarlyStop = v.Name; }
            else if (v.Sec < 0 && v.Sec < worstLateSec) { worstLateSec = v.Sec; worstLateStop = v.Name; }
        }
        int cntHist = _stopHistory.Count;
        int punctualPct = cntHist > 0 ? (int)Math.Round(punctual * 100.0 / cntHist) : 100;
        string earlyTxt = worstEarlySec > 0 ? FormatSeconds(worstEarlySec, true) : "+0:00";
        string lateTxt = worstLateSec < 0 ? FormatSeconds(worstLateSec, false) : "-0:00";

        string bonCat = cntHist == 0 ? "bereit"
            : (punctualPct >= 90 && worstLateSec > -120 && dInc == 0 && dSpd == 0 && leftBehind == 0) ? "top"
            : (worstEarlySec > 120 && worstEarlySec > Math.Abs(worstLateSec)) ? "zu_frueh"
            : (worstLateSec <= -300) ? "sehr_spaet"
            : (dInc >= 3 || dSpd >= 3) ? "abenteuer" : ((punctualPct >= 70) ? "solide" : "abenteuer");
        if (bonCat != _currentBonCat && !_bonVisible)
        {
            _currentBonCat = bonCat;
            _currentBonRating = GetRandomBonSpruch(bonCat);
        }

        string curOffTxt = !string.IsNullOrEmpty(offsetStr) ? offsetStr : "+0:00";
        _lblSumValues.Text = T(
            $"Halte: {cntHist} | Ein: {boarded} | Aus: {alighted} | Bus: {onboard} | Aktuell: {curOffTxt}",
            $"Stops: {cntHist} | In: {boarded} | Out: {alighted} | Bus: {onboard} | Now: {curOffTxt}");

        var renderRows = new List<RenderRow>();
        if (useTour)
        {
            foreach (var s in tourStops)
            {
                _stopHistory.TryGetValue($"{s.Idx}|{s.Name}", out var h);
                bool isPast = s.Idx < curIdx;
                bool isCur = s.Idx == curIdx;
                string arrOff = (h != null && !string.IsNullOrEmpty(h.ArrOff)) ? h.ArrOff : isCur ? offsetStr : (isPast && h != null ? h.DepOff : "");
                string depOff = isCur ? offsetStr : (h?.DepOff ?? "");
                string aT = !string.IsNullOrEmpty(s.Arr) ? s.Arr : s.Dep;
                string dT = !string.IsNullOrEmpty(s.Dep) ? s.Dep : s.Arr;
                int pauseMin = 0;
                var ma = Regex.Match(aT ?? "", @"^(\d{2}):(\d{2})$");
                var md = Regex.Match(dT ?? "", @"^(\d{2}):(\d{2})$");
                if (ma.Success && md.Success)
                {
                    int diff = (int.Parse(md.Groups[1].Value) * 60 + int.Parse(md.Groups[2].Value)) - (int.Parse(ma.Groups[1].Value) * 60 + int.Parse(ma.Groups[2].Value));
                    if (diff < -720) diff += 1440;
                    if (diff >= 2) pauseMin = diff;
                }
                renderRows.Add(new RenderRow
                {
                    Name = s.Name, ArrTime = aT, DepTime = dT, ArrOff = arrOff, DepOff = depOff,
                    DistM = s.DistM, Pax = s.Pax, Tickets = s.Tickets, Out = s.Out,
                    PauseMin = pauseMin, IsPast = isPast, IsCurrent = isCur, Ev = s.Ev ?? ""
                });
            }
        }
        else
        {
            for (int i = 0; i < atronStops.Count; i++)
            {
                var s = atronStops[i];
                renderRows.Add(new RenderRow { Name = s.Name, ArrTime = s.Time, DepTime = s.Time, ArrOff = i == 0 ? offsetStr : "", DepOff = i == 0 ? offsetStr : "", DistM = s.DistM, Pax = s.Pax, IsCurrent = i == 0 });
            }
        }

        var (theme, logoUrl) = GetActiveTheme();
        var liveBon = new BonPayload
        {
            TriggerId = _bonTriggerId, Visible = _bonVisible,
            Map = !string.IsNullOrEmpty(data.Map) ? data.Map : "The Bus",
            Bus = !string.IsNullOrEmpty(_busModelName) ? _busModelName : "The Bus",
            Line = lineText, StartStop = renderRows.Count > 0 ? renderRows[0].Name : "-",
            EndStop = !string.IsNullOrEmpty(endStop) ? endStop : "-", Clock = _lblClock.Text,
            Stops = cntHist, Boarded = boarded, Alighted = alighted, Onboard = onboard,
            MaxOnboard = maxOnboard, Tickets = tickets, LeftBehind = leftBehind, Speedings = dSpd, Incidents = dInc, Early = earlyTxt, Late = lateTxt,
            PunctualPct = punctualPct, WorstEarlyStop = worstEarlyStop, WorstEarlyTxt = earlyTxt,
            WorstLateStop = worstLateStop, WorstLateTxt = lateTxt, Rating = _currentBonRating
        };
        var bonToUse = (_bonVisible && _frozenBon != null) ? _frozenBon : liveBon;

        var payload = new ObsPayload
        {
            InWorld = data.InWorld, Lang = _isEn ? "en" : "de", Clock = _lblClock.Text, BusInfo = _lblBusInfo.Text,
            BusModel = _busModelName, Line = lineText, StartStop = liveBon.StartStop,
            EndStop = endStop, RouteTitle = routeTitle, Summary = _lblSumValues.Text,
            Stats = new ObsStats { Stops = cntHist, Early = earlyTxt, Late = lateTxt, CurrentOff = curOffTxt, Onboard = onboard, Boarded = boarded, Alighted = alighted, MaxOnboard = maxOnboard, Tickets = tickets, LeftBehind = leftBehind, Speedings = dSpd, Incidents = dInc, TicketQueue = ticketQueue, StopReq = stopReq, WheelReq = wheelReq, Punctual = punctualPct },
            Bon = bonToUse,
            Scroll = new ObsScroll { Manual = _manualScroll, Row = _manualScrollRow },
            Theme = new ObsTheme { Brand = theme.Brand, Logo = logoUrl, Accent = theme.Accent, AccentText = theme.Text, HeaderBg = theme.HeaderBg, HeaderText = theme.HeaderText, CardBg = theme.CardBg, PanelBg = theme.PanelBg, ObsOpacity = _cfg.ObsOpacity },
            Opts = new ObsOpts { Boarding = _cfg.ShowBoarding, Alighting = _cfg.ShowAlighting, Tickets = _cfg.ShowTickets },
            Rows = renderRows
        };
        _lastObsPayload = payload;
        _httpServer.UpdateJson(JsonSerializer.Serialize(payload));

        // Update Bon desktop text
        string wlStr = (!string.IsNullOrEmpty(bonToUse.WorstLateStop) && bonToUse.WorstLateStop != "-")
            ? $"{bonToUse.WorstLateTxt} ({bonToUse.WorstLateStop[..Math.Min(14, bonToUse.WorstLateStop.Length)]})" : bonToUse.WorstLateTxt;
        string Tr(string s, int n) => string.IsNullOrEmpty(s) ? "-" : (s.Length > n ? s[..n] : s);
        _lblBonText.Text = string.Join("\r\n",
            "     *** ATRON SCHICHTBON ***",
            $"    THE BUS  |  {bonToUse.Clock}",
            "----------------------------------",
            $"MAP / STADT:   {Tr(bonToUse.Map, 19),19}",
            $"BUS:           {Tr(bonToUse.Bus, 19),19}",
            $"LINIE:         {Tr(bonToUse.Line, 19),19}",
            $"ZIEL:          {Tr(bonToUse.EndStop, 19),19}",
            "----------------------------------",
            $"HALTESTELLEN:  {bonToUse.Stops,19}",
            $"EINGESTIEGEN:  {bonToUse.Boarded,19}",
            $"AUSGESTIEGEN:  {bonToUse.Alighted,19}",
            $"MAX. IM BUS:   {bonToUse.MaxOnboard,19}",
            $"TICKETS VERK.: {bonToUse.Tickets,19}",
            $"STEHENGELASSEN:{bonToUse.LeftBehind,19}",
            $"BLITZER:       {bonToUse.Speedings,19}",
            $"VORFÄLLE:      {bonToUse.Incidents,19}",
            "----------------------------------",
            $"PÜNKTLICH:     {bonToUse.PunctualPct,18}%",
            $"MAX. ZU FRÜH:  {bonToUse.Early,19}",
            $"MAX. ZU SPÄT:  {bonToUse.Late,19}",
            $"MAX. VERSP.:   {Tr(wlStr, 19),19}",
            "----------------------------------",
            bonToUse.Rating);

        // Render stop rows in-place
        RenderStopRows(renderRows, theme.Accent);
    }

    private void RenderStopRows(List<RenderRow> rows, string accentHex)
    {
        Color accColor;
        try { accColor = ColorTranslator.FromHtml(accentHex); } catch { accColor = Color.FromArgb(225, 29, 72); }

        string structKey = $"{rows.Count}|{string.Join("|", rows.Select(r => r.Name))}";
        if (structKey != _lastStructKey)
        {
            _lastStructKey = structKey;
            _lastAutoScrollIdx = -1;
            _pnlList.SuspendLayout();
            _pnlList.AutoScrollPosition = new Point(0, 0);
            foreach (Control old in _pnlList.Controls.Cast<Control>().ToArray()) old.Dispose();
            _pnlList.Controls.Clear();
            _rowPool.Clear();

            int y = 4;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = new Panel { Location = new Point(4, y), Size = new Size(398, 40), BackColor = _rowBg };
                var acc = new Panel { Location = new Point(0, 0), Size = new Size(3, 40), BackColor = Color.Transparent };
                var lTime = new Label { Location = new Point(8, 4), Size = new Size(46, 16), Font = _fontNorm, ForeColor = _textColor };
                var lTime2 = new Label { Location = new Point(8, 21), Size = new Size(46, 15), Font = _fontSmall, ForeColor = _mutedColor };
                var lArrOff = new Label { Location = new Point(56, 4), Size = new Size(46, 16), Font = _fontSmall, ForeColor = _greenText };
                var lDepOff = new Label { Location = new Point(56, 21), Size = new Size(46, 15), Font = _fontSmall, ForeColor = _greenText };
                var lName = new Label { Location = new Point(106, 4), Size = new Size(206, 18), Font = _fontNorm, ForeColor = _textColor };
                var lDist = new Label { Location = new Point(316, 4), Size = new Size(76, 16), Font = _fontSmall, ForeColor = _mutedColor, TextAlign = ContentAlignment.MiddleRight };
                var lPax = new Label { Location = new Point(106, 22), Size = new Size(286, 15), Font = _fontSmall, ForeColor = _greenText, TextAlign = ContentAlignment.MiddleRight };

                row.Controls.AddRange(new Control[] { acc, lTime, lTime2, lArrOff, lDepOff, lName, lDist, lPax });
                _pnlList.Controls.Add(row);
                _rowPool.Add(new RowControlSet { Row = row, Accent = acc, LTime = lTime, LTime2 = lTime2, LArrOff = lArrOff, LDepOff = lDepOff, LName = lName, LDist = lDist, LPax = lPax });
                y += 44;
            }
            _pnlList.ResumeLayout();
        }

        int curRowIdx = -1;
        for (int i = 0; i < rows.Count && i < _rowPool.Count; i++)
        {
            var r = rows[i];
            var c = _rowPool[i];
            if (r.IsCurrent && curRowIdx < 0) curRowIdx = i;

            bool showIn = _cfg.ShowBoarding && r.Pax > 0;
            bool showTkt = _cfg.ShowTickets && r.Tickets > 0;
            bool showOut = _cfg.ShowAlighting && r.Out > 0;

            c.Row.BackColor = r.IsCurrent ? _rowActiveBg : (!r.IsPast && showIn ? _rowPaxBg : _rowBg);
            c.Accent.BackColor = r.IsCurrent ? accColor : Color.Transparent;

            var fnt = r.IsCurrent ? _fontBold : _fontNorm;
            var fg = r.IsPast ? _mutedColor : _textColor;

            c.LTime.Text = !string.IsNullOrEmpty(r.ArrTime) ? r.ArrTime : "--:--";
            c.LTime.Font = fnt; c.LTime.ForeColor = fg;
            c.LTime2.Text = r.PauseMin >= 2 ? $"☕ {r.PauseMin}m" : (!string.IsNullOrEmpty(r.DepTime) ? r.DepTime : "--:--");
            c.LTime2.ForeColor = r.PauseMin >= 2 ? Color.FromArgb(192, 132, 252) : _mutedColor;

            c.LArrOff.Text = r.ArrOff;
            c.LArrOff.ForeColor = r.ArrOff.StartsWith("-") ? _redText : (r.ArrOff.StartsWith("+") ? _yellowText : _greenText);
            c.LDepOff.Text = r.DepOff;
            c.LDepOff.ForeColor = r.DepOff.StartsWith("-") ? _redText : (r.DepOff.StartsWith("+") ? _yellowText : _greenText);

            c.LName.Text = r.Name; c.LName.Font = fnt; c.LName.ForeColor = fg;
            c.LDist.Text = r.IsPast ? "\u2713" : (r.DistM >= 1000 ? $"{(r.DistM / 1000.0):0.0} km" : (r.DistM >= 0 ? $"{r.DistM} m" : ""));

            var parts = new List<string>();
            if (!r.IsPast)
            {
                if (!string.IsNullOrEmpty(r.Ev)) parts.Add(r.Ev.ToUpperInvariant());
                if (showIn) parts.Add($"+{r.Pax}");
                if (showTkt) parts.Add($"{r.Tickets}T");
                if (showOut) parts.Add($"-{r.Out}");
            }
            c.LPax.Text = string.Join("  ", parts);
            c.LPax.ForeColor = (!r.IsPast && !showIn && showOut) ? _cyanText : _greenText;
        }

        if (curRowIdx >= 0 && curRowIdx != _lastAutoScrollIdx)
        {
            _lastAutoScrollIdx = curRowIdx;
            int targetY = Math.Max(0, (curRowIdx - 2) * 44);
            _isAutoScrolling = true;
            _pnlList.AutoScrollPosition = new Point(0, targetY);
            _lastKnownScrollY = -_pnlList.AutoScrollPosition.Y;
            _manualScroll = false;
            _isAutoScrolling = false;
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("BusStopRadar/" + Program.AppVersion);
            var resp = await http.GetAsync($"https://api.github.com/repos/{Program.GitHubRepo}/releases/latest");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            string tag = doc.RootElement.TryGetProperty("tag_name", out var tEl) ? (tEl.GetString() ?? "").TrimStart('v', 'V') : "";
            string htmlUrl = doc.RootElement.TryGetProperty("html_url", out var uEl) ? (uEl.GetString() ?? "") : "";
            if (Version.TryParse(tag, out var latest) && Version.TryParse(Program.AppVersion, out var cur) && latest > cur && !string.IsNullOrEmpty(htmlUrl))
            {
                _updateUrl = htmlUrl;
                BeginInvoke(() =>
                {
                    _lblUpdate.Text = $"Update verfügbar: v{tag}  (Klick zum Herunterladen)";
                    _lblUpdate.Visible = true;
                });
            }
        }
        catch { }
    }
}
