using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TheBusTwitchApp;

internal static class Program
{
    public const string AppVersion = "2.0.0";
    public const string GitHubRepo = "BlackMautz/TheBus-ModPack";

    [STAThread]
    static void Main(string[] args)
    {
        bool autoStarted = args.Any(a => a.Equals("-AutoStarted", StringComparison.OrdinalIgnoreCase) || a.Equals("--autostarted", StringComparison.OrdinalIgnoreCase));
        using var mutex = new Mutex(true, "Global\\TheBusTwitchWinFormsMutex", out bool createdNew);
        if (!createdNew) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(autoStarted));
    }
}

public class DoubleBufferedListView : ListView
{
    public DoubleBufferedListView()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        UpdateStyles();
    }
}

public class ViewerEntry
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("role")] public string Role { get; set; } = "VIEWER";
    [JsonPropertyName("subMonths")] public int SubMonths { get; set; }
    [JsonPropertyName("partner")] public bool Partner { get; set; }
    [JsonPropertyName("color")] public string Color { get; set; } = "";
    [JsonPropertyName("msg")] public string Msg { get; set; } = "";
    [JsonPropertyName("msgId")] public int MsgId { get; set; }
    [JsonPropertyName("wantsRide")] public bool WantsRide { get; set; }
}

public class TwitchConfig
{
    [JsonPropertyName("channel")] public string Channel { get; set; } = "";
    [JsonPropertyName("showNametags")] public bool ShowNametags { get; set; } = true;
    [JsonPropertyName("language")] public string Language { get; set; } = "auto";
    [JsonPropertyName("onlyCommandJoin")] public bool OnlyCommandJoin { get; set; } = false;
}

public class QueuePayload
{
    [JsonPropertyName("showNametags")] public bool ShowNametags { get; set; } = true;
    [JsonPropertyName("onlyCommandJoin")] public bool OnlyCommandJoin { get; set; } = false;
    [JsonPropertyName("trackedUser")] public string TrackedUser { get; set; } = "";
    [JsonPropertyName("viewers")] public List<ViewerEntry> Viewers { get; set; } = new();
}

public class CrowdStatusPayload
{
    [JsonPropertyName("inWorld")] public bool InWorld { get; set; }
    [JsonPropertyName("passengers")] public List<PassengerStatus> Passengers { get; set; } = new();
    [JsonPropertyName("completed")] public Dictionary<string, int> Completed { get; set; } = new();
}

public class PassengerStatus
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("role")] public string Role { get; set; } = "VIEWER";
    [JsonPropertyName("subMonths")] public int SubMonths { get; set; }
    [JsonPropertyName("partner")] public bool Partner { get; set; }
    [JsonPropertyName("color")] public string Color { get; set; } = "";
    [JsonPropertyName("state")] public string State { get; set; } = "";
    [JsonPropertyName("myBus")] public bool? MyBus { get; set; }
    [JsonPropertyName("inBus")] public bool InBus { get; set; }
    [JsonPropertyName("ticket")] public bool Ticket { get; set; }
}

public class TwitchIrcClient
{
    private TcpClient _tcp;
    private SslStream _ssl;
    private Thread _thread;
    private volatile bool _running;
    public ConcurrentQueue<ViewerEntry> Events { get; } = new();
    public string LastError { get; private set; } = "";
    public bool Connected { get; private set; }
    public bool Connecting { get; private set; }

    public void Start(string channel)
    {
        Stop();
        if (string.IsNullOrWhiteSpace(channel)) return;
        channel = channel.Trim().ToLowerInvariant().TrimStart('#');
        _running = true;
        Connecting = true;
        LastError = "";
        _thread = new Thread(() => Run(channel)) { IsBackground = true };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        Connected = false;
        Connecting = false;
        LastError = "";
        try { _ssl?.Close(); } catch { }
        try { _tcp?.Close(); } catch { }
    }

    private void Run(string channel)
    {
        try
        {
            _tcp = new TcpClient("irc.chat.twitch.tv", 6697);
            _ssl = new SslStream(_tcp.GetStream(), false);
            _ssl.AuthenticateAsClient("irc.chat.twitch.tv");

            var utf8NoBom = new UTF8Encoding(false);
            using var writer = new StreamWriter(_ssl, utf8NoBom) { AutoFlush = true, NewLine = "\r\n" };
            using var reader = new StreamReader(_ssl, utf8NoBom);

            int randId = Random.Shared.Next(10000, 99999);
            writer.WriteLine("PASS SCHMOOPIIE");
            writer.WriteLine("NICK justinfan" + randId);
            writer.WriteLine("CAP REQ :twitch.tv/tags twitch.tv/commands");
            writer.WriteLine("JOIN #" + channel);
            Connected = true;
            Connecting = false;
            LastError = "";

            while (_running)
            {
                string line = reader.ReadLine();
                if (line == null) break;
                if (line.StartsWith("PING"))
                {
                    writer.WriteLine("PONG :tmi.twitch.tv");
                    continue;
                }
                if (!line.Contains(" PRIVMSG #")) continue;

                string role = "VIEWER";
                var mBadges = Regex.Match(line, @"badges=([^;\s]+)");
                string b = mBadges.Success ? mBadges.Groups[1].Value : "";
                if (b.Contains("broadcaster") || b.Contains("moderator") || line.Contains(";mod=1")) role = "MOD";
                else if (b.Contains("vip") || line.Contains(";vip=1")) role = "VIP";
                else if (b.Contains("founder")) role = "FOUNDER";
                else if (b.Contains("subscriber") || line.Contains(";subscriber=1")) role = "SUB";

                int subMonths = 0;
                var mBi = Regex.Match(line, @"badge-info=([^;\s]+)");
                if (mBi.Success)
                {
                    var mSubM = Regex.Match(mBi.Groups[1].Value, @"(?:subscriber|founder)/(\d+)");
                    if (mSubM.Success) int.TryParse(mSubM.Groups[1].Value, out subMonths);
                }
                if (subMonths == 0 && !string.IsNullOrEmpty(b))
                {
                    var mSubB = Regex.Match(b, @"subscriber/(\d+)");
                    if (mSubB.Success && int.TryParse(mSubB.Groups[1].Value, out int bv) && bv > 0)
                        subMonths = bv % 1000;
                }

                bool isPartner = b.Contains("partner/1");
                string hexColor = "";
                var mCol = Regex.Match(line, @"color=(#[0-9A-Fa-f]{6})");
                if (mCol.Success) hexColor = mCol.Groups[1].Value;

                string name = "";
                var mDisp = Regex.Match(line, @"display-name=([^;\s]+)");
                if (mDisp.Success && !string.IsNullOrEmpty(mDisp.Groups[1].Value))
                    name = mDisp.Groups[1].Value.Replace("\\s", " ").Trim();
                else
                {
                    var mUser = Regex.Match(line, @":([^!\s]+)!");
                    if (mUser.Success) name = mUser.Groups[1].Value;
                }

                string msgText = "";
                int msgStart = line.IndexOf(" PRIVMSG #", StringComparison.Ordinal);
                if (msgStart >= 0)
                {
                    int colonIdx = line.IndexOf(" :", msgStart, StringComparison.Ordinal);
                    if (colonIdx >= 0 && colonIdx + 2 < line.Length)
                    {
                        msgText = line[(colonIdx + 2)..].Trim().Replace("\r", "").Replace("\n", " ");
                        if (msgText.StartsWith("\x01ACTION ", StringComparison.Ordinal) && msgText.EndsWith("\x01"))
                            msgText = "* " + msgText[8..^1].Trim();
                        else
                            msgText = msgText.Replace("\x01", "");
                        msgText = Regex.Replace(msgText, @"[\uD800-\uDFFF]+|[\u00AD\u034F\u061C\u180E\u200B-\u200F\u2060-\u206F\uFE00-\uFE0F\uFEFF]", "");
                        msgText = Regex.Replace(msgText, @"\s+", " ").Trim();
                        if (msgText.Length > 130)
                        {
                            int sp = msgText.LastIndexOf(' ', 126);
                            msgText = (sp > 75 ? msgText[..sp] : msgText[..126]).TrimEnd() + "...";
                        }
                    }
                }

                                                if (!string.IsNullOrEmpty(name))
                {
                    string lowM = msgText.ToLowerInvariant();
                    bool cmdRide = Regex.IsMatch(lowM, @"(?:^|\s)!(?:mitfahren|bus|join)\b");
                    if (cmdRide && lowM.Trim() == "!mitfahren") msgText = "Möchte mitfahren!";
                    Events.Enqueue(new ViewerEntry
                    {
                        Name = name,
                        Role = role,
                        SubMonths = subMonths,
                        Partner = isPartner,
                        Color = hexColor,
                        Msg = msgText,
                        MsgId = 1,
                        WantsRide = cmdRide
                    });
                }
            }
        }
        catch (Exception ex)
        {
            if (_running) LastError = ex.Message;
        }
        finally
        {
            Connected = false;
            Connecting = false;
        }
    }
}

public class MainForm : Form
{
    private static readonly JsonSerializerOptions JsonWriteCompact = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static readonly JsonSerializerOptions JsonWritePretty = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly bool _autoStarted;
    private readonly string _modDir;
    private readonly string _ipcDir;
    private readonly string _queueFile;
    private readonly string _statusFile;
    private readonly string _cfgFile;

    private readonly Color _bgColor = Color.FromArgb(18, 21, 30);
    private readonly Color _cardColor = Color.FromArgb(26, 31, 43);
    private readonly Color _textColor = Color.FromArgb(232, 236, 244);
    private readonly Color _mutedColor = Color.FromArgb(145, 155, 175);
    private readonly Color _twitchColor = Color.FromArgb(145, 70, 255);
    private readonly Color _greenColor = Color.FromArgb(74, 222, 128);
    private readonly Color _cyanColor = Color.FromArgb(34, 211, 238);
    private readonly Color _modColor = Color.FromArgb(0, 255, 127);
    private readonly Color _vipColor = Color.FromArgb(255, 105, 180);
    private readonly Color _subColor = Color.FromArgb(250, 204, 21);
    private readonly Color _walkColor = Color.FromArgb(180, 190, 210);

    private readonly Font _fontTitle = new("Segoe UI", 12f, FontStyle.Bold);
    private readonly Font _fontBold = new("Segoe UI", 9.5f, FontStyle.Bold);
    private readonly Font _fontNorm = new("Segoe UI", 9f, FontStyle.Regular);
    private readonly Font _fontSmall = new("Segoe UI", 8f, FontStyle.Regular);

    private readonly TwitchIrcClient _irc = new();
    private readonly List<ViewerEntry> _viewers = new();
    private readonly Dictionary<string, Button> _filterBtns = new();
    private readonly System.Windows.Forms.Timer _timer = new();

    private Label _lblConn, _lblListTitle, _lblTracked, _lblUpdate, _lblChan;
    private TextBox _txtChan;
    private Button _btnConnect, _btnTest, _btnTrack, _btnUntrack, _btnLang;
    private CheckBox _chkNametags, _chkOnlyCmd;
    private Label _lblCmdHint;
    private DoubleBufferedListView _lvList;

    private string _activeFilter = "ALLE";
    private string _trackedUser = "";
    private string _lastRenderKey = "";
    private readonly Dictionary<string, int> _lastCompletedCount = new(StringComparer.OrdinalIgnoreCase);
    private bool _sawGameRunning;
    private string _updateUrl = "";
    private string _langPref = "auto";
    private bool _isEn;

    private string T(string de, string en) => _isEn ? en : de;

    private void ResolveLanguage()
    {
        if (_langPref == "en") _isEn = true;
        else if (_langPref == "de") _isEn = false;
        else _isEn = !CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("de", StringComparison.OrdinalIgnoreCase);
    }

    public MainForm(bool autoStarted)
    {
        _autoStarted = autoStarted;
        string exeDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        _modDir = Directory.GetParent(exeDir)?.FullName ?? exeDir;
        _ipcDir = Path.Combine(_modDir, "ipc");
        _queueFile = Path.Combine(_ipcDir, "viewer_queue.json");
        _statusFile = Path.Combine(_ipcDir, "crowd_status.json");
        _cfgFile = Path.Combine(_modDir, "config.json");
        Directory.CreateDirectory(_ipcDir);

        InitUI();
        LoadConfig();
        ResolveLanguage();
        ApplyLanguage();
        SaveConfigAndQueue();

        _timer.Interval = 450;
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        _ = CheckForUpdatesAsync();
    }

    private void InitUI()
    {
        Text = $"The Bus - Twitch Crowd  v{Program.AppVersion}";
        Size = new Size(450, 626);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _bgColor;
        ForeColor = _textColor;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        var lblTitle = new Label
        {
            Text = "The Bus - Twitch Crowd",
            Font = _fontTitle,
            Location = new Point(16, 12),
            AutoSize = true
        };
        Controls.Add(lblTitle);

        _lblConn = new Label
        {
            Text = "Getrennt",
            Font = _fontSmall,
            ForeColor = _mutedColor,
            Location = new Point(226, 16),
            Size = new Size(154, 18),
            TextAlign = ContentAlignment.MiddleRight
        };
        Controls.Add(_lblConn);

        _btnLang = new Button
        {
            Text = "DE",
            Font = _fontSmall,
            Location = new Point(386, 13),
            Size = new Size(32, 22),
            FlatStyle = FlatStyle.Flat,
            BackColor = _cardColor,
            ForeColor = _textColor,
            Cursor = Cursors.Hand
        };
        _btnLang.FlatAppearance.BorderSize = 0;
        _btnLang.Click += (_, _) =>
        {
            _langPref = _isEn ? "de" : "en";
            ResolveLanguage();
            ApplyLanguage();
            SaveConfigAndQueue();
        };
        Controls.Add(_btnLang);

        _lblUpdate = new Label
        {
            Text = "",
            Font = _fontSmall,
            ForeColor = _greenColor,
            Location = new Point(16, 36),
            Size = new Size(402, 16),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _lblUpdate.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_updateUrl))
            {
                try { Process.Start(new ProcessStartInfo(_updateUrl) { UseShellExecute = true }); } catch { }
            }
        };
        Controls.Add(_lblUpdate);

        var pnlCfg = new Panel
        {
            Location = new Point(16, 54),
            Size = new Size(402, 136),
            BackColor = _cardColor
        };
        Controls.Add(pnlCfg);

        _lblChan = new Label
        {
            Text = "Twitch-Kanalname:",
            Font = _fontSmall,
            ForeColor = _mutedColor,
            Location = new Point(12, 10),
            AutoSize = true
        };
        pnlCfg.Controls.Add(_lblChan);

        _txtChan = new TextBox
        {
            Location = new Point(12, 28),
            Size = new Size(250, 24),
            BackColor = _bgColor,
            ForeColor = _textColor,
            BorderStyle = BorderStyle.FixedSingle
        };
        pnlCfg.Controls.Add(_txtChan);

        _btnConnect = new Button
        {
            Text = "Verbinden",
            Font = _fontBold,
            Location = new Point(270, 26),
            Size = new Size(120, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = _twitchColor,
            ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        _btnConnect.FlatAppearance.BorderSize = 0;
        _btnConnect.Click += (_, _) =>
        {
            if (_irc.Connected || _irc.Connecting)
            {
                _irc.Stop();
                _btnConnect.Text = T("Verbinden", "Connect");
            }
            else
            {
                SaveConfigAndQueue();
                _irc.Start(_txtChan.Text);
                _btnConnect.Text = T("Trennen", "Disconnect");
            }
        };
        pnlCfg.Controls.Add(_btnConnect);

        _chkNametags = new CheckBox
        {
            Text = "3D-Namensschilder über Köpfen",
            Font = _fontNorm,
            Checked = true,
            Location = new Point(12, 66),
            AutoSize = true
        };
        _chkNametags.CheckedChanged += (_, _) => SaveConfigAndQueue();
        pnlCfg.Controls.Add(_chkNametags);

        _btnTest = new Button
        {
            Text = "+ Test-Zuschauer",
            Font = _fontSmall,
            Location = new Point(270, 64),
            Size = new Size(120, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgColor,
            ForeColor = _textColor,
            Cursor = Cursors.Hand
        };
        _btnTest.Click += (_, _) => AddTestViewers();
                pnlCfg.Controls.Add(_btnTest);

        _chkOnlyCmd = new CheckBox
        {
            Text = "Nur mit !mitfahren",
            Font = _fontNorm,
            Checked = false,
            Location = new Point(12, 98),
            AutoSize = true
        };
        _chkOnlyCmd.CheckedChanged += (_, _) => SaveConfigAndQueue();
        pnlCfg.Controls.Add(_chkOnlyCmd);

        _lblCmdHint = new Label
        {
            Text = "Chat-Befehl: !mitfahren",
            Font = _fontSmall,
            ForeColor = _mutedColor,
            Location = new Point(172, 101),
            Size = new Size(184, 18),
            TextAlign = ContentAlignment.MiddleRight
        };
                pnlCfg.Controls.Add(_lblCmdHint);

        var btnHelp = new Button
        {
            Text = "?",
            Font = _fontBold,
            Location = new Point(362, 97),
            Size = new Size(28, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(56, 189, 248),
            ForeColor = Color.Black,
            Cursor = Cursors.Hand
        };
        btnHelp.FlatAppearance.BorderSize = 0;
        btnHelp.Click += (_, _) => ShowHelpDialog();
        pnlCfg.Controls.Add(btnHelp);

        _lblListTitle = new Label
        {
            Text = "ZUSCHAUER  (Bus: 0 | Wartet: 0 | Andere: 0 | Zu Fuß: 0 | Pool: 0)",
            Font = _fontSmall,
            ForeColor = _mutedColor,
            Location = new Point(16, 200),
            Size = new Size(402, 16)
        };
        Controls.Add(_lblListTitle);

        var filterDefs = new (string key, string text, int x, int w)[]
        {
            ("ALLE",  "Alle",     16,  42),
            ("BUS",   "Im Bus",   62,  58),
            ("WAIT",  "Wartet",   124, 58),
            ("OTHER", "Anderer",  186, 68),
            ("WALK",  "Zu Fuß",   258, 76),
            ("POOL",  "Im Pool",  338, 80)
        };
        foreach (var fd in filterDefs)
        {
            var fb = new Button
            {
                Text = fd.text,
                Tag = fd.key,
                Font = _fontSmall,
                Location = new Point(fd.x, 220),
                Size = new Size(fd.w, 24),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            fb.FlatAppearance.BorderSize = 0;
            fb.Click += (s, _) =>
            {
                _activeFilter = (string)((Button)s).Tag;
                _lastRenderKey = "";
                UpdateFilterStyles();
            };
            Controls.Add(fb);
            _filterBtns[fd.key] = fb;
        }
        UpdateFilterStyles();

        _lvList = new DoubleBufferedListView
        {
            Location = new Point(16, 250),
            Size = new Size(402, 282),
            BackColor = _cardColor,
            ForeColor = _textColor,
            Font = _fontBold,
            BorderStyle = BorderStyle.None,
            View = View.Details,
            HeaderStyle = ColumnHeaderStyle.None,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false
        };
        _lvList.Columns.Add(new ColumnHeader { Width = 264 });
        _lvList.Columns.Add(new ColumnHeader { Width = 114, TextAlign = HorizontalAlignment.Right });
        _lvList.DoubleClick += (_, _) => ToggleTrackSelected();
        Controls.Add(_lvList);

        var pnlTrack = new Panel
        {
            Location = new Point(16, 538),
            Size = new Size(402, 32),
            BackColor = _cardColor
        };
        Controls.Add(pnlTrack);

        _lblTracked = new Label
        {
            Text = "User anklicken -> Zeigen (oder Doppelklick)",
            Font = _fontSmall,
            ForeColor = _mutedColor,
            Location = new Point(8, 8),
            Size = new Size(218, 16)
        };
        pnlTrack.Controls.Add(_lblTracked);

        _btnTrack = new Button
        {
            Text = "Zeigen",
            Font = _fontSmall,
            Location = new Point(230, 4),
            Size = new Size(80, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(14, 165, 233),
            ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        _btnTrack.FlatAppearance.BorderSize = 0;
        _btnTrack.Click += (_, _) => ToggleTrackSelected();
        pnlTrack.Controls.Add(_btnTrack);

        _btnUntrack = new Button
        {
            Text = "Aufheben",
            Font = _fontSmall,
            Location = new Point(314, 4),
            Size = new Size(80, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgColor,
            ForeColor = _mutedColor,
            Cursor = Cursors.Hand
        };
        _btnUntrack.FlatAppearance.BorderSize = 0;
        _btnUntrack.Click += (_, _) =>
        {
            _trackedUser = "";
            _lastRenderKey = "";
            UpdateTrackLabel();
            SaveConfigAndQueue();
        };
        pnlTrack.Controls.Add(_btnUntrack);

        FormClosing += (_, _) =>
        {
            _timer.Stop();
            _irc.Stop();
        };
    }

    private void ShowHelpDialog()
    {
        using var dlg = new Form
        {
            Text = T("Twitch Crowd - Anleitung & Infos", "Twitch Crowd - Guide & Info"),
            Size = new Size(520, 470),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = _bgColor,
            ForeColor = _textColor,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var rtb = new RichTextBox
        {
            Location = new Point(12, 12),
            Size = new Size(480, 372),
            BackColor = _cardColor,
            ForeColor = _textColor,
            Font = _fontNorm,
            ReadOnly = true,
            WordWrap = true,
            BorderStyle = BorderStyle.None
        };

        void Sec(string title, Color col, string body)
        {
            rtb.SelectionColor = col;
            rtb.SelectionFont = _fontBold;
            rtb.AppendText(title + Environment.NewLine);
            rtb.SelectionColor = _textColor;
            rtb.SelectionFont = _fontNorm;
            rtb.AppendText(body + Environment.NewLine + Environment.NewLine);
        }

        Sec(T("1. TWITCH VERBINDEN", "1. CONNECT TWITCH"), _twitchColor,
            T("• Einfach deinen Twitch-Kanalnamen eintragen und auf 'Verbinden' klicken (kein Login nötig!).",
              "• Simply enter your Twitch channel name and click 'Connect' (no login required!)."));

        Sec(T("2. MITFAHREN PER !mitfahren", "2. RIDE ALONG WITH !mitfahren"), _greenColor,
            T("• Schreibt ein Zuschauer '!mitfahren' im Chat, landet er als 'Wartet (Mitfahrt)' ganz vorne fÜr deinen Bus.\n" +
              "• Sobald an einer Haltestelle (bis 120 m) ein Fahrgast auf deinen Bus wartet, bekommt der Zuschauer ihn und steigt bei dir ein.\n" +
              "• Nach dem Aussteigen wird sein '!mitfahren' wieder frei, damit andere Zuschauer als Nächstes drankommen!\n" +
              "• Haken 'Nur mit !mitfahren': AUS = alle Chatter spielen mit (!mitfahren hat Vorrang) | AN = nur '!mitfahren'-Schreiber.",
              "• Typing '!mitfahren' puts a viewer at the front as 'Waiting (Ride)' for your bus.\n" +
              "• Once a passenger waits at a stop (< 120 m), the viewer gets assigned and boards your bus.\n" +
              "• After getting off, '!mitfahren' resets so other viewers get their turn!\n" +
              "• 'Require !mitfahren': OFF = all chatters join (!mitfahren gets priority) | ON = only '!mitfahren' users."));

        Sec(T("3. NAMENSSCHILDER & SPRECHBLASEN", "3. NAMETAGS & CHAT BUBBLES"), _subColor,
            T("• Über den Köpfen stehen die Twitch-Namen in Rollenfarben (Mod = GrÜn, VIP = Pink, Sub = Gold).\n" +
              "• Chat-Nachrichten erscheinen fÜr 12 Sekunden mehrzeilig (bis 130 Zeichen) Über dem Kopf.",
              "• Viewer names appear above heads in role colors (Mod = Green, VIP = Pink, Sub = Gold).\n" +
              "• Chat messages appear for 12 seconds (up to 130 chars, multi-line) above the head."));

        Sec(T("4. ZUSCHAUER IM SPIEL FINDEN (ZEIGEN)", "4. FIND VIEWERS IN-GAME (HIGHLIGHT)"), _cyanColor,
            T("• Klicke auf einen Namen in der Liste und drÜcke 'Zeigen' (oder Doppelklick): Die Figur leuchtet hellblau mit Meter-Angabe durch Wände durch!",
              "• Click a name in the list and press 'Highlight' (or double-click): The NPC glows cyan with meter distance even through walls!"));

        rtb.SelectionStart = 0;
        rtb.ScrollToCaret();
        dlg.Controls.Add(rtb);

        var btnClose = new Button
        {
            Text = T("Schließen", "Close"),
            Font = _fontBold,
            Location = new Point(392, 394),
            Size = new Size(100, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = _twitchColor,
            ForeColor = Color.White
        };
        btnClose.FlatAppearance.BorderSize = 0;
        btnClose.Click += (_, _) => dlg.Close();
        dlg.Controls.Add(btnClose);

        dlg.ShowDialog(this);
    }

    private void UpdateFilterStyles()
    {
        foreach (var kv in _filterBtns)
        {
            bool active = kv.Key == _activeFilter;
            kv.Value.BackColor = active ? _twitchColor : _cardColor;
            kv.Value.ForeColor = active ? Color.White : _mutedColor;
        }
    }

    private void ApplyLanguage()
    {
        _btnLang.Text = _isEn ? "EN" : "DE";
        _lblChan.Text = T("Twitch-Kanalname:", "Twitch Channel:");
        _chkNametags.Text = T("3D-Namensschilder über Köpfen", "3D Nametags above heads");
        _btnTest.Text = T("+ Test-Zuschauer", "+ Test Viewers");
        _chkOnlyCmd.Text = T("Nur mit !mitfahren", "Require !mitfahren");
        _lblCmdHint.Text = T("Chat-Befehl: !mitfahren", "Chat command: !mitfahren");
        _btnTrack.Text = T("Zeigen", "Highlight");
        _btnUntrack.Text = T("Aufheben", "Clear");
        if (_filterBtns.TryGetValue("ALLE", out var bAll)) bAll.Text = T("Alle", "All");
        if (_filterBtns.TryGetValue("BUS", out var bBus)) bBus.Text = T("Im Bus", "On Bus");
        if (_filterBtns.TryGetValue("WAIT", out var bWait)) bWait.Text = T("Wartet", "Waiting");
        if (_filterBtns.TryGetValue("OTHER", out var bOth)) bOth.Text = T("Anderer", "Other");
        if (_filterBtns.TryGetValue("WALK", out var bWalk)) bWalk.Text = T("Zu Fuß", "Walking");
        if (_filterBtns.TryGetValue("POOL", out var bPool)) bPool.Text = T("Im Pool", "In Pool");
        UpdateTrackLabel();
        _lastRenderKey = "";
    }

    private void UpdateTrackLabel()
    {
        if (!string.IsNullOrEmpty(_trackedUser))
        {
            _lblTracked.Text = T($"Markiert: {_trackedUser}", $"Highlighted: {_trackedUser}");
            _lblTracked.ForeColor = _cyanColor;
        }
        else
        {
            _lblTracked.Text = T("User anklicken -> Zeigen (oder Doppelklick)", "Click user -> Highlight (or double-click)");
            _lblTracked.ForeColor = _mutedColor;
        }
    }

    private void ToggleTrackSelected()
    {
        if (_lvList.SelectedItems.Count == 0) return;
        string selName = _lvList.SelectedItems[0].Tag as string ?? "";
        if (string.IsNullOrEmpty(selName)) return;
        _trackedUser = _trackedUser.Equals(selName, StringComparison.OrdinalIgnoreCase) ? "" : selName;
        _lastRenderKey = "";
        UpdateTrackLabel();
        SaveConfigAndQueue();
    }

    private void LoadConfig()
    {
        try
        {
            if (!File.Exists(_cfgFile)) return;
            var cfg = JsonSerializer.Deserialize<TwitchConfig>(File.ReadAllText(_cfgFile, Encoding.UTF8));
            if (cfg != null)
            {
                _txtChan.Text = cfg.Channel ?? "";
                _chkNametags.Checked = cfg.ShowNametags;
                _chkOnlyCmd.Checked = cfg.OnlyCommandJoin;
                if (!string.IsNullOrWhiteSpace(cfg.Language)) _langPref = cfg.Language.ToLowerInvariant();
            }
        }
        catch { }
    }

    private void SaveConfigAndQueue()
    {
        try
        {
            var cfg = new TwitchConfig { Channel = _txtChan.Text.Trim(), ShowNametags = _chkNametags.Checked, OnlyCommandJoin = _chkOnlyCmd.Checked, Language = _langPref };
            File.WriteAllText(_cfgFile, JsonSerializer.Serialize(cfg, JsonWritePretty), new UTF8Encoding(false));

            var q = new QueuePayload
            {
                ShowNametags = _chkNametags.Checked,
                OnlyCommandJoin = _chkOnlyCmd.Checked,
                TrackedUser = _trackedUser,
                Viewers = _viewers
            };
            string tmp = _queueFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(q, JsonWriteCompact), new UTF8Encoding(false));
            File.Move(tmp, _queueFile, overwrite: true);
        }
        catch { }
    }

    private void AddTestViewers()
    {
        var samples = new[]
        {
            new ViewerEntry { Name = "Nooreax",       Role = "MOD",     SubMonths = 36, Partner = false, Color = "#00FF7F", WantsRide = true },
            new ViewerEntry { Name = "BlackMautz",    Role = "VIP",     SubMonths = 18, Partner = false, Color = "#FF69B4", WantsRide = true },
            new ViewerEntry { Name = "BusFan99",      Role = "FOUNDER", SubMonths = 24, Partner = false, Color = "#FFD700" },
            new ViewerEntry { Name = "Lisa_LP",       Role = "SUB",     SubMonths = 9,  Partner = true,  Color = "#A970FF" },
            new ViewerEntry { Name = "MaxMustermann", Role = "VIEWER",  SubMonths = 0,  Partner = false, Color = "#38BDF8" },
            new ViewerEntry { Name = "BerlinDriver",  Role = "SUB",     SubMonths = 14, Partner = false, Color = "#FACC15" }
        };
        foreach (var s in samples)
        {
            if (!_viewers.Any(v => v.Name.Equals(s.Name, StringComparison.OrdinalIgnoreCase)))
                _viewers.Add(s);
        }
        SaveConfigAndQueue();
    }

    private static bool IsGameRunning()
    {
        int myPid = Environment.ProcessId;
        var procs = Process.GetProcesses();
        bool found = false;
        foreach (var p in procs)
        {
            try
            {
                if (!found && p.Id != myPid)
                {
                    string pn = p.ProcessName;
                    if (pn.Equals("TheBus", StringComparison.OrdinalIgnoreCase) ||
                        pn.StartsWith("TheBus-", StringComparison.OrdinalIgnoreCase) ||
                        pn.StartsWith("TheBus_", StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                    }
                }
            }
            catch { }
            finally { p.Dispose(); }
        }
        return found;
    }

    private void OnTick()
    {
        bool busRunning = IsGameRunning();
        if (busRunning) _sawGameRunning = true;
        else if (_autoStarted && _sawGameRunning)
        {
            _irc.Stop();
            Close();
            return;
        }

        bool changed = false;
        while (_irc.Events.TryDequeue(out var ev))
        {
            var ex = _viewers.FirstOrDefault(v => v.Name.Equals(ev.Name, StringComparison.OrdinalIgnoreCase));
            if (ex == null)
            {
                if (_chkOnlyCmd.Checked && !ev.WantsRide ) continue;
                _viewers.Add(ev);
                changed = true;
            }
            else
            {
                ex.Role = ev.Role;
                ex.SubMonths = ev.SubMonths;
                ex.Partner = ev.Partner;
                if (!string.IsNullOrEmpty(ev.Color)) ex.Color = ev.Color;
                if (ev.WantsRide) ex.WantsRide = true;
                if (!string.IsNullOrEmpty(ev.Msg))
                {
                    ex.Msg = ev.Msg;
                    ex.MsgId++;
                }
                changed = true;
            }
        }
        

        if (_irc.Connected)
        {
            _lblConn.Text = $"Twitch: #{_txtChan.Text.Trim()}";
            _lblConn.ForeColor = _greenColor;
            _btnConnect.Text = T("Trennen", "Disconnect");
        }
        else if (_irc.Connecting)
        {
            _lblConn.Text = T("Verbinde...", "Connecting...");
            _lblConn.ForeColor = _mutedColor;
            _btnConnect.Text = T("Trennen", "Disconnect");
        }
        else
        {
            _lblConn.Text = string.IsNullOrEmpty(_irc.LastError)
                ? T($"Getrennt ({_viewers.Count} im Pool)", $"Disconnected ({_viewers.Count} in pool)")
                : T($"Fehler: {_irc.LastError}", $"Error: {_irc.LastError}");
            _lblConn.ForeColor = _mutedColor;
            _btnConnect.Text = T("Verbinden", "Connect");
        }

        var activeMap = new Dictionary<string, PassengerStatus>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(_statusFile))
        {
            try
            {
                using var fs = new FileStream(_statusFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs, Encoding.UTF8);
                var st = JsonSerializer.Deserialize<CrowdStatusPayload>(sr.ReadToEnd());
                if (st?.Passengers != null)
                {
                    foreach (var p in st.Passengers)
                        if (!string.IsNullOrEmpty(p.Name)) activeMap[p.Name] = p;
                }
                if (st?.Completed != null)
                {
                    foreach (var kv in st.Completed)
                    {
                        int prev = _lastCompletedCount.TryGetValue(kv.Key, out int pc) ? pc : 0;
                        if (kv.Value > prev)
                        {
                            _lastCompletedCount[kv.Key] = kv.Value;
                            var doneV = _viewers.FirstOrDefault(v => v.Name.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                            if (doneV != null)
                            {
                                doneV.WantsRide = false;
                                _viewers.Remove(doneV);
                                if (!_chkOnlyCmd.Checked) _viewers.Add(doneV);
                                changed = true;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        if (changed) SaveConfigAndQueue();

        var rows = new List<(int prio, string cat, string name, string role, int subM, bool partner, string hex, string stateTxt, Color stateCol)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int cntBus = 0, cntWait = 0, cntOther = 0, cntWalk = 0, cntPool = 0;

        foreach (var p in activeMap.Values)
        {
            seen.Add(p.Name);
            string stCode = p.State;
            if (string.IsNullOrEmpty(stCode))
            {
                bool myBus = p.MyBus ?? true;
                stCode = (myBus && p.InBus) ? "BUS" : (myBus ? "WAIT" : "OTHER");
            }

            int prio; string cat; string sWord; Color sCol;
            switch (stCode)
            {
                case "BUS":
                    prio = 1; cat = "BUS"; sWord = T("Im Bus", "On Bus"); sCol = _greenColor; cntBus++;
                    break;
                case "WAIT":
                    prio = 2; cat = "WAIT"; sWord = T("Wartet", "Waiting"); sCol = Color.FromArgb(56, 189, 248); cntWait++;
                    break;
                case "OTHER":
                    prio = 3; cat = "OTHER"; sWord = T("Anderer Bus", "Other Bus"); sCol = Color.FromArgb(251, 191, 36); cntOther++;
                    break;
                default:
                    prio = 4; cat = "WALK"; sWord = T("Zu Fuß", "Walking"); sCol = _walkColor; cntWalk++;
                    break;
            }
            string tStr = p.Ticket ? " + Ticket" : "";
            rows.Add((prio, cat, p.Name, p.Role, p.SubMonths, p.Partner, p.Color, sWord + tStr, sCol));
        }

        foreach (var v in _viewers)
        {
            if (!seen.Add(v.Name)) continue;
            cntPool++;
            rows.Add((5, "POOL", v.Name, v.Role, v.SubMonths, v.Partner, v.Color, (v.WantsRide ? T("Wartet (Mitfahrt)", "Waiting (Ride)") : T("Im Pool", "In Pool")), (v.WantsRide ? _twitchColor : _mutedColor)));
        }

        var filtered = (_activeFilter == "ALLE" ? rows : rows.Where(r => r.cat == _activeFilter))
            .OrderBy(r => r.prio)
            .ThenBy(r => r.name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _lblListTitle.Text = T(
            $"ZUSCHAUER  (Bus: {cntBus} | Wartet: {cntWait} | Andere: {cntOther} | Zu Fuß: {cntWalk} | Pool: {cntPool})",
            $"VIEWERS  (Bus: {cntBus} | Wait: {cntWait} | Other: {cntOther} | Walk: {cntWalk} | Pool: {cntPool})");

        string key = _activeFilter + "#" + _trackedUser + "#" + string.Join(";", filtered.Select(r => $"{r.name}|{r.role}|{r.subM}|{r.partner}|{r.hex}|{r.stateTxt}"));
        if (key == _lastRenderKey) return;
        _lastRenderKey = key;

        _lvList.BeginUpdate();
        try
        {
            while (_lvList.Items.Count > filtered.Count)
                _lvList.Items.RemoveAt(_lvList.Items.Count - 1);

            for (int i = 0; i < filtered.Count; i++)
            {
                var r = filtered[i];
                var badges = new List<string>();
                if (!string.IsNullOrEmpty(r.role) && r.role != "VIEWER") badges.Add(r.role);
                if (r.subM > 0) badges.Add($"{r.subM}M");
                if (r.partner) badges.Add("PARTNER");
                string tag = badges.Count > 0 ? $"[{string.Join(" ", badges)}] " : "";
                bool isTrk = !string.IsNullOrEmpty(_trackedUser) && r.name.Equals(_trackedUser, StringComparison.OrdinalIgnoreCase);
                string disp = (isTrk ? ">> " : "") + tag + r.name;

                Color nameCol = _textColor;
                if (isTrk) nameCol = _cyanColor;
                else if (r.role == "MOD") nameCol = _modColor;
                else if (r.role == "VIP") nameCol = _vipColor;
                else if (r.role is "FOUNDER" or "SUB") nameCol = _subColor;
                else if (!string.IsNullOrEmpty(r.hex) && Regex.IsMatch(r.hex, "^#[0-9A-Fa-f]{6}$"))
                {
                    try { nameCol = ColorTranslator.FromHtml(r.hex); } catch { }
                }

                if (i < _lvList.Items.Count)
                {
                    var it = _lvList.Items[i];
                    it.Tag = r.name;
                    if (it.Text != disp) it.Text = disp;
                    if (it.ForeColor != nameCol) it.ForeColor = nameCol;
                    if (it.SubItems[1].Text != r.stateTxt) it.SubItems[1].Text = r.stateTxt;
                    if (it.SubItems[1].ForeColor != r.stateCol) it.SubItems[1].ForeColor = r.stateCol;
                }
                else
                {
                    var it = new ListViewItem(disp)
                    {
                        Tag = r.name,
                        UseItemStyleForSubItems = false,
                        ForeColor = nameCol,
                        BackColor = _cardColor
                    };
                    var sub = it.SubItems.Add(r.stateTxt);
                    sub.ForeColor = r.stateCol;
                    sub.BackColor = _cardColor;
                    sub.Font = _fontSmall;
                    _lvList.Items.Add(it);
                }
            }
        }
        finally
        {
            _lvList.EndUpdate();
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("TheBusTwitch/" + Program.AppVersion);
            var resp = await http.GetAsync($"https://api.github.com/repos/{Program.GitHubRepo}/releases/latest");
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            string tag = doc.RootElement.TryGetProperty("tag_name", out var tEl) ? (tEl.GetString() ?? "").TrimStart('v', 'V') : "";
            string htmlUrl = doc.RootElement.TryGetProperty("html_url", out var uEl) ? (uEl.GetString() ?? "") : "";
            if (Version.TryParse(tag, out var latest) && Version.TryParse(Program.AppVersion, out var current) && latest > current && !string.IsNullOrEmpty(htmlUrl))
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
