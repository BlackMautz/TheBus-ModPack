using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TheBusFunkApp;

internal static class Program
{
    public const string AppVersion = "3.0.0";
    public const string GitHubRepo = "BlackMautz/TheBus-ModPack";

    [STAThread]
    static void Main(string[] args)
    {
        bool autoStarted = args.Any(a =>
            a.Equals("-AutoStarted", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--autostarted", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(true, "Global\\TheBusFunkWinFormsMutex", out bool createdNew);
        if (!createdNew) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(autoStarted));
    }
}

public class FunkState
{
    [JsonPropertyName("inWorld")] public bool InWorld { get; set; }
    [JsonPropertyName("map")] public string Map { get; set; } = "";
    [JsonPropertyName("depotDistM")] public int DepotDistM { get; set; } = -1;
    [JsonPropertyName("wagon")] public string Wagon { get; set; } = "";
    [JsonPropertyName("line")] public string Line { get; set; } = "";
    [JsonPropertyName("time")] public string Time { get; set; } = "";
    [JsonPropertyName("date")] public string Date { get; set; } = "";
    [JsonPropertyName("offset")] public string Offset { get; set; } = "";
    [JsonPropertyName("curStop")] public string CurStop { get; set; } = "";
    [JsonPropertyName("nextStop")] public string NextStop { get; set; } = "";
    [JsonPropertyName("endStop")] public string EndStop { get; set; } = "";
    [JsonPropertyName("tourActive")] public bool TourActive { get; set; }
    [JsonPropertyName("finished")] public bool Finished { get; set; }
    [JsonPropertyName("onboard")] public int Onboard { get; set; }
    [JsonPropertyName("speedKmh")] public int SpeedKmh { get; set; }
    [JsonPropertyName("nearestStopM")] public int NearestStopM { get; set; } = 9999;
    [JsonPropertyName("nextStopWaiting")] public int NextStopWaiting { get; set; }
    [JsonPropertyName("isInStop")] public bool IsInStop { get; set; }
    [JsonPropertyName("hazard")] public bool Hazard { get; set; }
    [JsonPropertyName("accidents")] public int Accidents { get; set; }
    [JsonPropertyName("propertyDamages")] public int PropertyDamages { get; set; }
    [JsonPropertyName("extremeBrakes")] public int ExtremeBrakes { get; set; }
    [JsonPropertyName("speeding")] public int Speeding { get; set; }
    [JsonPropertyName("speedLimit")] public int SpeedLimit { get; set; }
    [JsonPropertyName("fuelPct")] public int FuelPct { get; set; } = -1;
    [JsonPropertyName("lowEnergy")] public bool LowEnergy { get; set; }
    [JsonPropertyName("rain")] public bool Rain { get; set; }
    [JsonPropertyName("liveEvents")] public List<LiveEventInfo> LiveEvents { get; set; } = new();
    [JsonPropertyName("routeStops")] public List<string> RouteStops { get; set; } = new();
    [JsonPropertyName("mapStops")] public List<string> MapStops { get; set; } = new();
    [JsonPropertyName("planLines")] public List<string> PlanLines { get; set; } = new();
    [JsonPropertyName("fleetWagons")] public List<string> FleetWagons { get; set; } = new();
    [JsonPropertyName("aiBuses")] public List<AiBusInfo> AiBuses { get; set; } = new();
    [JsonPropertyName("lineStops")] public Dictionary<string, List<string>> LineStops { get; set; } = new();
        [JsonPropertyName("tourAssignments")] public List<TourAssignmentInfo> TourAssignments { get; set; } = new();
    [JsonPropertyName("autoStopBrake")] public bool AutoStopBrake { get; set; }
    [JsonPropertyName("doorClearance")] public bool DoorClearance { get; set; }
    [JsonPropertyName("doorAlarm")] public bool DoorAlarm { get; set; }
    [JsonPropertyName("airPressureLow")] public bool AirPressureLow { get; set; }
    [JsonPropertyName("ignition")] public bool Ignition { get; set; } = true;
    [JsonPropertyName("chargerPlugged")] public bool ChargerPlugged { get; set; }
    [JsonPropertyName("dirtPct")] public int DirtPct { get; set; }
    [JsonPropertyName("inTunnel")] public bool InTunnel { get; set; }
    [JsonPropertyName("curbstones")] public int Curbstones { get; set; }
    [JsonPropertyName("stopRequested")] public bool StopRequested { get; set; }
    [JsonPropertyName("wheelchairReq")] public bool WheelchairReq { get; set; }
        [JsonPropertyName("stopBrakeBlockers")] public List<string> StopBrakeBlockers { get; set; } = new();
    [JsonPropertyName("gamePaused")] public bool GamePaused { get; set; }
    [JsonPropertyName("pedestrianInjureds")] public int PedestrianInjureds { get; set; }
    [JsonPropertyName("extremeSteerings")] public int ExtremeSteerings { get; set; }
    [JsonPropertyName("safetyBroken")] public int SafetyBroken { get; set; }
    [JsonPropertyName("offroad")] public bool Offroad { get; set; }
    [JsonPropertyName("peopleLeftBehind")] public int PeopleLeftBehind { get; set; }
    [JsonPropertyName("tempBad")] public bool TempBad { get; set; }
    [JsonPropertyName("depotByLine")] public Dictionary<string, string> DepotByLine { get; set; } = new();
}

public class LiveEventInfo
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("stop")] public string Stop { get; set; } = "";
}

public class AiBusInfo
{
    [JsonPropertyName("wagon")] public string Wagon { get; set; } = "";
    [JsonPropertyName("line")] public string Line { get; set; } = "";
    [JsonPropertyName("curStop")] public string CurStop { get; set; } = "";
    [JsonPropertyName("endStop")] public string EndStop { get; set; } = "";
    [JsonPropertyName("distM")] public int DistM { get; set; } = -1;
    [JsonPropertyName("speedKmh")] public int SpeedKmh { get; set; } = -1;
}

public class DriverMemory
{
    [JsonPropertyName("totalTours")] public int TotalTours { get; set; }
    [JsonPropertyName("lastMap")] public string LastMap { get; set; } = "";
    [JsonPropertyName("lastLine")] public string LastLine { get; set; } = "";
    [JsonPropertyName("lastSummary")] public string LastSummary { get; set; } = "";
    [JsonPropertyName("notes")] public List<string> Notes { get; set; } = new();
}

public class TourAssignmentInfo
{
    [JsonPropertyName("wagon")] public string Wagon { get; set; } = "";
    [JsonPropertyName("line")] public string Line { get; set; } = "";
}

public class FunkConfig
{
    [JsonPropertyName("volume")] public int Volume { get; set; } = 85;
    [JsonPropertyName("muted")] public bool Muted { get; set; }
    [JsonPropertyName("aiChatter")] public bool AiChatter { get; set; } = true;
    [JsonPropertyName("radioEffect")] public bool RadioEffect { get; set; } = true;
    [JsonPropertyName("funMode")] public bool FunMode { get; set; } = true;
    [JsonPropertyName("useLocalLlm")] public bool UseLocalLlm { get; set; } = true;
    [JsonPropertyName("frequency")] public string Frequency { get; set; } = "Normal";
    [JsonPropertyName("mood")] public string Mood { get; set; } = "Auto";
    [JsonPropertyName("leitstelleVoice")] public string LeitstelleVoice { get; set; } = "";
    [JsonPropertyName("driverVoice")] public string DriverVoice { get; set; } = "";
    [JsonPropertyName("pttKey")] public int PttKey { get; set; } = (int)Keys.F9;
    [JsonPropertyName("quickYesKey")] public int QuickYesKey { get; set; } = 0;
    [JsonPropertyName("quickNoKey")] public int QuickNoKey { get; set; } = 0;
    [JsonPropertyName("micPttEnabled")] public bool MicPttEnabled { get; set; } = true;
        [JsonPropertyName("micDevice")] public string MicDevice { get; set; } = "";
    [JsonPropertyName("preset")] public string Preset { get; set; } = "Mittel";
    [JsonPropertyName("pctSpeed")] public int PctSpeed { get; set; } = 50;
    [JsonPropertyName("pctDriving")] public int PctDriving { get; set; } = 55;
    [JsonPropertyName("pctService")] public int PctService { get; set; } = 55;
    [JsonPropertyName("pctSchedule")] public int PctSchedule { get; set; } = 55;
}

public class MainForm : Form
{
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    private readonly bool _autoStarted;
    private readonly string _menuDir;
    private readonly string _modDir;
    private readonly string _stateFile;
    private readonly string _cfgFile;
    private readonly string _memoryFile;
    private readonly DriverMemory _memory = new();
    private string _lastRecordedTourKey = "";

    private readonly Color _bg = Color.FromArgb(14, 16, 22);
    private readonly Color _card = Color.FromArgb(22, 26, 36);
    private readonly Color _text = Color.FromArgb(238, 242, 248);
    private readonly Color _muted = Color.FromArgb(140, 150, 170);
    private readonly Color _amber = Color.FromArgb(245, 158, 11);
    private readonly Color _green = Color.FromArgb(52, 211, 153);
    private readonly Color _cyan = Color.FromArgb(56, 189, 248);
    private readonly Color _red = Color.FromArgb(248, 113, 113);

    private readonly Font _fTitle = new("Segoe UI", 12f, FontStyle.Bold);
    private readonly Font _fNorm = new("Segoe UI", 9f, FontStyle.Regular);
    private readonly Font _fSmall = new("Segoe UI", 8f, FontStyle.Regular);
    private readonly Font _fMono = new("Consolas", 8.8f, FontStyle.Regular);

    private readonly RadioAudioEngine _audio;
    private readonly MicPttEngine _mic;
    private readonly LocalLlmEngine _llm;
    private readonly OverlayServer _overlay;
    private HandsetForm _handset;
    private readonly FunkConfig _cfg = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly System.Windows.Forms.Timer _pttTimer = new();

    private Label _lblStatus, _lblMeta, _lblVoices, _lblPttStatus, _lblUpdate;
    private string _updateUrl = "";
    private Panel _pnlLoadBg, _pnlLoadBar;
    private int _loadBarX, _loadBarDir = 1;
    private RichTextBox _rtbLog;
    private TrackBar _trkVol;
    private CheckBox _chkMute, _chkAi, _chkFx, _chkFun, _chkLlm, _chkMicPtt;
    private ComboBox _cmbFreq, _cmbLsVoice, _cmbDrvVoice, _cmbMicDevice, _cmbPreset;
    private Label _lblStrictSummary;
    private NumericUpDown _numLsSpeaker, _numDrvSpeaker;
    private Button _btnPttKey, _btnYesKey, _btnNoKey;
    private int _stressScore = Random.Shared.Next(10, 65);
    private DateTime _nextMoodShift = DateTime.UtcNow.AddMinutes(Random.Shared.Next(4, 10));

    private int _captureTarget; // 0=keins, 1=PTT, 2=Ja, 3=Nein
    private bool _pttHeld, _yesHeld, _noHeld;
    private DateTime _pttPressTime = DateTime.MinValue;
    private DateTime _lastQuickReplyUtc = DateTime.MinValue;
    private string _lastPromptContext = "general";
    private string _lastLeitstelleReason = "";
    private DateTime _lastPromptTime = DateTime.MinValue;

    private FunkState _lastState = new();
    private bool _sawGame;
    private bool _loadingCfg;

    // Live trigger state & cooldowns
    private string _lastTourKey = "";
    private string _pendingTourKey = "";
    private DateTime _pendingTourSince = DateTime.MinValue;
    private bool _hasStartedFirstTour = false;
    private string _tourStartStop = "";
    private DateTime _tourStartedUtc = DateTime.MinValue;
    private bool _leftStartStop = false;
    private string _lastActiveStop = "";
    private string _lastEndStop = "";
    private int _inactiveTourSec = 0;
    private int _tourStartAccidents, _tourStartPropDamages, _tourStartBrakes, _tourStartSpeeding, _tourStartCurbs;
    private int _tourHardBrakeEvents, _tourSpeedEvents;
    private bool _announcedFinished;
    private bool _wasLate;
    private bool _announcedRain;
    private bool _announcedLowFuel;
    private bool _announcedHoliday;
    private int _lastAccidents = -1;
    private int _lastPropDamages = -1;
    private int _lastExtremeBrakes = -1;
    private int _lastSpeeding = -1;
    private int _prevSpeedKmh = -1;
    private DateTime _lastHardBrakeCall = DateTime.MinValue;
    private readonly HashSet<string> _announcedEvents = new();
    private int _stoppedOutsideSec;
    private string _lastCrowdedStop = "";
    private DateTime _lastCrowdedCall = DateTime.MinValue;
    private DateTime _lastLateCall = DateTime.MinValue;
    private DateTime _lastEarlyCall = DateTime.MinValue;
    private DateTime _lastFullCall = DateTime.MinValue;
    private DateTime _lastStauCall = DateTime.MinValue;
    private DateTime _lastHazardCall = DateTime.MinValue;
    private DateTime _lastRecoveredCall = DateTime.MinValue;
    private DateTime _lastSpeedCall = DateTime.MinValue;
    private DateTime _nextSpeedRollAllowed = DateTime.MinValue;
    private DateTime _lastFlashCall = DateTime.MinValue;
    private DateTime _lastPassGreeting = DateTime.MinValue;
    private DateTime _lastInspectorCall = DateTime.MinValue;
    private DateTime _lastLostFoundAsk = DateTime.MinValue;
    private DateTime _lastMeetCall = DateTime.MinValue;
    private bool _hadPassengersThisTour = false;
    private int _lastShiftBand = -1;
    private DateTime _lastPaxFeedbackCall = DateTime.MinValue;
    private sealed class WagonShiftInfo
    {
        public string Line = "";
        public DateTime AssignedAt = DateTime.UtcNow;
        public DateTime LastRadioAt = DateTime.MinValue;
        public DateTime BlockedUntil = DateTime.MinValue;
    }

    private readonly Dictionary<string, WagonShiftInfo> _wagonShifts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _lineStopPools = new(StringComparer.OrdinalIgnoreCase);
            private readonly DateTime _appStartedUtc = DateTime.UtcNow;

    private string TryHandleBriefingOrTestMic(string low)
    {
        if (low.Contains("systemtest") || low.Contains("alles testen") || low.Contains("testdurchlauf"))
        {
            LogLine("SYSTEM", "Starte Testdurchlauf (Funkprobe + KI-Bus-Funk)...", _cyan);
            System.Threading.Tasks.Task.Delay(6500).ContinueWith(_ => { if (!IsDisposed) BeginInvoke(() => TriggerAiChatter()); });
            return "SYSTEMTEST: Best" + "ä" + "tige dem Fahrer kurz, dass der Funktest l" + "ä" + "uft und alle Kan" + "ä" + "le sauber da sind.";
        }
        if (low.Contains("lagebericht") || low.Contains("briefing") || low.Contains("was liegt an") || low.Contains("alles sagen") || low.Contains("statusbericht"))
        {
            return "AUSF" + "" + "HRLICHES LAGE-BRIEFING ANGEFORDERT: Gib dem Fahrer in 3 kurzen, kompakten" + "ü" + "rlichen S" + "ä" + "tzen ein komplettes Schicht-Briefing mit ALLEN vorhandenen Live-Daten (Linie/Ziel, Fahrplan, Wetter, Akku/Fahrg" + "ä" + "ste, aktive Meldungen im Netz, Kollegen in der N" + "ä" + "he und Erinnerung aus der letzten Schicht).";
        }
        return null;
    }

            private int _lastPedInjured = -1;
    private int _lastSteerings = -1;
    private int _lastSafetyBroken = -1;
    private int _lastCurbstones = -1;
        private int _lastLeftBehind = -1;
    private DateTime _pendingLeftBehindAt = DateTime.MinValue;
    private string _pendingLeftBehindStop = "";
    private int _pendingLeftBehindCount;
    private int _tourFullReportedPax = 0;
    private bool _tourDeclinedReinforcement = false;
    private readonly List<string> _tourTimeline = new();

    private void AddTourMemory(string note)
    {
        if (string.IsNullOrWhiteSpace(note)) return;
        string t = string.IsNullOrWhiteSpace(_lastState.Time) ? DateTime.Now.ToString("HH:mm") : _lastState.Time;
        string entry = $"{t} {note}";
        if (_tourTimeline.Count > 0 && _tourTimeline[^1].EndsWith(note)) return;
        _tourTimeline.Add(entry);
        while (_tourTimeline.Count > 4) _tourTimeline.RemoveAt(0);
    }
    private int _offroadSec;
    private DateTime _lastDrivingWarn = DateTime.MinValue;
    private DateTime _lastServiceWarn = DateTime.MinValue;
    private DateTime _lastTempWarn = DateTime.MinValue;
    private DateTime _lastAirWarn = DateTime.MinValue;
    private DateTime _lastPropWarn = DateTime.MinValue;
    private bool _announcedDirtyBus = false;
    private bool _announcedDepotReturn = false;

    private static string BuildTechHelpHint(string low, FunkState st)
    {
        if (string.IsNullOrWhiteSpace(low)) return null;
        if (low.Contains("bremse") || low.Contains("feststell") || low.Contains("haltestellenbremse") || low.Contains("rollt nicht") || low.Contains("blockiert"))
        {
            string liveBlocker = (st.StopBrakeBlockers != null && st.StopBrakeBlockers.Count > 0)
                ? $"Aktiver Blocker laut Bordsystem: {string.Join(", ", st.StopBrakeBlockers)}. "
                : (st.DoorClearance ? "Live-Status: Türfreigabe ist noch AKTIV! " : "");
            return $"TECHNIK-HILFE HALTESTELLENBREMSE: {liveBlocker}Erkläre dem Fahrer praxisnah: 1) Türfreigabe komplett ausschalten und prüfen, ob wirklich alle Türen zu sind (Lichtschranke/Nothahn), 2) Feststellbremse lösen, 3) einmal kurz das Bremspedal voll durchtreten und dann leicht Gas geben, 4) bei zu wenig Druckluft kurz im Leerlauf aufpumpen lassen.";
        }
        if (low.Contains("tür") || low.Contains("tuer") || low.Contains("piep") || low.Contains("schließt nicht") || low.Contains("lichtschranke") || low.Contains("rampe") || low.Contains("rollstuhl"))
        {
            return $"TECHNIK-HILFE TÜR/RAMPE: {(st.DoorAlarm ? "Türalarm ist gerade aktiv. " : "")}Erkläre kurz: Türfreigabe aus- und wieder einschalten, prüfen ob die Rollstuhlrampe komplett eingefahren ist oder ob Fahrgäste in der Lichtschranke stehen (zur Not per Durchsage bitten zurückzutreten).";
        }
        if (low.Contains("fährt nicht") || low.Contains("startet nicht") || low.Contains("geht nicht an") || low.Contains("zündung") || low.Contains("ladekabel") || low.Contains("stecker") || low.Contains("gang") || low.Contains("motor"))
        {
            string liveProb = (!st.Ignition ? "Zündung ist aktuell AUS. " : "") + (st.ChargerPlugged ? "Ladekabel steckt noch! " : "") + (st.AirPressureLow ? "Druckluft ist zu niedrig! " : "");
            return $"TECHNIK-HILFE ANFAHREN/MOTOR: {liveProb}Erkläre kurz: Prüfen ob Zündung/Motor an ist, Gang D eingelegt ist, Feststellbremse gelöst ist, alle Türen zu sind und beim E-Bus alle Ladeklappen/Stecker ab sind.";
        }
        if (low.Contains("druckluft") || low.Contains("luftdruck") || low.Contains("zisch"))
        {
            return "TECHNIK-HILFE DRUCKLUFT: Sag dem Fahrer, er soll den Gang auf Neutral (N) stellen, im Stand kurz laufen lassen (evtl. leicht Gas antippen) bis die Kessel wieder vollen Druck haben, erst dann löst die Federspeicher-Bremse.";
        }
        if (low.Contains("dreck") || low.Contains("schmutz") || low.Contains("waschanlage") || low.Contains("sauber"))
        {
            return $"INFO WASCHANLAGE: Dein Bus ist aktuell zu {st.DirtPct} Prozent verschmutzt. Nach der Schicht auf dem Betriebshof einfach durch die Waschanlage fahren.";
        }
        return null;
    }

    private string _lastMapForShifts = "";
    private bool _loggedInitialState = false;
    private int _lastLoggedPlanCount = -1;
    private int _lineStopPoolMapCount = 0;
        private readonly Queue<string> _recentAiStops = new();
    private string _netIncidentWagon = "";
    private string _netIncidentLine = "";
    private string _netIncidentStop = "";
    private string _netIncidentDesc = "";
    private DateTime _netIncidentUntil = DateTime.MinValue;
    private bool _netIncidentFollowupDone = false;
    private bool _netIncidentPlayerWarned = false;
    private DateTime _driverPauseUntilUtc = DateTime.MinValue;
    private int _pauseEndIngameMins = -1;
    private int _pauseDriveTicks;

    private static int? ParseClockMinutes(string hhmm)
    {
        if (string.IsNullOrWhiteSpace(hhmm)) return null;
        var m = Regex.Match(hhmm.Trim(), @"(\d{1,2})\s*[:.]\s*(\d{2})");
        if (!m.Success) return null;
        if (int.TryParse(m.Groups[1].Value, out int h) && int.TryParse(m.Groups[2].Value, out int min) && h >= 0 && h <= 23 && min >= 0 && min <= 59)
            return h * 60 + min;
        return null;
    }

    private string TryHandlePauseMic(string low)
    {
        bool hasPauseWord = low.Contains("pause") || low.Contains("wendezeit");
        bool isQuestion = low.Contains("wann ") || low.Contains("wie lange") || low.Contains("wo ");
        bool isResume = low.Contains("vorbei") || low.Contains("beendet") || low.Contains("zurück") || low.Contains("wieder da") || low.Contains("fahre weiter") || low.Contains("weiterfahren") || low.Contains("geht weiter");

        if (_driverPauseUntilUtc > DateTime.UtcNow && (isResume || (!hasPauseWord && (low.Contains("weiter") || low.Contains("zurück")))))
        {
            _driverPauseUntilUtc = DateTime.MinValue;
            _pauseEndIngameMins = -1;
            _pauseDriveTicks = 0;
            LogLine("SYSTEM", "Pause beendet (per Funk zurückgemeldet).", _cyan);
            return "PAUSE BEENDET: Der Fahrer meldet sich aus der Pause zurück und fährt weiter. Wünsche kurz gute Weiterfahrt.";
        }

        if (!hasPauseWord || isQuestion || isResume) return null;

        string untilLabel = "";
        int targetMins = -1;
        var tm = Regex.Match(low, @"\bbis\s*(?:um\s*)?(\d{1,2})\s*(?:[:.,]|uhr)\s*(\d{2})?\b");
        if (tm.Success && int.TryParse(tm.Groups[1].Value, out int th) && th >= 0 && th <= 23)
        {
            int tmin = (tm.Groups[2].Success && int.TryParse(tm.Groups[2].Value, out int pm)) ? pm : 0;
            if (tmin >= 0 && tmin <= 59)
            {
                targetMins = th * 60 + tmin;
                untilLabel = $"{th:00}:{tmin:00} Uhr";
            }
        }

        _pauseEndIngameMins = -1;
        _pauseDriveTicks = 0;
        int? curIngame = ParseClockMinutes(_lastState.Time);
        if (targetMins >= 0 && curIngame.HasValue)
        {
            int diff = (targetMins - curIngame.Value + 1440) % 1440;
            if (diff > 0 && diff <= 120)
            {
                _pauseEndIngameMins = targetMins;
                _driverPauseUntilUtc = DateTime.UtcNow.AddMinutes(Math.Max(2, diff + 5));
            }
            else
            {
                _driverPauseUntilUtc = DateTime.UtcNow.AddMinutes(10);
                untilLabel = "";
            }
        }
        else
        {
            _driverPauseUntilUtc = DateTime.UtcNow.AddMinutes(10);
        }

        string logUntil = string.IsNullOrEmpty(untilLabel) ? "ca. 10 Min / bis Weiterfahrt" : $"{untilLabel} Ingame";
        LogLine("SYSTEM", $"Pausen-Modus aktiv ({logUntil}) - Leitstelle lässt dich in Ruhe.", _cyan);
        return string.IsNullOrEmpty(untilLabel)
            ? "PAUSE GEMELDET: Der Fahrer geht jetzt in die Pause (auch falls Whisper leichte Hörfehler hat). Bestätige ihm freundlich seine Pause und sag, er soll sich melden wenn es weitergeht."
            : $"{('P')}AUSE GEMELDET: Der Fahrer geht jetzt bis {untilLabel} in die Pause (auch falls Whisper leichte Hörfehler hat). Bestätige ihm freundlich die Pause bis {untilLabel}.";
    }
    private DateTime _spawnGraceUntil = DateTime.MinValue;
    private string _lastWagonForGrace = "";
    private volatile string _lastGenSource = "Bereit";

    private readonly HashSet<string> _greetedAiWagons = new();
    private string _lastColleagueWagon = "";
    private int _lastColleagueSeed;
    private FunkVoiceRole _lastColleagueRole = FunkVoiceRole.FahrerMann;
    private DateTime _lastColleagueTime = DateTime.MinValue;
    private bool _lastColleagueWasMeet = false;
    private string _lastIncomingToPlayer = "";
    private string _lastIncomingSpeaker = "";
    private DateTime _lastIncomingTime = DateTime.MinValue;
    private DateTime _nextAiCall = DateTime.UtcNow.AddSeconds(35);

    public MainForm(bool autoStarted)
    {
        _autoStarted = autoStarted;
        _menuDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        _modDir = Directory.GetParent(_menuDir)?.FullName ?? _menuDir;
        _stateFile = Path.Combine(_modDir, "ipc", "funk_state.json");
        _cfgFile = Path.Combine(_modDir, "config.json");
        FunkDebugLog.Init(_modDir);
        LoadConfig();
        _memoryFile = Path.Combine(_modDir, "memory.json");
        LoadMemory();
        _audio = new RadioAudioEngine(_menuDir);
        _mic = new MicPttEngine(_menuDir, _cfg.MicDevice);
        _llm = new LocalLlmEngine(_menuDir);
        _overlay = new OverlayServer(_menuDir);
        _mic.OnPttFinished += text => BeginInvoke(() => HandleMicTranscript(text));
        _mic.OnPttPartial += text => BeginInvoke(() =>
        {
            if (_pttHeld)
            {
                string shortTxt = text.Length > 22 ? text[..22] + "…" : text;
                _lblPttStatus.Text = $"🔴 \"{shortTxt}\"";
                _lblPttStatus.ForeColor = _red;
            }
        });

        InitUI();
        ApplyConfig();

        _timer.Interval = 1000;
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        _pttTimer.Interval = 40;
        _pttTimer.Tick += (_, _) => OnPttPoll();
        _pttTimer.Start();
        _ = CheckForUpdatesAsync();
        Shown += (_, _) => CheckAndOfferModelDownload();

        LogLine("SYSTEM", $"Betriebsfunk bereit | Mic: {_mic.StatusMessage} | KI-Texte: {(_llm.IsInstalled ? _llm.ModelLabel : "Aus")}", _green);
        var piperList = string.Join(", ", _audio.VoiceOptions.Where(v => v.IsPiper).Select(v => v.Label).Take(12));
        FunkDebugLog.Write("BOOT_SYS", $"ver={Program.AppVersion} llm={_llm.ModelLabel}(on={_cfg.UseLocalLlm}) ai={_cfg.AiChatter} fun={_cfg.FunMode} freq={_cfg.Frequency} mic={_mic.SelectedMic}(ok={_mic.IsAvailable}) memTours={_memory.TotalTours} memNotes={_memory.Notes.Count} voices=[{piperList}]");
    }

    private void CheckAndOfferModelDownload()
    {
        if (!ModelDownloaderForm.HasMissingModels(_menuDir)) return;
        using var dlg = new ModelDownloaderForm(_menuDir);
        dlg.ShowDialog(this);
        if (dlg.DownloadedAnything)
        {
            try
            {
                string exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, WorkingDirectory = _menuDir });
                    Close();
                }
            }
            catch { }
        }
    }

    private static string FormatKeyName(int vk) => vk switch
    {
        <= 0 => "Aus",
        0x05 => "Maus 4",
        0x06 => "Maus 5",
        0x04 => "Maus Mitte",
        0x14 => "CapsLock",
        0xA0 or 0x10 => "Shift",
        0xA2 or 0x11 => "Strg",
        0xA4 or 0x12 => "Alt",
        _ => ((Keys)vk).ToString()
    };

    private void OpenHandsetWindow()
    {
        if (_handset != null && !_handset.IsDisposed)
        {
            _handset.BringToFront();
            return;
        }
        _handset = new HandsetForm(_menuDir)
        {
            OnZ1Funkprobe = TriggerDispatchSample,
            OnZ2AiFunk = TriggerAiChatter,
            OnZ3Stau = TriggerDriverReportStau,
            OnZ4Pause = TriggerDriverBreak,
            OnRI_Briefing = () => HandleMicTranscript("Lagebericht"),
            OnRII_Help = ShowMicHelpDialog,
            OnKey1_Ready = () => HandleMicTranscript("Bin wieder einsatzbereit und fahre weiter"),
            OnKey2_Weather = () => HandleMicTranscript("Wie ist das Wetter und die Verkehrslage?"),
            OnKey3_Schedule = () => HandleMicTranscript("Wie ist mein Fahrplan und meine Zeit?"),
            OnKey4_Colleagues = () => HandleMicTranscript("Ist ein Kollege in meiner Nähe?"),
            OnKey5_Systemtest = () => HandleMicTranscript("Systemtest"),
            OnKey6_Pause = TriggerDriverBreak,
            OnKey7_TechCheck = () => HandleMicTranscript("Mein Bus fährt nicht los, prüfe bitte Bremse und Technik!"),
            OnKey8_ToggleStrict = () =>
            {
                string nextP = _cfg.Preset == "Easy" ? "Mittel" : (_cfg.Preset == "Mittel" ? "Hard" : "Easy");
                ApplyPreset(nextP);
                _loadingCfg = true;
                if (_cmbPreset != null) _cmbPreset.SelectedItem = nextP;
                _loadingCfg = false;
                SaveConfig();
                LogLine("SYSTEM", $"Strenge gewechselt auf: {nextP}", _cyan);
            },
            OnKey9_Ack = TriggerDriverAck,
            OnKey0_Notruf = TriggerDriverReportIssue,
            OnKeyStar_Mute = () => { _chkMute.Checked = !_chkMute.Checked; },
            OnVolumeDelta = delta =>
            {
                int nv = Math.Clamp(_cfg.Volume + delta, 0, 100);
                _cfg.Volume = nv; _trkVol.Value = nv; _audio.Volume = nv; SaveConfig();
            },
            OnPttDown = () =>
            {
                _pttHeld = true; _pttPressTime = DateTime.UtcNow;
                if (_cfg.MicPttEnabled && _mic.IsAvailable) { _lblPttStatus.Text = "SENDE - SPRICH!"; _lblPttStatus.ForeColor = _red; _mic.StartPtt(_cfg.Volume); }
            },
            OnPttUp = () =>
            {
                _pttHeld = false;
                if (_cfg.MicPttEnabled && _mic.IsAvailable) { _lblPttStatus.Text = "Verarbeite..."; _lblPttStatus.ForeColor = _amber; _mic.StopPtt(_cfg.Volume); }
            }
        };
        _handset.Show(this);
    }

    private void SyncOverlay()
    {
        bool inPause = _lastState.Finished || DateTime.UtcNow < _driverPauseUntilUtc;
        string fms = _lastState.Accidents > 0 && (DateTime.UtcNow - _lastPromptTime).TotalSeconds < 20 && _lastPromptContext == "accident" ? "S0 NOTRUF"
            : (_pttHeld ? "S5 SPRECH"
            : (_lastState.Finished ? "S6 WENDE"
            : (inPause ? "S6 PAUSE"
            : (_lastState.InWorld ? "S1 BEREIT" : "STANDBY"))));
        string led = _pttHeld ? "tx"
            : (_audio.IsSpeaking ? "rx"
            
            : (fms == "S0 NOTRUF" ? "alarm" : "idle"));
        string tStr = string.IsNullOrWhiteSpace(_lastState.Time) ? DateTime.Now.ToString("HH:mm") : _lastState.Time;
        if (tStr.Length >= 5) tStr = tStr[..5];
        string offCompact = "";
        int? offS = ParseOffsetSeconds(_lastState.Offset);
        if (offS != null) offCompact = (offS.Value >= 0 ? "+" : "-") + (Math.Abs(offS.Value) / 60) + "m";
        string l2 = _lastState.InWorld ? $"{MyLine} {tStr} {offCompact}".Trim() : "WARTE AUF BUS";
        var snap = _overlay.UpdateAndGet(MyLine, fms, led, l2, _audio.IsSpeaking, _audio.ActiveSpeaker, _pttHeld, MyWagon);
        _handset?.UpdateSnapshot(snap);
    }


    private void UpdateLoadingBar()
    {
        SyncOverlay();
        if (_pnlLoadBar == null) return;
        bool busy = _llm.IsGenerating;
        bool booting = !busy && _cfg.UseLocalLlm && _llm.IsInstalled && !_llm.IsReady;
        if (!busy && !booting)
        {
            if (_pnlLoadBar.Visible) _pnlLoadBar.Visible = false;
            return;
        }
        _pnlLoadBar.BackColor = busy ? _cyan : _amber;
        if (!_pnlLoadBar.Visible) _pnlLoadBar.Visible = true;
        int maxX = Math.Max(1, _pnlLoadBg.Width - _pnlLoadBar.Width);
        _loadBarX += _loadBarDir * 9;
        if (_loadBarX >= maxX) { _loadBarX = maxX; _loadBarDir = -1; }
        else if (_loadBarX <= 0) { _loadBarX = 0; _loadBarDir = 1; }
        _pnlLoadBar.Left = _loadBarX;
        if (busy)
        {
            long sec = _llm.GeneratingMs / 1000;
            _lblVoices.Text = $"{_audio.LastSynthEngine} | KI: Denkt... ({sec}s)";
        }
        else if (_lblVoices != null && !_lblVoices.Text.StartsWith(_audio.LastSynthEngine, StringComparison.Ordinal))
        {
            string llmTag = _cfg.UseLocalLlm ? (_llm.IsReady ? " | KI: Bereit" : " | KI: Lädt...") : "";
            _lblVoices.Text = $"{_audio.LastSynthEngine}{llmTag}";
        }
    }

    private void OnPttPoll()
    {
        UpdateLoadingBar();
        if (_captureTarget > 0)
        {
            // Erfasst jede Tastaturtaste oder Maus-Seitentaste (XButton1/2, Middle)
            int[] extraMouse = { 0x04, 0x05, 0x06 };
            foreach (int mk in extraMouse)
            {
                if ((GetAsyncKeyState(mk) & 0x8000) != 0)
                {
                    FinishKeyCapture(mk);
                    return;
                }
            }
            for (int vk = 0x08; vk <= 0xFE; vk++)
            {
                if (vk is 0x10 or 0x11 or 0x12) continue; // lieber L/R oder normale Tasten
                if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                {
                    if (vk == (int)Keys.Escape) { CancelKeyCapture(); return; }
                    if (_captureTarget is 2 or 3 && (vk == (int)Keys.Delete || vk == (int)Keys.Back))
                    {
                        FinishKeyCapture(0);
                        return;
                    }
                    FinishKeyCapture(vk);
                    return;
                }
            }
            return;
        }

        if (_cfg.PttKey > 0)
        {
            bool down = (GetAsyncKeyState(_cfg.PttKey) & 0x8000) != 0;

            if (down && !_pttHeld)
            {
                _pttHeld = true;
                _pttPressTime = DateTime.UtcNow;
                if (_cfg.MicPttEnabled)
                {
                    if (_mic.IsAvailable)
                    {
                        _lblPttStatus.Text = "🔴 SENDE – SPRICH!";
                        _lblPttStatus.ForeColor = _red;
                        _mic.StartPtt(_cfg.Volume);
                    }
                    else
                    {
                        LogLine("SYSTEM", $"Mikrofon nicht bereit: {_mic.StatusMessage}", _red);
                    }
                }
                else
                {
                    TriggerDriverAck();
                }
            }
            else if (!down && _pttHeld)
            {
                _pttHeld = false;
                if (_cfg.MicPttEnabled && _mic.IsAvailable)
                {
                    _lblPttStatus.Text = "Verarbeite...";
                    _lblPttStatus.ForeColor = _amber;
                    _mic.StopPtt(_cfg.Volume);
                }
            }
        }

        if (_cfg.QuickYesKey > 0)
        {
            bool yDown = (GetAsyncKeyState(_cfg.QuickYesKey) & 0x8000) != 0;
            if (yDown && !_yesHeld) { _yesHeld = true; TriggerQuickReply(true); }
            else if (!yDown && _yesHeld) _yesHeld = false;
        }
        else _yesHeld = false;

        if (_cfg.QuickNoKey > 0)
        {
            bool nDown = (GetAsyncKeyState(_cfg.QuickNoKey) & 0x8000) != 0;
            if (nDown && !_noHeld) { _noHeld = true; TriggerQuickReply(false); }
            else if (!nDown && _noHeld) _noHeld = false;
        }
        else _noHeld = false;
    }

    private void FinishKeyCapture(int vk)
    {
        int target = _captureTarget;
        _captureTarget = 0;
        if (target == 1) { _cfg.PttKey = vk; _pttHeld = true; }
        else if (target == 2) { _cfg.QuickYesKey = vk; _yesHeld = true; }
        else if (target == 3) { _cfg.QuickNoKey = vk; _noHeld = true; }
        SaveConfig();
        UpdatePttButtonText();
        _lblPttStatus.Text = vk == 0 ? "Deaktiviert" : "Gespeichert!";
        _lblPttStatus.ForeColor = _green;
    }

    private void CancelKeyCapture()
    {
        _captureTarget = 0;
        UpdatePttButtonText();
        _lblPttStatus.Text = _mic.IsAvailable ? "Bereit (halten)" : "Kein Mic";
        _lblPttStatus.ForeColor = _muted;
    }

    private void UpdatePttButtonText()
    {
        if (_btnPttKey != null)
        {
            _btnPttKey.Text = _captureTarget == 1 ? "Drücke Taste..." : $"Taste: {FormatKeyName(_cfg.PttKey)}";
            _btnPttKey.BackColor = _captureTarget == 1 ? _amber : Color.FromArgb(45, 53, 72);
            _btnPttKey.ForeColor = _captureTarget == 1 ? Color.Black : _text;
        }
        if (_btnYesKey != null)
        {
            _btnYesKey.Text = _captureTarget == 2 ? "Drücke Taste..." : $"✓ Ja: {FormatKeyName(_cfg.QuickYesKey)}";
            _btnYesKey.BackColor = _captureTarget == 2 ? _amber : Color.FromArgb(22, 78, 55);
            _btnYesKey.ForeColor = _captureTarget == 2 ? Color.Black : _text;
        }
        if (_btnNoKey != null)
        {
            _btnNoKey.Text = _captureTarget == 3 ? "Drücke Taste..." : $"✗ Nein: {FormatKeyName(_cfg.QuickNoKey)}";
            _btnNoKey.BackColor = _captureTarget == 3 ? _amber : Color.FromArgb(95, 33, 38);
            _btnNoKey.ForeColor = _captureTarget == 3 ? Color.Black : _text;
        }
    }

    private void TriggerQuickReply(bool confirm)
    {
        if ((DateTime.UtcNow - _lastQuickReplyUtc).TotalSeconds < 1.5) return;
        _lastQuickReplyUtc = DateTime.UtcNow;

        string sw = MyWagon;
        bool recentPrompt = (DateTime.UtcNow - _lastPromptTime).TotalSeconds <= 120;
        bool recentColleague = !string.IsNullOrEmpty(_lastColleagueWagon) && (DateTime.UtcNow - _lastColleagueTime).TotalSeconds <= 90;
        bool recentIncoming = !string.IsNullOrWhiteSpace(_lastIncomingToPlayer) && (DateTime.UtcNow - _lastIncomingTime).TotalSeconds <= 150;

        string BuildFallback()
        {
            if (recentColleague)
            {
                string cw = _lastColleagueWagon;
                return _lastColleagueWasMeet
                    ? (confirm ? $"Ja {cw}, hier {sw} – geht klar, ich warte kurz auf die Umsteiger!" : $"Sorry {cw}, hier {sw} – kann leider nicht warten, muss direkt weiterfahren!")
                    : (confirm ? $"Ja {cw}, hier {sw} – alles bestens bei mir, gute Fahrt dir auch!" : $"Hi {cw}, hier {sw} – heute ganz schön stressig, aber läuft schon, gute Fahrt!");
            }
            if (recentPrompt && _lastPromptContext == "lostfound")
                return confirm ? $"Wagen {sw} an Leitstelle, ja ich habe die Fundsache hinten gefunden und gebe sie auf dem Hof ab." : $"Wagen {sw} an Leitstelle, negativ – hier liegt hinten leider nichts mehr.";
            if (recentPrompt && _lastPromptContext is "fullbus" or "leftbehind")
                return confirm ? $"Wagen {sw} an Leitstelle, ja bitte schickt mir einen Verstärker, der Bus ist voll!" : $"Wagen {sw} an Leitstelle, nein danke, kein Verstärker nötig – das passt noch.";
            if (recentPrompt && _lastPromptContext is "accident" or "hazard" or "brake")
                return confirm ? $"Wagen {sw} an Leitstelle, ja alles okay bei mir, der Bus ist fahrbereit." : $"Wagen {sw} an Leitstelle, negativ – ich brauche hier bitte Hilfe und Unterstützung!";
            if (recentPrompt && _lastPromptContext is "delay" or "stau")
                return confirm ? $"Wagen {sw} an Leitstelle, verstanden – es rollt langsam wieder an." : $"Wagen {sw} an Leitstelle, negativ – hier geht gerade gar nichts voran.";
            return confirm ? $"Wagen {sw} an Leitstelle, verstanden – geht klar." : $"Wagen {sw} an Leitstelle, negativ – klappt bei mir leider nicht.";
        }

        void DispatchQuick(string spoken)
        {
            Speak($"WAGEN {sw} ({(confirm ? "JA" : "NEIN")})", spoken, FunkVoiceRole.EigenerFahrer, _green, 1.0);
            FunkDebugLog.Write("QUICK_KEY", $"confirm={confirm} ctx={_lastPromptContext} col={_lastColleagueWagon} meet={_lastColleagueWasMeet} spoken=\"{spoken}\"");
            _lastIncomingToPlayer = "";
            HandleMicTranscript(spoken, fromQuickKey: true);
            if (!recentColleague) _lastPromptTime = DateTime.MinValue;
        }

        if (_cfg.UseLocalLlm && _llm.IsReady)
        {
            string lineSnap = MyLine, stopSnap = ActiveStop;
            string incSpk = recentIncoming ? _lastIncomingSpeaker : (recentColleague ? $"Wagen {_lastColleagueWagon}" : "Leitstelle");
            string incTxt = recentIncoming ? _lastIncomingToPlayer : "";
            string colW = _lastColleagueWagon;
            bool toCol = recentColleague;
            System.Threading.Tasks.Task.Run(async () =>
            {
                string aiLine = await _llm.GenerateQuickDriverReplyAsync(sw, lineSnap, stopSnap, incSpk, incTxt, confirm, toCol, colW);
                BeginInvoke(() => DispatchQuick(!string.IsNullOrWhiteSpace(aiLine) ? aiLine : BuildFallback()));
            });
            return;
        }

        DispatchQuick(BuildFallback());
    }

    private void SetPromptContext(string ctx)
    {
        _lastPromptContext = ctx;
        _lastPromptTime = DateTime.UtcNow;
    }

    private void HandleMicTranscript(string spoken) => HandleMicTranscript(spoken, false);

    private void HandleMicTranscript(string spoken, bool fromQuickKey)
    {
        if (!fromQuickKey)
        {
            _lblPttStatus.Text = _mic.IsAvailable ? "Bereit (halten)" : "Kein Mic";
            _lblPttStatus.ForeColor = _muted;

            double heldSec = (DateTime.UtcNow - _pttPressTime).TotalSeconds;
            if (string.IsNullOrWhiteSpace(spoken))
            {
                if (heldSec < 0.6)
                {
                    LogLine("SYSTEM", $"Taste {FormatKeyName(_cfg.PttKey)} bitte beim Sprechen gedrückt halten!", _muted);
                }
                else
                {
                    LogLine($"WAGEN {MyWagon} (MIC)", "(nichts verstanden – Mikrofon aktiv?)", _muted);
                    Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                        $"Wagen {MyWagon}, du warst gerade nicht zu verstehen – bitte noch einmal wiederholen, kommen.",
                        FunkVoiceRole.Leitstelle, _amber, 1.0);
                }
                return;
            }

            LogLine($"WAGEN {MyWagon} (MIC)", $"\"{spoken}\"", _green);
            FunkDebugLog.Write("MIC", $"held={heldSec:0.1}s spoken=\"{spoken}\"");
        }

                spoken = Regex.Replace(spoken, @"\bverkehrs?\s+und\s+fall\b", "Verkehrsunfall", RegexOptions.IgnoreCase);
        spoken = Regex.Replace(spoken, @"\bun\s+fall\b", "Unfall", RegexOptions.IgnoreCase);
        spoken = Regex.Replace(spoken, @"\bhalte\s*stellen?\s*bremse\b", "Haltestellenbremse", RegexOptions.IgnoreCase);
        spoken = Regex.Replace(spoken, @"\balten?\s+stelle\b", "Haltestelle", RegexOptions.IgnoreCase);
        string low = spoken.ToLowerInvariant();
        string sw = MyWagon;
        string stop = ActiveStop;
        string cur = !string.IsNullOrWhiteSpace(_lastState.CurStop) ? _lastState.CurStop : stop;
        bool recentPrompt = (DateTime.UtcNow - _lastPromptTime).TotalSeconds <= 120;
        string pauseCtx = TryHandlePauseMic(low);
        string memCtx = TryHandleMemoryMic(spoken, low);
        string briefCtx = TryHandleBriefingOrTestMic(low);
                        string techCtx = BuildTechHelpHint(low, _lastState);
        string emergencyCtx = (low.Contains("unfall") || low.Contains("notfall") || low.Contains("verletzt") || low.Contains("polizei") || low.Contains("rettung") || low.Contains("krankenwagen"))
            ? "NOTFALL GEMELDET: Der Fahrer meldet einen echten Unfall/Notfall! Reagiere SOFORT ernst: Sag ihm, er soll sofort anhalten und Warnblinker einschalten, frag nach Verletzten und sag, dass Polizei/Rettungswagen geschickt werden!"
            : null;
        if ((recentPrompt && _lastPromptContext == "fullbus" && (low.Contains("nein") || low.Contains("kein") || low.Contains("passt") || low.Contains("geht") || low.Contains("schaff")))
            || (low.Contains("kein") && low.Contains("verstärker")))
        {
            _tourDeclinedReinforcement = true;
            AddTourMemory("Fahrer lehnte Verstärker ab");
        }
        else if (recentPrompt && (_lastPromptContext is "accident" or "hazard" or "brake") && (low.Contains("nein") || low.Contains("fahrbereit") || low.Contains("alles gut") || low.Contains("alles ok") || low.Contains("kein")))
        {
            AddTourMemory("Vorfall geklärt: Bus fahrbereit");
        }
        else if (recentPrompt && (_lastPromptContext is "delay" or "stau"))
        {
            AddTourMemory("Stau/Verspätung besprochen");
            _lastStauCall = DateTime.UtcNow.AddMinutes(8);
            _lastLateCall = DateTime.UtcNow.AddMinutes(8);
        }

        // 0. Direkte Antwort an den gerade funkenden Kollegen (Vorbeifahrt oder Anschluss) – ausser "Leitstelle/Zentrale" wurde gesagt!
        if (!string.IsNullOrEmpty(_lastColleagueWagon) && (DateTime.UtcNow - _lastColleagueTime).TotalSeconds <= 90 &&
            !low.Contains("leitstelle") && !low.Contains("zentrale"))
        {
            string cw = _lastColleagueWagon;
            var cRole = _lastColleagueRole;
            int cSeed = _lastColleagueSeed;
            _lastColleagueTime = DateTime.UtcNow;
            if (_cfg.UseLocalLlm && _llm.IsReady)
            {
                string mapSnap = MapTitle, lineSnap = MyLine, stopSnap = cur;
                string timeSnap = string.IsNullOrWhiteSpace(_lastState.Time) ? DateTime.Now.ToString("HH:mm") : _lastState.Time;
                string myW = MyWagon;
                var moodSnap = GetCurrentMood();
                System.Threading.Tasks.Task.Run(async () =>
                {
                    string colRep = await _llm.GenerateEventCallAsync(
                        mapSnap, myW, lineSnap, stopSnap, timeSnap, moodSnap, _cfg.FunMode,
                        $"Dein Busfahrer-Kollege (Wagen {myW}) antwortet dir gerade direkt über Funk: \"{spoken}\". Antworte ihm locker und passend in 1 kurzen Satz.",
                        asColleague: true, colleagueWagonSpoken: cw, isPriority: true);
                    BeginInvoke(() =>
                    {
                        string outTxt = !string.IsNullOrWhiteSpace(colRep) ? colRep : Pick(
                            $"Alles klar {myW}, hier {cw} – geht klar, gute Fahrt dir!",
                            $"Verstanden {myW}, bis nachher auf der Strecke, Ende.");
                        Speak($"WAGEN {cw} (KOLLEGE)", outTxt, cRole, _cyan, 1.0, cSeed, 120, wagonId: cw);
                    });
                });
                return;
            }
            _lastColleagueWagon = "";
            Speak($"WAGEN {cw} (KOLLEGE)", $"Alles klar {sw}, danke dir – gute Weiterfahrt, Ende.", cRole, _cyan, 1.0, cSeed, 120, wagonId: cw);
            return;
        }

        // 0b. Wenn lokale KI (Gemma-3-4B / Qwen Offline) bereit ist -> 100% freie, menschliche Antwort mit voller Live-Telemetrie!
        if (_cfg.UseLocalLlm && _llm.IsReady)
        {
            string mapSnap = MapTitle, swSnap = MyWagon, lineSnap = MyLine;
            string curSnap = cur, nxtSnap = stop, offSnap = _lastState.Offset ?? "", timeSnap = _lastState.Time ?? "";
            string recentReason = (recentPrompt && !string.IsNullOrWhiteSpace(_lastLeitstelleReason)) ? $"Anlass deines letzten Rufs an den Fahrer: {_lastLeitstelleReason}" : (recentPrompt ? _lastPromptContext : "normaler Betrieb");
            string ctxSnap = briefCtx ?? memCtx ?? pauseCtx ?? emergencyCtx ?? techCtx ?? recentReason;
            if (recentPrompt) { _lastPromptContext = "general"; _lastLeitstelleReason = ""; _lastPromptTime = DateTime.MinValue; }
                        bool wantsTelemetry =
                !string.IsNullOrEmpty(techCtx) || !string.IsNullOrEmpty(briefCtx) ||
                low.Contains("wetter") || low.Contains("regen") || low.Contains("fahrplan") ||
                low.Contains("zeit") || low.Contains("pünktlich") || low.Contains("spät") ||
                low.Contains("früh") || low.Contains("akku") || low.Contains("tank") ||
                low.Contains("energie") || low.Contains("voll") || low.Contains("fahrg") ||
                low.Contains("leute") || low.Contains("kolleg") || low.Contains("nähe") ||
                low.Contains("blitzer") || low.Contains("stau") || low.Contains("einsatz") ||
                low.Contains("status") || low.Contains("wo bin") || low.Contains("betriebshof") ||
                low.Contains("bremse") || low.Contains("tür") || low.Contains("druckluft") ||
                low.Contains("schmutz") || low.Contains("dreck") || low.Contains("unfall") || low.Contains("schaden") || low.Contains("bus") || low.Contains("linie") || low.Contains("ziel") || low.Contains("haltestelle") || low.Contains("halt") || low.Contains("störung") || low.Contains("problem") || low.Contains("fehler") || low.Contains("tempo") || low.Contains("heizung") || low.Contains("klima") || low.Contains("temperatur") || low.Contains("warnblinker") || low.Contains("laden") || low.Contains("notfall") || low.Contains("verletzt") || low.Contains("polizei") || low.Contains("rettung") || low.Contains("krankenwagen") || low.Contains("hilfe") || low.Contains("schwer");
            string telemetrySnap = wantsTelemetry ? BuildTelemetryContext() : $"Linie {MyLine}, aktuell bei {cur}.";
            var moodSnap = GetCurrentMood();
            System.Threading.Tasks.Task.Run(async () =>
            {
                string aiReply = await _llm.GenerateMicReplyAsync(
                    spoken, mapSnap, swSnap, lineSnap, curSnap, nxtSnap, offSnap, timeSnap, ctxSnap, moodSnap, _cfg.FunMode, telemetrySnap);
                BeginInvoke(() =>
                {
                    if (!string.IsNullOrWhiteSpace(aiReply))
                    {
                        _lastGenSource = "Live-KI";
                        Speak($"LEITSTELLE {mapSnap.ToUpperInvariant()}", aiReply, FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(moodSnap));
                    }
                    else
                    {
                        _lastGenSource = "Fallback";
                        HandleMicFallbackKeywords(spoken, low, sw, stop, cur, recentPrompt);
                    }
                });
            });
            return;
        }

        HandleMicFallbackKeywords(spoken, low, sw, stop, cur, recentPrompt);
    }

    private void HandleMicFallbackKeywords(string spoken, string low, string sw, string stop, string cur, bool recentPrompt)
    {
        if (low.Contains("hilfe") || low.Contains("unfall") || low.Contains("störung") || low.Contains("werkstatt")
            || low.Contains("service") || low.Contains("notfall") || low.Contains("polizei") || low.Contains("rettung")
            || low.Contains("krankenwagen") || low.Contains("panne") || low.Contains("kaputt") || low.Contains("defekt")
            || low.Contains("verletzt") || low.Contains("unterstützung"))
        {
            string reply = (low.Contains("polizei") || low.Contains("rettung") || low.Contains("krankenwagen") || low.Contains("verletzt") || low.Contains("notfall"))
                ? $"Verstanden Wagen {sw}, wir alarmieren sofort Polizei und Rettungsdienst Richtung {cur}. Bleib vor Ort abgesichert stehen, Leitstelle bleibt auf Kanal. Kommen."
                : $"Leitstelle {MapTitle} hat verstanden, Wagen {sw}. Warnblinker anlassen, wir schicken sofort den Servicewagen Richtung {cur}. Ende.";
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", reply, FunkVoiceRole.Leitstelle, _red, 1.02);
            return;
        }

        // 2. Stau / Rückstau / Verkehr / Ampel / Baustelle / Falschparker / Verspätung
        if (low.Contains("stau") || low.Contains("verkehr") || low.Contains("verspätung") || low.Contains("ampel")
            || low.Contains("baustelle") || low.Contains("falschparker") || low.Contains("nicht weiter") || low.Contains("blockiert"))
        {
            string reply = Pick(
                $"Leitstelle {MapTitle} verstanden, Wagen {sw}. Verkehrsbehinderung vor {stop} ist vermerkt, kein Stress – einfach sicher weiterfahren. Ende.",
                $"Danke für die Meldung, Wagen {sw}. Wir tragen die Verzögerung bei {stop} im System ein und informieren die Folgekurse. Gute Fahrt, Ende."
            );
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", reply, FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }

        // 3. Pause / Wendezeit / Feierabend / Abmelden
        if (low.Contains("pause") || low.Contains("wende") || low.Contains("feierabend") || low.Contains("abmelden")
            || low.Contains("endhaltestelle") || low.Contains("angekommen"))
        {
            string reply = Pick(
                $"Leitstelle {MapTitle} verstanden, Wagen {sw}. Angenehme Pause und bis zur nächsten Abfahrt. Ende.",
                $"Alles klar Wagen {sw}, erhol dich gut an {cur}. Leitstelle Ende."
            );
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", reply, FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }

        // 4. Funkprobe / Test / Empfang
        if (low.Contains("funkprobe") || low.Contains("test") || low.Contains("hörst du") || low.Contains("empfang") || low.Contains("komme ich rein"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Hier Leitstelle {MapTitle}, Wagen {sw} kommt laut und deutlich rein. Alles bestens auf Linie {MyLine}, gute Fahrt. Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }

        // 5. Fahrplan / Zeit / Pünktlich / Anschluss
        if (low.Contains("fahrplan") || low.Contains("pünktlich") || low.Contains("zeit") || low.Contains("anschluss"))
        {
            string offTxt = string.IsNullOrWhiteSpace(_lastState.Offset) ? "voll im Plan" : $"bei {_lastState.Offset}";
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Leitstelle {MapTitle} an Wagen {sw}. Laut System liegst du auf der {MyLine} aktuell {offTxt}, nächster Halt ist {stop}. Gute Weiterfahrt, Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }

        // 5b. Easter Eggs fürs eigene Mikrofon!
        string destStop = string.IsNullOrWhiteSpace(_lastState.EndStop) ? "der Endhaltestelle" : _lastState.EndStop;

        if (low.Contains("kaffee") || low.Contains("müde"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Wagen {sw}, die Kaffeemaschine im Aufenthaltsraum läuft schon auf Hochtouren. Halt noch bis {destStop} durch, ich stell dir eine Tasse warm! Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }
        if (low.Contains("toilette") || low.Contains("klo") || low.Contains("muss mal"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Verstanden Wagen {sw}. An {destStop} wartet das Fahrer-WC auf dich. Bis dahin bitte schön sanft über die Schlaglöcher fahren! Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }
        if (low.Contains("hunger") || low.Contains("currywurst") || low.Contains("döner") || low.Contains("pizza"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Leitstelle an Wagen {sw}. Wenn du dir bei {stop} was zu essen holst, bring der Zentrale bitte eine Portion mit! Aber erst nach der Schicht, kommen.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }
        if (low.Contains("chat") || low.Contains("stream") || low.Contains("twitch") || low.Contains("grüße") || low.Contains("gruß"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                Pick(
                    $"Äh, Wagen {sw}, mit wem redest du da vorne eigentlich? Hier ist Betriebsfunk, kein Livestream! Na gut, schöne Grüße zurück und natürlich an den Chat – Augen auf die Straße! Ende.",
                    $"Schöne Grüße zurück aus der Zentrale {MapTitle}, Wagen {sw}! Und natürlich auch liebe Grüße an alle, die gerade mitfahren! Ende."
                ),
                FunkVoiceRole.Leitstelle, _cyan, 1.02);
            return;
        }
        if (low.Contains("moin") || low.Contains("hallo") || low.Contains("servus") || low.Contains("guten morgen") || low.Contains("guten tag") || low.Contains("guten abend"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                Pick(
                    $"Moin Wagen {sw}! Hier Leitstelle {MapTitle}, alles ruhig bei dir auf der Linie {MyLine}? Gute Fahrt dir, kommen.",
                    $"Hallo Wagen {sw}, schön deine Stimme zu hören! Läuft alles rund auf der {MyLine}? Ende.",
                    $"Grüß dich Wagen {sw}, Zentrale {MapTitle} ist auf Empfang! Was gibt's auf der {MyLine}? Kommen."
                ),
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }
        if (low.Contains("verfahren") || low.Contains("wo bin ich"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Wagen {sw}, laut unserem GPS bist du aktuell im Bereich {cur} auf Linie {MyLine}. Immer schön der Nase nach Richtung {destStop}, das wird schon! Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }
        if (low.Contains("formel") || low.Contains("turbo") || low.Contains("bleifuß") || low.Contains("schneller"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Wagen {sw}, wir fahren hier Linienbus und keine Formel eins! Denk an die Oma auf Platz vier. Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.02);
            return;
        }
        if (low.Contains("nach hause") || low.Contains("wo ist mein feierabend"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Wagen {sw}, erst noch sauber die Linie {MyLine} zu Ende fahren, danach wartet das Sofa. Du schaffst das! Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }
        if (low.Contains("alien") || low.Contains("mayday") || low.Contains("geheimcode"))
        {
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Wagen {sw}, bitte etwas weniger Energy-Drinks im Cockpit! Auf unserem Radar ist alles komplett normal. Gute Weiterfahrt, Ende.",
                FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }

        // 6. Positiv / Verstanden / Alles in Ordnung / Fahrbereit / Kontext-Antwort!
        if (low.Contains("verstanden") || low.Contains("alles klar") || low.Contains("ordnung") || low.Contains("alles gut")
            || low.Contains("fahrbereit") || low.Contains("fährt noch") || low.Contains("alles heil") || low.Contains("nichts passiert")
            || low.Contains("nix passiert") || low.Contains("nur gestreift") || low.Contains("alles dran") || low.Contains("passt")
            || low.Contains("läuft") || low.Contains("kann weiter") || low.Contains("brauch nichts") || low.Contains("brauche nichts")
            || low.Contains("danke") || low.Contains("roger") || low.Contains("weiter") || low.Contains("ruhig")
            || low.Contains("kein") || low.Contains("niemand") || low.Contains("ok") || low.Contains("geht klar") || low == "ja" || low == "ja.")
        {
            string reply = (recentPrompt && _lastPromptContext is "accident" or "brake")
                ? Pick(
                    $"Alles klar Wagen {sw}, gut zu hören, dass alles fahrbereit und niemand verletzt ist. Dann weiter auf der {MyLine}. Ende.",
                    $"Top, Wagen {sw} – danke für die Rückmeldung. Wenn später noch was auffällt, einfach melden. Ende."
                )
                : (recentPrompt && _lastPromptContext == "hazard")
                    ? $"Verstanden Wagen {sw}, kein Werkstattwagen nötig. Meld dich, falls doch was ist. Ende."
                    : Pick(
                        $"Alles klar, Wagen {sw}, ist notiert. Ende.",
                        $"Verstanden Wagen {sw}, danke für die Rückmeldung. Ende."
                    );
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", reply, FunkVoiceRole.Leitstelle, _amber, 1.0);
            return;
        }

        // 7. Freie Meldung natürlich & menschlich beantworten
        Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            Pick(
                $"Wagen {sw}, du warst gerade ein bisschen abgehackt – sag mir nochmal kurz, was genau anliegt, kommen.",
                $"Leitstelle {MapTitle} hat's grob verstanden, Wagen {sw}. Alles okay bei dir auf der {MyLine}? Kommen.",
                $"Verstanden Wagen {sw}, ich behalte die Linie {MyLine} im Auge. Melde dich, falls was ist, Ende.",
                $"Hey Wagen {sw}, Funk hat gerade kurz geknackst – falls du was brauchst, einfach nochmal kurz durchrufen! Ende."
            ),
            FunkVoiceRole.Leitstelle, _amber, 1.0);
    }

        private void LoadMemory()
    {
        try
        {
            if (!File.Exists(_memoryFile)) return;
            var m = JsonSerializer.Deserialize<DriverMemory>(File.ReadAllText(_memoryFile, Encoding.UTF8));
            if (m != null)
            {
                _memory.TotalTours = m.TotalTours;
                _memory.LastMap = m.LastMap ?? "";
                _memory.LastLine = m.LastLine ?? "";
                _memory.LastSummary = m.LastSummary ?? "";
                _memory.Notes = m.Notes ?? new List<string>();
            }
        }
        catch { }
    }

    private void SaveMemory()
    {
        try { File.WriteAllText(_memoryFile, JsonSerializer.Serialize(_memory, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8); } catch { }
    }

    private void RecordTourSummary(FunkState st)
    {
        if (st == null || string.IsNullOrWhiteSpace(st.Line)) return;
        string tk = $"{st.Map}|{st.Line}|{st.EndStop}";
        if (tk == _lastRecordedTourKey) return;
        _lastRecordedTourKey = tk;
        _memory.TotalTours++;
        _memory.LastMap = MapTitle;
        _memory.LastLine = st.Line;
        var probs = new List<string>();
        if (st.Accidents > 0) probs.Add($"{st.Accidents} Unfall");
        if (st.PropertyDamages > 0) probs.Add($"{st.PropertyDamages} Sachschaden");
        if (st.ExtremeBrakes > 0) probs.Add($"{st.ExtremeBrakes} Vollbremsung");
        _memory.LastSummary = probs.Count == 0
            ? $"Vorherige Tour ({MapTitle}, Linie {st.Line}): lief unfallfrei."
            : $"Vorherige Tour ({MapTitle}, Linie {st.Line}): {string.Join(", ", probs)}.";
        SaveMemory();
    }

    private string TryHandleMemoryMic(string spoken, string low)
    {
        if (low.Contains("gedächtnis löschen") || low.Contains("alles vergessen"))
        {
            _memory.Notes.Clear();
            SaveMemory();
            LogLine("SYSTEM", "Offline-Gedächtnis (Notizen) geleert.", _cyan);
            return "GEDCHTNIS GELSCHT: Bestätige kurz, dass du deine Notizen gelöscht hast.";
        }
        var mm = Regex.Match(spoken, @"\bmerk(?:e)?\s+(?:dir|euch)\s*[:,-]?\s*(.+)$", RegexOptions.IgnoreCase);
        if (!mm.Success) mm = Regex.Match(spoken, @"\bspeicher(?:e)?\s+(?:dir|das)?\s*[:,-]?\s*(.+)$", RegexOptions.IgnoreCase);
        if (mm.Success)
        {
            string note = mm.Groups[1].Value.Trim().TrimEnd('.', '!', '?');
            if (note.Length >= 4)
            {
                if (_memory.Notes.Count >= 15) _memory.Notes.RemoveAt(0);
                _memory.Notes.Add(note);
                SaveMemory();
                LogLine("SYSTEM", $"{('G')}emerkt: \"{note}\"", _cyan);
                return $"{('G')}EMERKT: Der Fahrer hat dir gerade gesagt: \"{note}\". Bestätige kurz und freundlich, dass du dir das gemerkt hast.";
            }
        }
        return null;
    }

    private void LoadConfig()
    {
        try
        {
            if (!File.Exists(_cfgFile)) return;
            var c = JsonSerializer.Deserialize<FunkConfig>(File.ReadAllText(_cfgFile, Encoding.UTF8));
            if (c != null)
            {
                _cfg.Volume = Math.Clamp(c.Volume, 0, 100);
                _cfg.Muted = c.Muted;
                _cfg.AiChatter = c.AiChatter;
                _cfg.RadioEffect = c.RadioEffect;
                _cfg.FunMode = c.FunMode;
                _cfg.UseLocalLlm = c.UseLocalLlm;
                if (!string.IsNullOrWhiteSpace(c.Frequency)) _cfg.Frequency = c.Frequency;
                if (!string.IsNullOrWhiteSpace(c.Mood)) _cfg.Mood = c.Mood;
                if (!string.IsNullOrWhiteSpace(c.LeitstelleVoice)) _cfg.LeitstelleVoice = c.LeitstelleVoice;
                if (!string.IsNullOrWhiteSpace(c.DriverVoice)) _cfg.DriverVoice = c.DriverVoice;
                if (c.PttKey > 0) _cfg.PttKey = c.PttKey;
                _cfg.QuickYesKey = Math.Max(0, c.QuickYesKey);
                _cfg.QuickNoKey = Math.Max(0, c.QuickNoKey);
                _cfg.MicPttEnabled = c.MicPttEnabled;
                                if (!string.IsNullOrWhiteSpace(c.MicDevice)) _cfg.MicDevice = c.MicDevice;
                if (!string.IsNullOrWhiteSpace(c.Preset)) _cfg.Preset = c.Preset;
                _cfg.PctSpeed = Math.Clamp(c.PctSpeed, 0, 100);
                _cfg.PctDriving = Math.Clamp(c.PctDriving, 0, 100);
                _cfg.PctService = Math.Clamp(c.PctService, 0, 100);
                _cfg.PctSchedule = Math.Clamp(c.PctSchedule, 0, 100);
            }
        }
        catch { }
    }

    private void SaveConfig()
    {
        try { File.WriteAllText(_cfgFile, JsonSerializer.Serialize(_cfg, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8); } catch { }
    }

    private void SelectVoiceControl(ComboBox cmb, NumericUpDown num, string savedId, VoiceOption fallback)
    {
        VoiceOption chosen = null;
        int speakerVal = 0;

        if (!string.IsNullOrWhiteSpace(savedId))
        {
            chosen = _audio.VoiceOptions.FirstOrDefault(v => v.Id == savedId);
            if (chosen == null && savedId.StartsWith("piper:", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = savedId.Split(':');
                if (parts.Length >= 3 && int.TryParse(parts[2], out int sp))
                {
                    chosen = _audio.VoiceOptions.FirstOrDefault(v => v.Id == $"piper:{parts[1]}:custom");
                    speakerVal = sp;
                }
            }
        }
        chosen ??= fallback ?? _audio.VoiceOptions.FirstOrDefault();
        if (chosen != null)
        {
            cmb.SelectedItem = chosen;
            bool isCustom = chosen.Id.EndsWith(":custom", StringComparison.OrdinalIgnoreCase) && chosen.NumSpeakers > 1;
            num.Enabled = isCustom;
            num.Maximum = Math.Max(0, chosen.NumSpeakers - 1);
            num.Value = Math.Clamp(speakerVal, 0, (int)num.Maximum);
        }
    }

    private string ResolveVoiceId(ComboBox cmb, NumericUpDown num)
    {
        if (cmb.SelectedItem is not VoiceOption vo) return "";
        if (vo.Id.EndsWith(":custom", StringComparison.OrdinalIgnoreCase))
        {
            string prefix = vo.Id[..^"custom".Length];
            return prefix + ((int)num.Value).ToString();
        }
        return vo.Id;
    }

    private void ApplyConfig()
    {
        _loadingCfg = true;
        _trkVol.Value = Math.Clamp(_cfg.Volume, 0, 100);
        _chkMute.Checked = _cfg.Muted;
        _chkAi.Checked = _cfg.AiChatter;
        _chkFx.Checked = _cfg.RadioEffect;
        _chkFun.Checked = _cfg.FunMode;
        _chkLlm.Checked = _cfg.UseLocalLlm && _llm.IsInstalled;
        _chkLlm.Enabled = _llm.IsInstalled;
        _llm.SetEnabled(_chkLlm.Checked);
        _chkMicPtt.Checked = _cfg.MicPttEnabled;
        if (_cmbMicDevice.Items.Count > 0)
        {
            string wantedMic = !string.IsNullOrWhiteSpace(_cfg.MicDevice) ? _cfg.MicDevice : _mic.SelectedMic;
            if (!string.IsNullOrWhiteSpace(wantedMic) && _cmbMicDevice.Items.Contains(wantedMic))
                _cmbMicDevice.SelectedItem = wantedMic;
            else
                _cmbMicDevice.SelectedIndex = 0;
        }
        UpdatePttButtonText();
                if (_cmbFreq.Items.Contains(_cfg.Frequency)) _cmbFreq.SelectedItem = _cfg.Frequency;
        else _cmbFreq.SelectedIndex = 1;
        if (_cmbPreset != null)
        {
            if (_cmbPreset.Items.Contains(_cfg.Preset)) _cmbPreset.SelectedItem = _cfg.Preset;
            else _cmbPreset.SelectedIndex = 1;
        }
        UpdateStrictnessLabel();

        var defaultLs = _audio.VoiceOptions.FirstOrDefault(v => v.Id.EndsWith(":mood", StringComparison.OrdinalIgnoreCase))
            ?? _audio.VoiceOptions.FirstOrDefault(v => v.Id.Contains("thorsten", StringComparison.OrdinalIgnoreCase))
            ?? _audio.VoiceOptions.FirstOrDefault();
        var defaultDr = _audio.VoiceOptions.FirstOrDefault(v => v.Id.Contains("thorsten-high", StringComparison.OrdinalIgnoreCase))
            ?? _audio.VoiceOptions.FirstOrDefault();
        SelectVoiceControl(_cmbLsVoice, _numLsSpeaker, _cfg.LeitstelleVoice, defaultLs);
        SelectVoiceControl(_cmbDrvVoice, _numDrvSpeaker, _cfg.DriverVoice, defaultDr);
        _loadingCfg = false;

        _audio.Volume = _cfg.Volume;
        _audio.Muted = _cfg.Muted;
        _audio.RadioEffect = _cfg.RadioEffect;
        _audio.LeitstelleVoiceId = ResolveVoiceId(_cmbLsVoice, _numLsSpeaker);
        _audio.DriverVoiceId = ResolveVoiceId(_cmbDrvVoice, _numDrvSpeaker);
    }

    private void InitUI()
    {
        Text = $"The Bus - Betriebsfunk & Leitstelle  v{Program.AppVersion}";
        Size = new Size(490, 790);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _bg;
        ForeColor = _text;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        var pnlHead = new Panel { Location = new Point(0, 0), Size = new Size(490, 68), BackColor = _card };
        Controls.Add(pnlHead);
        pnlHead.Controls.Add(new Panel { Location = new Point(0, 0), Size = new Size(490, 3), BackColor = _amber });

        pnlHead.Controls.Add(new Label
        {
            Text = "📻 BETRIEBSFUNK / LEITSTELLE",
            Font = _fTitle,
            ForeColor = _text,
            Location = new Point(14, 10),
            AutoSize = true
        });

        _lblStatus = new Label
        {
            Text = "Standby (warte auf Bus...)",
            Font = _fSmall,
            ForeColor = _amber,
            Location = new Point(290, 14),
            Size = new Size(176, 18),
            TextAlign = ContentAlignment.MiddleRight
        };
        pnlHead.Controls.Add(_lblStatus);

        _lblMeta = new Label
        {
            Text = "Wagen: --  |  Linie: --  |  Map: --  |  KI-Busse: 0",
            Font = _fSmall,
            ForeColor = _muted,
            Location = new Point(14, 40),
            Size = new Size(452, 18)
        };
        pnlHead.Controls.Add(_lblMeta);

        _lblUpdate = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.Black,
            BackColor = _green,
            Location = new Point(14, 44),
            Size = new Size(452, 20),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Visible = false
        };
        _lblUpdate.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_updateUrl))
                try { Process.Start(new ProcessStartInfo(_updateUrl) { UseShellExecute = true }); } catch { }
        };
        pnlHead.Controls.Add(_lblUpdate);
        _lblUpdate.BringToFront();

        // Controls card
        var pnlCtrl = new Panel { Location = new Point(14, 78), Size = new Size(446, 384), BackColor = _card };
        Controls.Add(pnlCtrl);

        _chkMute = new CheckBox { Text = "Stumm", Font = _fSmall, ForeColor = _text, Location = new Point(12, 11), AutoSize = true };
        _chkMute.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.Muted = _chkMute.Checked; ApplyConfig(); SaveConfig(); } };
        pnlCtrl.Controls.Add(_chkMute);

        _chkAi = new CheckBox { Text = "KI-Funk", Font = _fSmall, ForeColor = _text, Location = new Point(78, 11), AutoSize = true };
        _chkAi.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.AiChatter = _chkAi.Checked; SaveConfig(); } };
        pnlCtrl.Controls.Add(_chkAi);

        _chkFx = new CheckBox { Text = "Filter", Font = _fSmall, ForeColor = _text, Location = new Point(146, 11), AutoSize = true };
        _chkFx.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.RadioEffect = _chkFx.Checked; ApplyConfig(); SaveConfig(); } };
        pnlCtrl.Controls.Add(_chkFx);

        _chkFun = new CheckBox { Text = "Easter Eggs", Font = _fSmall, ForeColor = _text, Location = new Point(204, 11), AutoSize = true };
        _chkFun.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.FunMode = _chkFun.Checked; SaveConfig(); } };
        pnlCtrl.Controls.Add(_chkFun);

        _chkLlm = new CheckBox { Text = "🧠 Live-KI", Font = _fSmall, ForeColor = _cyan, Location = new Point(296, 11), AutoSize = true };
        _chkLlm.CheckedChanged += (_, _) =>
        {
            if (_loadingCfg) return;
            _cfg.UseLocalLlm = _chkLlm.Checked;
            _llm.SetEnabled(_cfg.UseLocalLlm);
            SaveConfig();
        };
        pnlCtrl.Controls.Add(_chkLlm);

        pnlCtrl.Controls.Add(new Label { Text = "Lautstärke:", Font = _fSmall, ForeColor = _muted, Location = new Point(12, 44), Size = new Size(76, 18) });
        _trkVol = new TrackBar { AutoSize = false, Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Location = new Point(90, 40), Size = new Size(160, 24), BackColor = _card };
        _trkVol.Scroll += (_, _) => { if (!_loadingCfg) { _cfg.Volume = _trkVol.Value; _audio.Volume = _cfg.Volume; SaveConfig(); } };
        pnlCtrl.Controls.Add(_trkVol);

        pnlCtrl.Controls.Add(new Label { Text = "Häufigkeit:", Font = _fSmall, ForeColor = _muted, Location = new Point(260, 44), Size = new Size(68, 18) });
        _cmbFreq = new ComboBox { Location = new Point(332, 40), Size = new Size(102, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = _bg, ForeColor = _text };
        _cmbFreq.Items.AddRange(new object[] { "Ruhig", "Normal", "Viel" });
        _cmbFreq.SelectedIndexChanged += (_, _) => { if (!_loadingCfg) { _cfg.Frequency = _cmbFreq.SelectedItem?.ToString() ?? "Normal"; SaveConfig(); ScheduleNextAiCall(); } };
        pnlCtrl.Controls.Add(_cmbFreq);

        pnlCtrl.Controls.Add(new Label { Text = "Leitstelle-Stimme:", Font = _fSmall, ForeColor = _muted, Location = new Point(12, 76), Size = new Size(112, 18) });
        _cmbLsVoice = new ComboBox { Location = new Point(126, 72), Size = new Size(238, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = _bg, ForeColor = _text };
        foreach (var vo in _audio.VoiceOptions) _cmbLsVoice.Items.Add(vo);
        _numLsSpeaker = new NumericUpDown { Location = new Point(370, 72), Size = new Size(64, 24), Minimum = 0, Maximum = 235, BackColor = _bg, ForeColor = _text, BorderStyle = BorderStyle.FixedSingle, Enabled = false };
        void UpdateLsVoice()
        {
            if (_loadingCfg) return;
            if (_cmbLsVoice.SelectedItem is VoiceOption vo)
            {
                bool isCustom = vo.Id.EndsWith(":custom", StringComparison.OrdinalIgnoreCase) && vo.NumSpeakers > 1;
                _numLsSpeaker.Enabled = isCustom;
                if (isCustom) _numLsSpeaker.Maximum = Math.Max(0, vo.NumSpeakers - 1);
                string resolved = ResolveVoiceId(_cmbLsVoice, _numLsSpeaker);
                _cfg.LeitstelleVoice = resolved;
                _audio.LeitstelleVoiceId = resolved;
                SaveConfig();
            }
        }
        _cmbLsVoice.SelectedIndexChanged += (_, _) => UpdateLsVoice();
        _numLsSpeaker.ValueChanged += (_, _) => UpdateLsVoice();
        pnlCtrl.Controls.Add(_cmbLsVoice);
        pnlCtrl.Controls.Add(_numLsSpeaker);

        pnlCtrl.Controls.Add(new Label { Text = "Deine Stimme:", Font = _fSmall, ForeColor = _muted, Location = new Point(12, 108), Size = new Size(112, 18) });
        _cmbDrvVoice = new ComboBox { Location = new Point(126, 104), Size = new Size(238, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = _bg, ForeColor = _text };
        foreach (var vo in _audio.VoiceOptions) _cmbDrvVoice.Items.Add(vo);
        _numDrvSpeaker = new NumericUpDown { Location = new Point(370, 104), Size = new Size(64, 24), Minimum = 0, Maximum = 235, BackColor = _bg, ForeColor = _text, BorderStyle = BorderStyle.FixedSingle, Enabled = false };
        void UpdateDrvVoice()
        {
            if (_loadingCfg) return;
            if (_cmbDrvVoice.SelectedItem is VoiceOption vo)
            {
                bool isCustom = vo.Id.EndsWith(":custom", StringComparison.OrdinalIgnoreCase) && vo.NumSpeakers > 1;
                _numDrvSpeaker.Enabled = isCustom;
                if (isCustom) _numDrvSpeaker.Maximum = Math.Max(0, vo.NumSpeakers - 1);
                string resolved = ResolveVoiceId(_cmbDrvVoice, _numDrvSpeaker);
                _cfg.DriverVoice = resolved;
                _audio.DriverVoiceId = resolved;
                SaveConfig();
            }
        }
        _cmbDrvVoice.SelectedIndexChanged += (_, _) => UpdateDrvVoice();
        _numDrvSpeaker.ValueChanged += (_, _) => UpdateDrvVoice();
        pnlCtrl.Controls.Add(_cmbDrvVoice);
        pnlCtrl.Controls.Add(_numDrvSpeaker);

        // Mic Push-to-Talk & Configurable Hotkey row
        _chkMicPtt = new CheckBox { Text = "🎙️ Eigenes Mic (PTT)", Font = _fSmall, ForeColor = _text, Location = new Point(12, 138), AutoSize = true };
        _chkMicPtt.CheckedChanged += (_, _) => { if (!_loadingCfg) { _cfg.MicPttEnabled = _chkMicPtt.Checked; SaveConfig(); } };
        pnlCtrl.Controls.Add(_chkMicPtt);

        _btnPttKey = MakeBtn("Taste: F9", 156, 134, 110, Color.FromArgb(45, 53, 72), _text);
        _btnPttKey.Height = 24;
        _btnPttKey.Click += (_, _) =>
        {
            _captureTarget = 1;
            UpdatePttButtonText();
            _lblPttStatus.Text = "Taste drücken (ESC)";
            _lblPttStatus.ForeColor = _amber;
        };
        pnlCtrl.Controls.Add(_btnPttKey);

        var btnMicHelp = MakeBtn("?", 270, 134, 26, Color.FromArgb(56, 189, 248), Color.Black);
        btnMicHelp.Height = 24;
        btnMicHelp.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        btnMicHelp.Click += (_, _) => ShowMicHelpDialog();
        pnlCtrl.Controls.Add(btnMicHelp);

        _lblPttStatus = new Label
        {
            Text = _mic.IsAvailable ? "Bereit (halten)" : "Kein Mic",
            Font = _fSmall,
            ForeColor = _muted,
            Location = new Point(300, 138),
            Size = new Size(134, 18),
            TextAlign = ContentAlignment.MiddleRight
        };
        pnlCtrl.Controls.Add(_lblPttStatus);

        // Mikrofon-Auswahl (direkt für Mischpult / GoXLR / Headset!)
        pnlCtrl.Controls.Add(new Label { Text = "Mikrofon-Gerät:", Font = _fSmall, ForeColor = _muted, Location = new Point(12, 170), Size = new Size(112, 18) });
        _cmbMicDevice = new ComboBox { Location = new Point(126, 166), Size = new Size(308, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = _bg, ForeColor = _text };
        foreach (string dev in _mic.MicDevices) _cmbMicDevice.Items.Add(dev);
        _cmbMicDevice.SelectedIndexChanged += (_, _) =>
        {
            if (_loadingCfg) return;
            string chosen = _cmbMicDevice.SelectedItem?.ToString() ?? "";
            if (!string.IsNullOrWhiteSpace(chosen) && _mic.SelectMicDevice(chosen))
            {
                _cfg.MicDevice = chosen;
                SaveConfig();
                LogLine("SYSTEM", $"Mikrofon gewechselt auf: {chosen}", _cyan);
            }
        };
        pnlCtrl.Controls.Add(_cmbMicDevice);

        // Schnell-Antwort Hotkeys (frei anlernbar, Entf = Aus)
        pnlCtrl.Controls.Add(new Label { Text = "Schnell-Antwort:", Font = _fSmall, ForeColor = _muted, Location = new Point(12, 202), Size = new Size(108, 18) });
        _btnYesKey = MakeBtn("✓ Ja: Aus", 126, 198, 150, Color.FromArgb(22, 78, 55), _text);
        _btnYesKey.Height = 24;
        _btnYesKey.Click += (_, _) =>
        {
            _captureTarget = 2;
            UpdatePttButtonText();
            _lblPttStatus.Text = "Taste / Entf=Aus";
            _lblPttStatus.ForeColor = _amber;
        };
        pnlCtrl.Controls.Add(_btnYesKey);

        _btnNoKey = MakeBtn("✗ Nein: Aus", 282, 198, 152, Color.FromArgb(95, 33, 38), _text);
        _btnNoKey.Height = 24;
        _btnNoKey.Click += (_, _) =>
        {
            _captureTarget = 3;
            UpdatePttButtonText();
            _lblPttStatus.Text = "Taste / Entf=Aus";
            _lblPttStatus.ForeColor = _amber;
        };
        pnlCtrl.Controls.Add(_btnNoKey);

        // Action Buttons Row 1
        var btnTestLs = MakeBtn("📻 Funkprobe", 12, 234, 138, _amber, Color.Black);
        btnTestLs.Click += (_, _) => TriggerDispatchSample();
        pnlCtrl.Controls.Add(btnTestLs);

        var btnTestAi = MakeBtn("🚌 KI-Funk", 156, 234, 136, Color.FromArgb(14, 165, 233), Color.White);
        btnTestAi.Click += (_, _) => TriggerAiChatter();
        pnlCtrl.Controls.Add(btnTestAi);

        var btnAck = MakeBtn("✅ Quittieren", 298, 234, 136, Color.FromArgb(16, 185, 129), Color.Black);
        btnAck.Click += (_, _) => TriggerDriverAck();
        pnlCtrl.Controls.Add(btnAck);

        // Action Buttons Row 2 (Driver reports -> Leitstelle replies!)
        var btnStau = MakeBtn("🚧 Stau melden", 12, 268, 138, Color.FromArgb(55, 65, 81), _text);
        btnStau.Click += (_, _) => TriggerDriverReportStau();
        pnlCtrl.Controls.Add(btnStau);

        var btnHelp = MakeBtn("⚠️ Störung / Hilfe", 156, 268, 136, Color.FromArgb(185, 28, 28), Color.White);
        btnHelp.Click += (_, _) => TriggerDriverReportIssue();
        pnlCtrl.Controls.Add(btnHelp);

        var btnBreak = MakeBtn("Pause / Wende", 298, 268, 136, Color.FromArgb(55, 65, 81), _text);
        btnBreak.Click += (_, _) => TriggerDriverBreak();
        pnlCtrl.Controls.Add(btnBreak);

        pnlCtrl.Controls.Add(new Label { Text = "Strenge:", Font = _fSmall, ForeColor = _muted, Location = new Point(12, 310), Size = new Size(56, 18) });
        _cmbPreset = new ComboBox { Location = new Point(70, 306), Size = new Size(102, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = _bg, ForeColor = _text };
        _cmbPreset.Items.AddRange(new object[] { "Easy", "Mittel", "Hard", "Eigene" });
        _cmbPreset.SelectedIndexChanged += (_, _) =>
        {
            if (_loadingCfg) return;
            string p = _cmbPreset.SelectedItem?.ToString() ?? "Mittel";
            ApplyPreset(p);
            SaveConfig();
        };
        pnlCtrl.Controls.Add(_cmbPreset);

        var btnStrict = MakeBtn("Regler (%)", 180, 305, 108, Color.FromArgb(45, 53, 72), _text);
        btnStrict.Height = 25;
        btnStrict.Click += (_, _) => ShowStrictnessDialog();
        pnlCtrl.Controls.Add(btnStrict);

        _lblStrictSummary = new Label
        {
            Text = "50% / 55% / 55% / 55%",
            Font = _fSmall,
            ForeColor = _cyan,
            Location = new Point(292, 310),
            Size = new Size(142, 18),
            TextAlign = ContentAlignment.MiddleRight
        };
        pnlCtrl.Controls.Add(_lblStrictSummary);

        var btnHandset = MakeBtn("Funkgerät-Ansicht", 12, 342, 152, Color.FromArgb(16, 185, 129), Color.Black);
        btnHandset.Click += (_, _) => OpenHandsetWindow();
        pnlCtrl.Controls.Add(btnHandset);

        var btnObsCopy = MakeBtn("OBS-Link kopieren", 172, 342, 148, Color.FromArgb(56, 189, 248), Color.Black);
        btnObsCopy.Click += (_, _) =>
        {
            try { Clipboard.SetText($"http://127.0.0.1:{OverlayServer.Port}/"); } catch { }
            LogLine("SYSTEM", $"OBS Browser-Source Link kopiert: http://127.0.0.1:{OverlayServer.Port}/", _cyan);
        };
        pnlCtrl.Controls.Add(btnObsCopy);

        pnlCtrl.Controls.Add(new Label
        {
            Text = $"OBS Port {OverlayServer.Port}",
            Font = _fSmall,
            ForeColor = _muted,
            Location = new Point(326, 347),
            Size = new Size(108, 18),
            TextAlign = ContentAlignment.MiddleRight
        });

        // Voices info
        _lblVoices = new Label
        {
            Text = "Stimmen-Engine: Bereit (Piper Neural + 236 MLS Stimmen)",
            Font = _fSmall,
            ForeColor = _muted,
            Location = new Point(14, 470),
            Size = new Size(446, 16)
        };
        Controls.Add(_lblVoices);

        _pnlLoadBg = new Panel { Location = new Point(14, 488), Size = new Size(446, 4), BackColor = Color.FromArgb(28, 34, 48) };
        _pnlLoadBar = new Panel { Location = new Point(0, 0), Size = new Size(110, 4), BackColor = _cyan, Visible = false };
        _pnlLoadBg.Controls.Add(_pnlLoadBar);
        Controls.Add(_pnlLoadBg);

        // Radio Log
        _rtbLog = new RichTextBox
        {
            Location = new Point(14, 496),
            Size = new Size(446, 242),
            BackColor = Color.FromArgb(10, 12, 17),
            ForeColor = _text,
            Font = _fMono,
            ReadOnly = true,
            BorderStyle = BorderStyle.None
        };
        Controls.Add(_rtbLog);

        FormClosing += (_, _) =>
        {
            _pttTimer.Stop();
            _timer.Stop();
            if (_lastState.TourActive) RecordTourSummary(_lastState);
            _handset?.Close();
            _overlay?.Dispose();
            _llm.Dispose();
            _mic.Dispose();
            _audio.Dispose();
        };
    }

    private void ShowMicHelpDialog()
    {
        using var dlg = new Form
        {
            Text = "Betriebsfunk & Leitstelle - Komplette Anleitung & Sprachbefehle",
            Size = new Size(660, 680),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = _bg,
            ForeColor = _text,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var rtb = new RichTextBox
        {
            Location = new Point(12, 12),
            Size = new Size(620, 575),
            BackColor = Color.FromArgb(10, 12, 17),
            ForeColor = _text,
            Font = _fMono,
            ReadOnly = true,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            BorderStyle = BorderStyle.None
        };

        void AddSec(string title, Color col, string body)
        {
            rtb.SelectionColor = col;
            rtb.SelectionFont = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            rtb.AppendText(title + Environment.NewLine);
            rtb.SelectionColor = _text;
            rtb.SelectionFont = _fMono;
            rtb.AppendText(body + Environment.NewLine + Environment.NewLine);
        }

        AddSec("1. ÜBERBLICK (100% OFFLINE)", _amber,
            "Dieses Tool simuliert einen kompletten KI-Betriebsfunk für The Bus:\n" +
            "• Spracherkennung: Whisper (100% offline, dein Mikrofon)\n" +
            "• Live-KI: Lokales Sprachmodell (Menu\\llm\\*.gguf, 0% GPU)\n" +
            "• Sprachausgabe: Piper Neural (deutsche Stimmen + Funk-Filter)\n" +
            "• Spieldaten: UE4SS Lua liest live Bus, Tour, Wetter, Events & KI-Busse aus.");

        AddSec($"2. SO FUNKTIONIERT PUSH-TO-TALK (Aktuelle Taste: {FormatKeyName(_cfg.PttKey)})", _cyan,
            "Taste gedrückt HALTEN -> ca. 0,5 Sek. warten -> deutlich sprechen -> kurz warten -> LOSLASSEN.\n" +
            "Mit aktiver 'Live-KI' kannst du FREI reden (ohne feste Codewörter!).\n" +
            "Die Beispiele unten zeigen dir, was alles möglich ist.\n" +
            "Tipp: Fährt gerade ein KI-Kollege (< 45 m) vorbei, kannst du 45 Sek. lang direkt mit \"Gleichfalls / Gute Fahrt\" antworten!");

        AddSec("3. LAGEBERICHT & LIVE-DATEN ABFRAGEN", _green,
            "• \"Lagebericht\" / \"Briefing\" / \"Was liegt an?\" (komplette Netz-Übersicht)\n" +
            "• \"Wie ist das Wetter?\" / \"Wie liege ich in der Zeit?\"\n" +
            "• \"Wie voll ist der Bus?\" / \"Reicht mein Akku / Tank noch?\"\n" +
            "• \"Ist ein Kollege in der Nähe?\" / \"Wo stehen Blitzer oder Einsätze?\"");

        AddSec("4. WERKSTATT- & BUS-HILFE (liest live deine Bus-Sensoren!)", _cyan,
            "• \"Meine Haltestellenbremse geht nicht raus!\" (prüft Blocker & Türfreigabe)\n" +
            "• \"Meine Türen piepen / schließen nicht!\" / \"Rampe klemmt\"\n" +
            "• \"Mein Bus fährt nicht los!\" (prüft Zündung, Ladekabel, Druckluft, Türen)\n" +
            "• \"Druckluft niedrig\" / \"Wie schmutzig ist mein Bus?\" (Waschanlage)");

        AddSec("5. QUITTIREN / ALLES IN ORDNUNG (kontextabhängig)", _green,
            "• \"Verstanden\" / \"Alles klar\" / \"Alles in Ordnung\" / \"Alles gut\"\n" +
            "• \"Danke Leitstelle\" / \"Roger\" / \"Geht klar\" / \"Okay\"\n" +
            "• \"Keine Verletzten\" / \"Niemand verletzt\" / \"Wir fahren weiter\"\n" +
            "• \"Kein Werkstattwagen nötig\" / \"Alles unter Kontrolle\"");

        AddSec("6. STAU / VERKEHR / VERSPÄTUNG", _amber,
            "• \"Stehe im Stau\" / \"Hier ist Stau\" / \"Rückstau\" / \"Viel Verkehr\"\n" +
            "• \"Melde Stau\" / \"Melde Verspätung\" / \"Es geht nicht weiter\"\n" +
            "• \"Ampel defekt\" / \"Baustelle\" / \"Falschparker\" / \"Haltestelle voll\"");

        AddSec("7. NOTFALL / HILFE / STÖRUNG / UNFALL", _red,
            "• \"Brauche Hilfe\" / \"Brauche Werkstattwagen\" / \"Servicewagen bitte\"\n" +
            "• \"Melde Störung\" / \"Technische Störung\" / \"Panne\" / \"Bus kaputt\"\n" +
            "• \"Unfall melden\" / \"Kollision\" / \"Notfall\"\n" +
            "• \"Polizei bitte\" / \"Rettungswagen bitte\" / \"Krankenwagen bitte\"");

        AddSec("8. PAUSE / WENDEZEIT / FEIERABEND (Lässt dich in Ruhe!)", _cyan,
            "• \"Mache Pause\" / \"Gehe in die Pause\" / \"Bin in der Pause\" / \"Wendezeit\"\n" +
            "• \"Pause bis 18:45\" (Leitstelle lässt dich bis zur Uhrzeit komplett in Ruhe!)\n" +
            "• \"Fahre weiter\" / \"Melde mich zurück\" (oder ab 12 km/h automatisch beendet)\n" +
            "• \"Endhaltestelle erreicht\" / \"Angekommen\" / \"Feierabend\" / \"Melde mich ab\"\n" +
            "Hinweis: Wendezeit am Linien-Ende erkennt das System ebenfalls automatisch.");

        AddSec("9. FUNKPROBE, FAHRPLAN & SYSTEMTEST", _amber,
            "• \"Funkprobe\" / \"Hörst du mich\" / \"Wie komme ich rein\" / \"Test\"\n" +
            "• \"Wie ist mein Fahrplan\" / \"Bin ich pünktlich\" / \"Wie liege ich in der Zeit\"\n" +
            "• \"Anschluss bitte warten\" / \"Systemtest\" (testet Funk + KI-Bus-Dialog)");

        AddSec("10. LANGZEIT-GEDÄCHTNIS (merkt sich Infos dauerhaft!)", _green,
            "• \"Merk dir: Mein Betriebshof ist in Wegberg\" (bleibt nach Neustart erhalten!)\n" +
            "• \"Gedächtnis löschen\" / \"Alles vergessen\" (leert gespeicherte Notizen)");

        AddSec("11. EASTER EGGS (einfach mal ausprobieren!)", _green,
            "• \"Ich brauch Kaffee\" / \"Ich bin müde\" / \"Ich muss mal\" / \"Toilette\"\n" +
            "• \"Hunger\" / \"Currywurst\" / \"Döner\" / \"Pizza\"\n" +
            "• \"Hallo Chat\" / \"Hallo Stream\" / \"Twitch\"\n" +
            "• \"Ich hab mich verfahren\" / \"Wo bin ich\" / \"Ich will nach Hause\"\n" +
            "• \"Formel eins\" / \"Turbo\" / \"Bleifuß\" / \"Aliens\" / \"Mayday\"");

        AddSec("12. BEDIENELEMENTE, BUTTONS & LIVE-ERKENNUNG", _amber,
            "[Schalter & Regler]\n" +
            "• Stumm: Nur Ton aus | KI-Funk: Hintergrund-Busse an/aus\n" +
            "• Filter: Echter Funk-Sound (Bandpass, Rauschen, TETRA-Pieps, Tunnel-Rauschen)\n" +
            "• Easter Eggs: Feiertage & lustige Sprüche | Live-KI: Aus = Phrasen-Fallback\n" +
            "• Häufigkeit: Ruhig / Normal / Viel (passt sich an Tageszeit & Rushhour an)\n" +
            "• Stimmen: 'Thorsten Emotional' wechselt je nach Stimmung (Entspannt/Stress/Gereizt).\n" +
            "  Andere KI-Busse behalten jeweils 4 Std. ihre feste Stimme & feste Linie.\n\n" +
            "[Buttons unten]\n" +
            "• Funkprobe | KI-Funk (sofort auslösen) | Quittieren\n" +
            "• Stau melden | Störung / Hilfe | Pause / Wende\n\n" +
            "[Was die Mod live erkennt]\n" +
            "• Alle Linien, echte Haltestellen pro Linie & Touren aus dem Fahrplan\n" +
            "• Nahe 3D-KI-Busse (Entfernungs-Rauschen & Vorbeifahr-Gruß < 45 m)\n" +
            "• Tempo/Tempolimit (50/50-Chance bei Raserei), Blitzer-Events, Live-Einsätze\n" +
            "• Unfälle, Sachschaden, Vollbremsung, Warnblinker, Stau (>75s Stillstand)\n" +
            "• Regen, Tunnel, Akku <= 20%, Druckluft, Schmutz >= 75%, volle Haltestelle/Bus\n\n" +
            "[Wichtige Dateien in Mods\\TheBusFunk]\n" +
            "• config.json (Einstellungen) | memory.json (Touren & 'Merk dir'-Notizen)\n" +
            "• Menu\\llm\\ (.gguf) | Menu\\voices\\ (.onnx) | ipc\\debug_funk.log (Diagnose)");

        rtb.SelectionStart = 0;
        rtb.ScrollToCaret();
        dlg.Controls.Add(rtb);

        var btnClose = MakeBtn("Schließen", 532, 598, 100, _amber, Color.Black);
        btnClose.Click += (_, _) => dlg.Close();
        dlg.Controls.Add(btnClose);

        dlg.ShowDialog(this);
    }

    private Button MakeBtn(string text, int x, int y, int w, Color bg, Color fg)
    {
        var b = new Button
        {
            Text = text,
            Font = _fSmall,
            Location = new Point(x, y),
            Size = new Size(w, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = fg,
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    private void LogLine(string speaker, string msg, Color col, string voiceTag = null)
    {
        if (InvokeRequired) { BeginInvoke(() => LogLine(speaker, msg, col, voiceTag)); return; }
        string ts = DateTime.Now.ToString("HH:mm:ss");
        _rtbLog.SelectionStart = _rtbLog.TextLength;
        _rtbLog.SelectionColor = _muted;
        _rtbLog.AppendText($"[{ts}] ");
        if (!string.IsNullOrWhiteSpace(voiceTag))
        {
            _rtbLog.SelectionColor = Color.FromArgb(148, 163, 184);
            _rtbLog.AppendText($"({voiceTag}) ");
        }
        _rtbLog.SelectionColor = col;
        _rtbLog.AppendText($"{speaker}: ");
        _rtbLog.SelectionColor = _text;
        _rtbLog.AppendText(msg + Environment.NewLine);
        _rtbLog.ScrollToCaret();
    }

    private static string FormatLineBadge(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return "";
        string t = line.Trim();
        return t.Any(char.IsLetter) ? t : $"L{t}";
    }

    private void Speak(string speaker, string text, FunkVoiceRole role, Color col, double rate = 1.0, int seed = 0, int distM = -1, string wagonId = null, bool forceRole = false, int delayBeforeMs = 0)
    {
        if (role == FunkVoiceRole.Leitstelle) _llm?.RememberLeitstelleCall(text);
        if (role != FunkVoiceRole.EigenerFahrer && !string.IsNullOrWhiteSpace(text) &&
            (text.Contains(MyWagon, StringComparison.OrdinalIgnoreCase) ||
             (!string.IsNullOrEmpty(_lastColleagueWagon) && (DateTime.UtcNow - _lastColleagueTime).TotalSeconds <= 10 && string.Equals(wagonId, _lastColleagueWagon, StringComparison.OrdinalIgnoreCase))))
        {
            _lastIncomingToPlayer = text;
            _lastIncomingSpeaker = speaker;
            _lastIncomingTime = DateTime.UtcNow;
        }
        string normWagon = !string.IsNullOrWhiteSpace(wagonId)
            ? RadioAudioEngine.NormalizeWagonId(wagonId)
            : (role is FunkVoiceRole.FahrerMann or FunkVoiceRole.FahrerFrau ? RadioAudioEngine.NormalizeWagonId(speaker) : "");
        int effDist = distM >= 0 ? distM : (_lastState.InTunnel ? 9500 : (role is FunkVoiceRole.Leitstelle or FunkVoiceRole.EigenerFahrer ? _lastState.DepotDistM : -1));
        if (_cfg.Muted)
        {
            LogLine(speaker, text, col);
            _overlay?.NotifyMessage(speaker, text);
            return;
        }
        _audio.Enqueue(text, role, rate, seed, GetCurrentMood(), effDist, normWagon, forceRole, delayBeforeMs, voiceTag =>
        {
            _overlay?.NotifyMessage(speaker, text);
            if (!IsDisposed) BeginInvoke(() => LogLine(speaker, text, col, voiceTag));
        }, speaker);
    }

    private void SpeakLiveOrFallback(
        string speaker, string fallbackText, string eventSituation,
        FunkVoiceRole role, Color col, double rate = 1.0, int seed = 0, int distM = -1,
        string stopOverride = null, bool asColleague = false, string colleagueWagonSpoken = "",
        bool isPriority = false, bool isBroadcast = false, string wagonId = null)
    {
        if (_cfg.UseLocalLlm && _llm.IsReady)
        {
            string mapSnap = MapTitle;
            if (!asColleague && !isBroadcast && !string.IsNullOrWhiteSpace(eventSituation)) { _lastLeitstelleReason = eventSituation; _lastPromptTime = DateTime.UtcNow; }
            string swSnap = MyWagon;
            string lineSnap = MyLine;
            string stopSnap = !string.IsNullOrWhiteSpace(stopOverride) ? stopOverride : ActiveStop;
            string timeSnap = string.IsNullOrWhiteSpace(_lastState.Time) ? DateTime.Now.ToString("HH:mm") : _lastState.Time;
            var moodSnap = GetCurrentMood();
            bool funSnap = _cfg.FunMode;
            System.Threading.Tasks.Task.Run(async () =>
            {
                string gen = await _llm.GenerateEventCallAsync(
                    mapSnap, swSnap, lineSnap, stopSnap, timeSnap, moodSnap, funSnap,
                    eventSituation, asColleague, colleagueWagonSpoken, isPriority, isBroadcast);
                if (string.IsNullOrWhiteSpace(gen) && !isPriority && _llm.IsPlayerPriorityActive)
                    return; // Spieler hat Vorrang -> Hintergrund-Event still zurückstellen
                _lastGenSource = !string.IsNullOrWhiteSpace(gen) ? "Live-KI" : "Fallback";
                FunkDebugLog.Write("EVT", $"src={(string.IsNullOrWhiteSpace(gen) ? "FALLBACK" : "LLM")} sit=\"{eventSituation}\"");
                BeginInvoke(() => Speak(speaker, !string.IsNullOrWhiteSpace(gen) ? gen : fallbackText, role, col, rate, seed, distM, wagonId));
            });
            return;
        }
        _lastGenSource = "Aus";
        Speak(speaker, fallbackText, role, col, rate, seed, distM, wagonId);
    }

    private void SpeakButtonLiveOrFallback(
        string actionSituation, string fallbackDrv, string fallbackLs,
        Color drvCol, Color lsCol, bool includeLeitstelleReply = true, string stopOverride = null)
    {
        if (_cfg.UseLocalLlm && _llm.IsReady)
        {
            string mapSnap = MapTitle;
            string myWagonSnap = MyWagon;
            string swSnap = myWagonSnap;
            string lineSnap = MyLine;
            string stopSnap = !string.IsNullOrWhiteSpace(stopOverride) ? stopOverride : ActiveStop;
            string timeSnap = string.IsNullOrWhiteSpace(_lastState.Time) ? DateTime.Now.ToString("HH:mm") : _lastState.Time;
            var moodSnap = GetCurrentMood();
            System.Threading.Tasks.Task.Run(async () =>
            {
                var gen = await _llm.GenerateButtonExchangeAsync(
                    mapSnap, swSnap, lineSnap, stopSnap, timeSnap, moodSnap, actionSituation, includeLeitstelleReply);
                BeginInvoke(() =>
                {
                    if (gen != null)
                    {
                        _lastGenSource = "Live-KI";
                        Speak($"WAGEN {myWagonSnap} (DU)", gen.Value.drv, FunkVoiceRole.EigenerFahrer, drvCol, 1.02);
                        if (includeLeitstelleReply && !string.IsNullOrWhiteSpace(gen.Value.ls))
                            Speak($"LEITSTELLE {mapSnap.ToUpperInvariant()}", gen.Value.ls, FunkVoiceRole.Leitstelle, lsCol, 1.0, delayBeforeMs: Random.Shared.Next(1100, 2000));
                    }
                    else
                    {
                        _lastGenSource = "Fallback";
                        Speak($"WAGEN {myWagonSnap} (DU)", fallbackDrv, FunkVoiceRole.EigenerFahrer, drvCol, 1.02);
                        if (includeLeitstelleReply && !string.IsNullOrWhiteSpace(fallbackLs))
                            Speak($"LEITSTELLE {mapSnap.ToUpperInvariant()}", fallbackLs, FunkVoiceRole.Leitstelle, lsCol, 1.0, delayBeforeMs: Random.Shared.Next(1100, 2000));
                    }
                });
            });
            return;
        }
        _lastGenSource = "Aus";
        Speak($"WAGEN {MyWagon} (DU)", fallbackDrv, FunkVoiceRole.EigenerFahrer, drvCol, 1.02);
        if (includeLeitstelleReply && !string.IsNullOrWhiteSpace(fallbackLs))
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", fallbackLs, FunkVoiceRole.Leitstelle, lsCol, 1.0);
    }

    private string GetHolidayName()
    {
        DateTime dt = GetEffectiveDate();
        int d = dt.Day, m = dt.Month;
        if (m == 1 && d == 1) return "Neujahr (1. Januar)";
        if (m == 2 && d == 14) return "Valentinstag";
        if (m == 4 && d == 1) return "1. April";
        if (m == 5 && d == 1) return "Erster Mai (Feiertag)";
        if (m == 10 && d == 3) return "Tag der Deutschen Einheit";
        if (m == 10 && d == 31) return "Halloween";
        if (m == 12 && d == 6) return "Nikolaustag";
        if (m == 12 && d is 24 or 25 or 26) return "Weihnachten";
        if (m == 12 && d == 31) return "Silvester";
        if (dt.DayOfWeek == DayOfWeek.Friday && d == 13) return "Freitag der 13.";
        return null;
    }

    private static T Pick<T>(params T[] items) => items[Random.Shared.Next(items.Length)];

    private string MapTitle => string.IsNullOrWhiteSpace(_lastState.Map) ? "Zentrale" : _lastState.Map;
    private string MyWagon => string.IsNullOrWhiteSpace(_lastState.Wagon) ? "4201" : _lastState.Wagon;
    private string MyLine => string.IsNullOrWhiteSpace(_lastState.Line) ? "Sonderfahrt" : _lastState.Line;
        private void UpdateStrictnessLabel()
    {
        if (_lblStrictSummary != null)
            _lblStrictSummary.Text = $"{_cfg.PctSpeed}% / {_cfg.PctDriving}% / {_cfg.PctService}% / {_cfg.PctSchedule}%";
    }

    private void ApplyPreset(string preset)
    {
        _cfg.Preset = preset;
        if (preset == "Easy")
        {
            _cfg.PctSpeed = 20; _cfg.PctDriving = 25; _cfg.PctService = 30; _cfg.PctSchedule = 25;
            _stressScore = Math.Min(_stressScore, 28);
        }
        else if (preset == "Mittel")
        {
            _cfg.PctSpeed = 55; _cfg.PctDriving = 60; _cfg.PctService = 60; _cfg.PctSchedule = 60;
        }
        else if (preset == "Hard")
        {
            _cfg.PctSpeed = 100; _cfg.PctDriving = 100; _cfg.PctService = 100; _cfg.PctSchedule = 100;
            _stressScore = Math.Max(_stressScore, 65);
        }
        UpdateStrictnessLabel();
    }

    private void ShowStrictnessDialog()
    {
        using var dlg = new Form
        {
            Text = "Realismus & Strenge der Leitstelle (%)",
            Size = new Size(470, 415),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = _bg,
            ForeColor = _text,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var tracks = new List<TrackBar>();
        var pctLabels = new List<Label>();

        void AddSlider(string title, string desc, int y, int val, Action<int> onChange)
        {
            dlg.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold), ForeColor = _amber, Location = new Point(16, y), Size = new Size(340, 18) });
            var lblV = new Label { Text = $"{val}%", Font = new Font("Segoe UI", 9.2f, FontStyle.Bold), ForeColor = _cyan, Location = new Point(380, y), Size = new Size(64, 18), TextAlign = ContentAlignment.MiddleRight };
            dlg.Controls.Add(lblV);
            dlg.Controls.Add(new Label { Text = desc, Font = _fSmall, ForeColor = _muted, Location = new Point(16, y + 18), Size = new Size(428, 16) });
            var trk = new TrackBar { AutoSize = false, Minimum = 0, Maximum = 100, TickFrequency = 10, Value = Math.Clamp(val, 0, 100), Location = new Point(14, y + 36), Size = new Size(430, 26), BackColor = _bg };
            trk.Scroll += (_, _) =>
            {
                lblV.Text = $"{trk.Value}%";
                onChange(trk.Value);
                _cfg.Preset = "Eigene";
                _loadingCfg = true;
                if (_cmbPreset != null) _cmbPreset.SelectedItem = "Eigene";
                _loadingCfg = false;
                UpdateStrictnessLabel();
                SaveConfig();
            };
            dlg.Controls.Add(trk);
            tracks.Add(trk);
            pctLabels.Add(lblV);
        }

        AddSlider("Tempo & GPS-Kontrolle", "0% = nie Tempo-Meckern | 100% = sehr streng (echter Blitzer ab >0% immer)", 14, _cfg.PctSpeed, v => _cfg.PctSpeed = v);
        AddSlider("Fahrweise (Bordstein, Lenken, Abstand, Offroad, Bremsen)", "0% = stumm | 55% = realistisch | 100% = Disponent sieht jeden Rempler", 86, _cfg.PctDriving, v => _cfg.PctDriving = v);
        AddSlider("Fahrgast & Service (Stehen gelassen, Klima, Schmutz, Voll)", "0% = stumm | 100% = sofortige Nachfrage bei jedem Vorfall", 158, _cfg.PctService, v => _cfg.PctService = v);
        AddSlider("Fahrplan & Betrieb (Verspätung, Verfrühung, Stau, Druckluft)", "Easy: ab 7 Min | Mittel: ab 5 Min | Hard: ab 3 Min Abweichung", 230, _cfg.PctSchedule, v => _cfg.PctSchedule = v);

        void SyncUiFromPreset(string p)
        {
            ApplyPreset(p);
            int[] vals = { _cfg.PctSpeed, _cfg.PctDriving, _cfg.PctService, _cfg.PctSchedule };
            for (int i = 0; i < 4; i++) { tracks[i].Value = vals[i]; pctLabels[i].Text = $"{vals[i]}%"; }
            _loadingCfg = true;
            if (_cmbPreset != null) _cmbPreset.SelectedItem = p;
            _loadingCfg = false;
            SaveConfig();
        }

        var bEasy = MakeBtn("Easy (25%)", 16, 326, 98, Color.FromArgb(16, 185, 129), Color.Black);
        bEasy.Click += (_, _) => SyncUiFromPreset("Easy");
        var bMid = MakeBtn("Mittel (55%)", 122, 326, 102, Color.FromArgb(14, 165, 233), Color.White);
        bMid.Click += (_, _) => SyncUiFromPreset("Mittel");
        var bHard = MakeBtn("Hard (90%)", 232, 326, 102, Color.FromArgb(185, 28, 28), Color.White);
        bHard.Click += (_, _) => SyncUiFromPreset("Hard");
        var bOk = MakeBtn("Fertig", 352, 326, 92, _amber, Color.Black);
        bOk.Click += (_, _) => dlg.Close();

        dlg.Controls.AddRange(new Control[] { bEasy, bMid, bHard, bOk });
        dlg.ShowDialog(this);
    }

    private string ActiveDepot
    {
        get
        {
            if (_lastState.DepotByLine != null)
            {
                if (!string.IsNullOrWhiteSpace(_lastState.Line) && _lastState.DepotByLine.TryGetValue(_lastState.Line, out string d) && !string.IsNullOrWhiteSpace(d))
                    return CleanStopName(d);
                var any = _lastState.DepotByLine.Values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                if (!string.IsNullOrWhiteSpace(any)) return CleanStopName(any);
            }
            return "Betriebshof";
        }
    }

    private string ActiveStop => !string.IsNullOrWhiteSpace(_lastState.NextStop) ? _lastState.NextStop
        : (!string.IsNullOrWhiteSpace(_lastState.CurStop) ? _lastState.CurStop : "Stadtmitte");

    // Echter BOS/ÖPNV-Funk: ziffernweise in Zweiergruppen, "2" -> "zwo"
    private static string SpeakWagon(string w)
    {
        if (string.IsNullOrWhiteSpace(w)) return "vier zwo, null eins";
        string DigitWord(char c) => c switch
        {
            '0' => "null",
            '1' => "eins",
            '2' => "zwo",
            '3' => "drei",
            '4' => "vier",
            '5' => "fünf",
            '6' => "sechs",
            '7' => "sieben",
            '8' => "acht",
            '9' => "neun",
            _ => c.ToString()
        };
        var digits = w.Where(char.IsDigit).ToArray();
        if (digits.Length == 4)
            return $"{DigitWord(digits[0])} {DigitWord(digits[1])}, {DigitWord(digits[2])} {DigitWord(digits[3])}";
        if (digits.Length > 0)
            return string.Join(" ", digits.Select(DigitWord));
        return w;
    }

    private string BuildTelemetryContext()
    {
        var st = _lastState;
        var lines = new List<string>();

        string endStop = CleanStopName(st.EndStop);
        string curStop = CleanStopName(st.CurStop);
        string nextStop = CleanStopName(st.NextStop);
        if (st.TourActive && !string.IsNullOrWhiteSpace(st.Line))
        {
            string destPart = !string.IsNullOrWhiteSpace(endStop) ? $" Richtung {endStop}" : "";
            string curPart = !string.IsNullOrWhiteSpace(curStop) ? $", aktueller Halt {curStop}" : "";
            string nxtPart = !string.IsNullOrWhiteSpace(nextStop) ? $", nächster Halt {nextStop}" : "";
            string depStr = st.DepotDistM >= 0 ? (st.DepotDistM <= 180 ? "auf dem Betriebshof" : (st.DepotDistM >= 1000 ? $"{(st.DepotDistM / 1000.0):0.1} Kilometer entfernt" : $"{st.DepotDistM} Meter entfernt")) : "unbekannt";
            lines.Add($"Strecke: Linie {st.Line}{destPart}{curPart}{nxtPart} (Heimat-Betriebshof {ActiveDepot}: {depStr}).");
        }
        else
        {
            lines.Add("Strecke: Freie Fahrt (derzeit keine aktive Linie).");
        }

        // Zeit & sprechfreundlicher Fahrplanstatus
        string timeStr = !string.IsNullOrWhiteSpace(st.Time) ? st.Time : DateTime.Now.ToString("HH:mm");
        string schedStr = "pünktlich";
        int? offSec = ParseOffsetSeconds(st.Offset);
        if (offSec != null)
        {
            int absMin = Math.Abs(offSec.Value) / 60;
            if (offSec.Value <= -60)
                schedStr = absMin == 1 ? "1 Minute Verspätung" : $"{absMin} Minuten Verspätung";
            else if (offSec.Value >= 60)
                schedStr = absMin == 1 ? "1 Minute vor Plan" : $"{absMin} Minuten vor Plan";
        }
        lines.Add($"Uhrzeit {timeStr} Uhr, Fahrplan: {schedStr}.");

        // Wetter
        lines.Add($"Wetter: {(st.Rain ? "Regen und nasse Fahrbahn" : "trocken")}.");

        // Fahrzeug-Telemetrie
        var vehParts = new List<string>();
        string speedPart = st.SpeedLimit > 0
            ? $"Tempo {st.SpeedKmh} km/h (erlaubt {st.SpeedLimit} km/h)"
            : $"Tempo {st.SpeedKmh} km/h";
        vehParts.Add(speedPart);
        if (st.FuelPct >= 0)
            vehParts.Add($"Energie/Tank {st.FuelPct} Prozent{(st.LowEnergy || st.FuelPct <= 20 ? " (niedrig)" : "")}");
        else if (st.LowEnergy)
            vehParts.Add("Energie/Tank im kritischen Reservebereich");
        vehParts.Add($"Fahrgäste an Bord: {st.Onboard}");
        if (st.NextStopWaiting > 0 && !string.IsNullOrWhiteSpace(nextStop))
            vehParts.Add($"wartend an {nextStop}: {st.NextStopWaiting}");
        vehParts.Add($"Warnblinker: {(st.Hazard ? "EIN" : "aus")}");
        lines.Add("Fahrzeug: " + string.Join(", ", vehParts) + ".");

        // Vorfälle in dieser Schicht (nur wenn > 0)
        var inc = new List<string>();
        if (st.Accidents > 0) inc.Add(st.Accidents == 1 ? "1 Unfall" : $"{st.Accidents} Unfälle");
        if (st.PropertyDamages > 0) inc.Add(st.PropertyDamages == 1 ? "1 Sachschaden" : $"{st.PropertyDamages} Sachschäden");
        if (st.ExtremeBrakes > 0) inc.Add(st.ExtremeBrakes == 1 ? "1 Vollbremsung" : $"{st.ExtremeBrakes} Vollbremsungen");
        if (st.Speeding > 0) inc.Add(st.Speeding == 1 ? "1 Geschwindigkeitsverstoß" : $"{st.Speeding} Geschwindigkeitsverstöße");
        if (inc.Count > 0)
            lines.Add("Vorfälle in dieser Schicht: " + string.Join(", ", inc) + ".");

        // Aktive Map-Events
        if (st.LiveEvents != null && st.LiveEvents.Count > 0)
        {
            var evDescs = st.LiveEvents
                .Where(e => !string.IsNullOrWhiteSpace(e.Type))
                .Take(3)
                .Select(e =>
                {
                    string evLabel = e.Type.ToLowerInvariant() switch
                    {
                        "feuer" or "fire" => "Feuerwehreinsatz",
                        "polizei" or "police" => "Polizeieinsatz",
                        "unfall" or "accident" => "Verkehrsunfall",
                        "baustelle" or "construction" => "Baustelle",
                        "blitzer" or "radar" => "Blitzerkontrolle",
                        "rettung" => "Rettungseinsatz",
                        "einsatz" => "Einsatzstelle",
                        _ => e.Type
                    };
                    string loc = CleanStopName(e.Stop);
                    return string.IsNullOrWhiteSpace(loc) ? evLabel : $"{evLabel} bei {loc}";
                })
                .ToList();
            if (evDescs.Count > 0)
                lines.Add("Aktive Meldungen im Netz: " + string.Join(", ", evDescs) + ".");
        }

        // Spotter / nächste 1-2 KI-Busse in der Nähe
        if (st.AiBuses != null && st.AiBuses.Count > 0)
        {
            var nearest = st.AiBuses
                .Where(b => b.DistM >= 0 && !string.IsNullOrWhiteSpace(b.Wagon) && b.Wagon != MyWagon)
                .OrderBy(b => b.DistM)
                .Take(2)
                .ToList();
            if (nearest.Count > 0)
            {
                var spotDesc = nearest.Select(b =>
                {
                    int roundedM = b.DistM < 50 ? Math.Max(10, (b.DistM / 5) * 5) : ((b.DistM + 5) / 10) * 10;
                    string lineInfo = !string.IsNullOrWhiteSpace(b.Line) ? $" (Linie {b.Line})" : "";
                    return $"Wagen {b.Wagon}{lineInfo} in rund {roundedM} Metern Entfernung";
                });
                lines.Add("Kollegen in der Nähe: " + string.Join("; ", spotDesc) + ".");
            }
        }

                        var busAlerts = new List<string>();
        if (st.StopBrakeBlockers != null && st.StopBrakeBlockers.Count > 0)
            busAlerts.Add("Haltestellenbremse blockiert (" + string.Join(", ", st.StopBrakeBlockers) + ")");
        else if (st.AutoStopBrake)
            busAlerts.Add("Haltestellenbremse aktiv");
        if (st.DoorClearance) busAlerts.Add("Türfreigabe AN");
        if (st.DoorAlarm) busAlerts.Add("Türalarm AKTIV");
        if (st.AirPressureLow) busAlerts.Add("Druckluft NIEDRIG");
        if (!st.Ignition) busAlerts.Add("Zündung AUS");
        if (st.ChargerPlugged) busAlerts.Add("Ladekabel ANGESTECKT");
        if (st.InTunnel) busAlerts.Add("Bus fährt gerade im Tunnel");
        if (st.DirtPct >= 55) busAlerts.Add($"Bus-Verschmutzung {st.DirtPct} Prozent");
        if (st.Curbstones > 0) busAlerts.Add($"{st.Curbstones} Bordstein-Kontakte");
        if (busAlerts.Count > 0)
            lines.Add("Bordsystem-Status: " + string.Join(", ", busAlerts) + ".");

        if (_netIncidentUntil > DateTime.UtcNow && !string.IsNullOrWhiteSpace(_netIncidentDesc))
            lines.Add($"Aktuelle Kollegen-Meldung im Netz: Wagen {_netIncidentWagon} ({_netIncidentLine}) bei {_netIncidentStop}: \"{_netIncidentDesc}\".");

        if (_tourTimeline.Count > 0)
            lines.Add("Bisheriger Verlauf dieser Tour: " + string.Join("; ", _tourTimeline) + ".");

        if (!string.IsNullOrWhiteSpace(_memory.LastSummary) || _memory.Notes.Count > 0)
        {
            var memParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(_memory.LastSummary))
                memParts.Add("Letzte Schicht (" + _memory.TotalTours + " Touren): " + _memory.LastSummary);
            if (_memory.Notes.Count > 0)
                memParts.Add("Gemerkte Fakten: " + string.Join("; ", _memory.Notes.TakeLast(3)));
            lines.Add("Langzeit-Gedächtnis (nur nutzen, wenn es passt): " + string.Join(" | ", memParts));
        }

        return string.Join("\n", lines);
    }

    private DateTime GetEffectiveDate()
    {
        if (!string.IsNullOrWhiteSpace(_lastState.Date))
        {
            var m = Regex.Match(_lastState.Date.Trim(), @"(\d{1,2})\.(\d{1,2})\.(?:(\d{2,4}))?");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int d) && int.TryParse(m.Groups[2].Value, out int mo))
            {
                int y = DateTime.Now.Year;
                if (m.Groups[3].Success && int.TryParse(m.Groups[3].Value, out int py))
                    y = py < 100 ? 2000 + py : py;
                try { return new DateTime(y, mo, d); } catch { }
            }
        }
        return DateTime.Now;
    }

    private string GetHolidayAnnouncement(string sw)
    {
        DateTime dt = GetEffectiveDate();
        int d = dt.Day, m = dt.Month;

        if (m == 1 && d == 1)
            return $"Frohes neues Jahr, Wagen {sw}! Nach der Silvesternacht bitte besonders auf müde Nachtschwärmer und Glasreste achten. Guten Start auf Linie {MyLine}, Ende.";
        if (m == 2 && d == 14)
            return $"Schönen Valentinstag, Wagen {sw}! Heute sind viele Pärchen auf der {MyLine} unterwegs, also bitte extra sanft anfahren. Ende.";
        if (m == 4 && d == 1)
            return $"Achtung Wagen {sw}, ab sofort gilt auf der Linie {MyLine} Rückwärts-Fahrpflicht! Spaß beiseite, April April – ruhige Schicht, Ende.";
        if (m == 5 && d == 1)
            return $"Schönen Ersten Mai, Wagen {sw}! Heute gilt Feiertags-Fahrplan. Danke, dass du den Betrieb am Laufen hältst, gute Fahrt. Ende.";
        if (m == 10 && d == 3)
            return $"Schönen Feiertag zum Tag der Deutschen Einheit, Wagen {sw}! Wir wünschen eine entspannte Schicht auf der {MyLine}. Ende.";
        if (m == 10 && d == 31)
            return $"Happy Halloween, Wagen {sw}! Nicht erschrecken, wenn heute Zombies oder Geister einsteigen – Hauptsache, sie haben ein gültiges Ticket! Ende.";
        if (m == 12 && d == 6)
            return $"Schönen Nikolaustag, Wagen {sw}! Im Aufenthaltsraum stehen heute Schoko-Nikoläuse für alle Fahrer bereit. Gute Fahrt, Ende.";
        if (m == 12 && (d == 24 || d == 25 || d == 26))
            return $"Frohe Weihnachten, Wagen {sw}! Ein großes Dankeschön für deinen Einsatz an den Feiertagen. Besinnliche und ruhige Schicht auf der {MyLine}, Ende.";
        if (m == 12 && d == 31)
            return $"Guten Rutsch ins neue Jahr, Wagen {sw}! Bitte wegen möglicher Böller und Feuerwerk heute besonders aufmerksam fahren. Komm gut durch die Schicht, Ende.";
        if (dt.DayOfWeek == DayOfWeek.Friday && d == 13)
            return $"Achtung Wagen {sw}, heute ist Freitag der Dreizehnte! Keine schwarzen Katzen überfahren und immer eine Handbreit Luft zum Bordstein lassen. Ende.";
        return null;
    }

    private string GetTimeGreeting()
    {
        int hour = DateTime.Now.Hour;
        var m = Regex.Match(_lastState.Time ?? "", @"^(\d{1,2}):\d{2}");
        if (m.Success && int.TryParse(m.Groups[1].Value, out int h)) hour = h;

        if (hour >= 4 && hour < 11) return "Guten Morgen";
        if (hour >= 11 && hour < 17) return "Guten Tag";
        if (hour >= 17 && hour < 22) return "Guten Abend";
        return "Ruhige Nachtschicht";
    }

    private void TriggerDispatchSample()
    {
        string txt = Pick(
            $"Leitstelle {MapTitle} an Wagen {MyWagon}. Funkprobe auf Linie {MyLine} Richtung {ActiveStop} klar und deutlich verstanden. Gute Fahrt, kommen.",
            $"Hier Leitstelle {MapTitle}, Wagen {MyWagon} kommt sauber rein. Linie {MyLine} ist im System aktiv. Weiterhin gute Fahrt, Ende."
        );
        SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}", txt,
            $"Funkprobe des Fahrers bestätigen – er kommt klar und deutlich rein auf Linie {MyLine}.",
            FunkVoiceRole.Leitstelle, _amber, 1.02, isPriority: true);
    }

    // 100% zufällige, tages- & tageszeitabhängige Leitstellen-Laune (wie echte Disponenten!)
    private DispatcherMood GetCurrentMood()
    {
        if (DateTime.UtcNow >= _nextMoodShift)
        {
            _nextMoodShift = DateTime.UtcNow.AddMinutes(Random.Shared.Next(4, 11));
            DateTime dt = GetEffectiveDate();
            int hour = DateTime.Now.Hour;
            var m = Regex.Match(_lastState.Time ?? "", @"^(\d{1,2}):\d{2}");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int h)) hour = h;

            bool isWeekend = dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            bool isMondayMorning = dt.DayOfWeek == DayOfWeek.Monday && hour >= 6 && hour <= 11;
            bool isRushHour = !isWeekend && ((hour >= 7 && hour <= 9) || (hour >= 16 && hour <= 18));

            int baseStress = isWeekend ? Random.Shared.Next(5, 45)
                : isMondayMorning ? Random.Shared.Next(38, 88)
                : isRushHour ? Random.Shared.Next(30, 82)
                : Random.Shared.Next(10, 75);
            _stressScore = Math.Clamp((_stressScore + baseStress) / 2, 0, 100);
        }

        // Leichte natürliche Schwankung pro Funkspruch
        int presetBias = _cfg.Preset == "Easy" ? -22 : (_cfg.Preset == "Hard" ? 20 : 0);
        int eff = Math.Clamp(_stressScore + presetBias + Random.Shared.Next(-12, 13), 0, 100);
        return eff >= 68 ? DispatcherMood.Gereizt : (eff >= 38 ? DispatcherMood.Gestresst : DispatcherMood.Entspannt);
    }

    private void AdjustStress(int delta) => _stressScore = Math.Clamp(_stressScore + delta, 0, 100);

    private void TriggerDriverAck()
    {
        SpeakButtonLiveOrFallback(
            "Der Fahrer quittiert kurz und kollegial den letzten Funkspruch der Leitstelle.",
            FunkPhrases.DriverAck(MapTitle, MyWagon), "", _green, _amber, includeLeitstelleReply: false);
    }

    private void TriggerDriverReportStau()
    {
        string stop = ActiveStop;
        string drv = Pick(
            $"Wagen {MyWagon} an Leitstelle. Stehe auf der {MyLine} vor {stop} im dichten Rückstau, es geht gerade kaum voran. Kommen.",
            $"Leitstelle für Wagen {MyWagon}. Melde Verkehrsstau kurz vor {stop}, rechne mit einigen Minuten Verspätung. Kommen."
        );
        string ls = Pick(
            $"Leitstelle {MapTitle} verstanden, Wagen {MyWagon}. Stau vor {stop} ist im System vermerkt, wir informieren die Folgekurse. Ruhig bleiben, Ende.",
            $"Verstanden Wagen {MyWagon}, danke für die Meldung. Kein Stress, fahr sicher durch. Leitstelle Ende."
        );
        SpeakButtonLiveOrFallback($"Der Fahrer meldet dichten Stau vor {stop} mit möglicher Verspätung.", drv, ls, _green, _amber, true, stop);
    }

    private void TriggerDriverReportIssue()
    {
        string stop = !string.IsNullOrWhiteSpace(_lastState.CurStop) ? _lastState.CurStop : ActiveStop;
        string drv = Pick(
            $"Wagen {MyWagon} an Leitstelle. Habe eine Störung im Bereich {stop} und stehe mit Warnblinker, bitte Unterstützung schicken. Kommen.",
            $"Dringend, Wagen {MyWagon} auf Linie {MyLine} bei {stop}. Bitte Werkstattwagen oder Einsatzleitung informieren, kommen."
        );
        string ls = Pick(
            $"Leitstelle {MapTitle} hat verstanden, Wagen {MyWagon}. Bleib vor Ort abgesichert stehen, wir schicken sofort den Servicewagen Richtung {stop}. Kommen.",
            $"Verstanden Wagen {MyWagon}, Warnblinker anlassen und Fahrgäste beruhigen. Einsatzwagen ist unterwegs nach {stop}. Ende."
        );
        SpeakButtonLiveOrFallback($"Dringende Störung / Hilfe-Meldung des Fahrers bei {stop}, steht mit Warnblinker und braucht Werkstatt- oder Einsatzwagen.", drv, ls, _red, _amber, true, stop);
    }

    private void TriggerDriverBreak()
    {
        _driverPauseUntilUtc = DateTime.UtcNow.AddMinutes(10); _pauseEndIngameMins = -1; _pauseDriveTicks = 0;
        string stop = !string.IsNullOrWhiteSpace(_lastState.CurStop) ? _lastState.CurStop : ActiveStop;
        string drv = Pick(
            $"Wagen {MyWagon} an Leitstelle. Stehe jetzt an {stop} und gehe kurz in die Wendezeit. Kommen.",
            $"Hier Wagen {MyWagon}, melde mich an {stop} kurz in die Pause ab. Kommen."
        );
        string ls = Pick(
            $"Leitstelle {MapTitle} verstanden, Wagen {MyWagon}. Angenehme Pause und bis zur nächsten Abfahrt. Ende.",
            $"Alles klar Wagen {MyWagon}, erhol dich kurz. Leitstelle Ende."
        );
        SpeakButtonLiveOrFallback($"Der Fahrer meldet sich an {stop} kurz in die Pause / Wendezeit ab.", drv, ls, _green, _amber, true, stop);
    }

    // Feste Stimme & Tonhöhe pro Wagennummer über RadioAudioEngine.GetOrAssignWagonVoice (4 Stunden konstant!)
    private (FunkVoiceRole role, int seed, double rate) GetDriverForWagon(string wagon)
    {
        var assign = _audio.GetOrAssignWagonVoice(wagon);
        if (assign != null)
            return (assign.Role, 0, assign.RateFactor);
        return (FunkVoiceRole.FahrerMann, 0, 1.0);
    }

    private WagonShiftInfo GetOrCreateShift(string wagon)
    {
        string key = RadioAudioEngine.NormalizeWagonId(wagon);
        if (string.IsNullOrEmpty(key)) key = "4200";
        var now = DateTime.UtcNow;
        if (!_wagonShifts.TryGetValue(key, out var info) || (now - info.AssignedAt) >= TimeSpan.FromHours(4))
        {
            info = new WagonShiftInfo
            {
                Line = PickRealPlanLine(),
                AssignedAt = now
            };
            _wagonShifts[key] = info;
        }
        else if (string.IsNullOrWhiteSpace(info.Line))
        {
            info.Line = PickRealPlanLine();
        }
        return info;
    }

    private bool IsWagonAvailableForChatter(string wagon, bool relaxCooldown = false)
    {
        string key = RadioAudioEngine.NormalizeWagonId(wagon);
        if (string.IsNullOrEmpty(key) || key.Equals(RadioAudioEngine.NormalizeWagonId(MyWagon), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!_wagonShifts.TryGetValue(key, out var info))
            return true;
        var now = DateTime.UtcNow;
        if (now < info.BlockedUntil)
            return false;
        if (!relaxCooldown && (now - info.LastRadioAt).TotalMinutes < 5.0)
            return false;
        return true;
    }

    private void RegisterWagonRadio(string wagon, string combinedText)
    {
        if (string.IsNullOrWhiteSpace(wagon)) return;
        var info = GetOrCreateShift(wagon);
        var now = DateTime.UtcNow;
        info.LastRadioAt = now;

        if (!string.IsNullOrWhiteSpace(combinedText))
        {
            string low = combinedText.ToLowerInvariant();
            if (low.Contains("rettungswagen") || low.Contains("rtw") || low.Contains("sanitäter") ||
                low.Contains("sicherheitsdienst") || low.Contains("tauschbus") || low.Contains("tauschwagen") ||
                low.Contains("werkstattwagen") || low.Contains("servicewagen") ||
                low.Contains("einrücken") || low.Contains("einrückt") || low.Contains("rücke ") ||
                low.Contains("pause") || low.Contains("wendezeit") || low.Contains("vorzeitig zu wenden"))
            {
                info.BlockedUntil = now.AddMinutes(Random.Shared.Next(20, 31));
            }
        }
    }

    private string PickStopForLine(string line, bool allowPlayerVicinity = false)
    {
        string cur = CleanStopName(_lastState.CurStop);
        string nxt = CleanStopName(_lastState.NextStop);
        bool IsAllowed(string s) =>
            !string.IsNullOrWhiteSpace(s) && !s.Contains("abstellplatz", StringComparison.OrdinalIgnoreCase) && !s.Contains("pausenplatz", StringComparison.OrdinalIgnoreCase) && !s.Contains("betriebshaltestelle", StringComparison.OrdinalIgnoreCase) && !s.Contains("depot", StringComparison.OrdinalIgnoreCase) &&
            (allowPlayerVicinity || (!s.Equals(cur, StringComparison.OrdinalIgnoreCase) && !s.Equals(nxt, StringComparison.OrdinalIgnoreCase)));

        // Falls es die eigene Linie ist -> echte RouteStops dieser Linie nutzen!
        if (!string.IsNullOrWhiteSpace(line) && line.Equals(MyLine, StringComparison.OrdinalIgnoreCase) &&
            _lastState.RouteStops != null && _lastState.RouteStops.Count > 2)
        {
            var rCands = _lastState.RouteStops.Select(CleanStopName).Where(IsAllowed).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (rCands.Count > 0) return rCands[Random.Shared.Next(rCands.Count)];
        }

        // Fester Haltestellen-Korridor pro Linie (damit Busse einer Linie nicht wild über die ganze Map springen!)
                if (!string.IsNullOrWhiteSpace(line) && _lastState.LineStops != null && _lastState.LineStops.Count > 0)
        {
            foreach (var kv in _lastState.LineStops)
            {
                if (kv.Key.Equals(line.Trim(), StringComparison.OrdinalIgnoreCase) && kv.Value != null && kv.Value.Count > 0)
                {
                    var realCands = kv.Value.Select(CleanStopName).Where(IsAllowed).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    if (realCands.Count > 0) return realCands[Random.Shared.Next(realCands.Count)];
                }
            }
        }

        int curMapStopsCnt = _lastState.MapStops?.Count ?? 0;
        if (curMapStopsCnt >= _lineStopPoolMapCount + 12)
        {
            _lineStopPools.Clear();
            _lineStopPoolMapCount = curMapStopsCnt;
        }
        string lKey = string.IsNullOrWhiteSpace(line) ? "DEFAULT" : line.Trim().ToUpperInvariant();
        if (!_lineStopPools.TryGetValue(lKey, out var pool) || pool.Count == 0)
        {
            var allStops = (_lastState.MapStops ?? new List<string>())
                .Select(CleanStopName)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (allStops.Count > 0)
            {
                int h = 19;
                foreach (char c in lKey) h = (h * 31) + c;
                int poolSize = Math.Min(allStops.Count, Math.Max(6, Math.Min(12, allStops.Count / 3 + 4)));
                int start = Math.Abs(h) % allStops.Count;
                pool = new List<string>(poolSize);
                for (int i = 0; i < poolSize; i++)
                    pool.Add(allStops[(start + i) % allStops.Count]);
                _lineStopPools[lKey] = pool;
            }
        }

        if (pool != null && pool.Count > 0)
        {
            var allowed = pool.Where(IsAllowed).ToList();
            if (allowed.Count > 0) return allowed[Random.Shared.Next(allowed.Count)];
        }

        return PickRandomMapStop();
    }

    private bool TryTriggerHolidayChatter()
    {
        DateTime dt = GetEffectiveDate();
        int d = dt.Day, m = dt.Month;
        string stop = PickRandomMapStop();
        string aiWagon = PickRealAiWagon();
        string sw = aiWagon;
        var (role, seed, _) = GetDriverForWagon(aiWagon);

        // Weihnachten (24.-26.12.)
        if (m == 12 && d is 24 or 25 or 26)
        {
            switch (Random.Shared.Next(3))
            {
                case 0:
                    Speak($"WAGEN {aiWagon}", $"Wagen {sw} an Leitstelle. An der Haltestelle {stop} ist gerade tatsächlich jemand im kompletten Weihnachtsmann-Kostüm mit riesigem Sack eingestiegen – aber brav mit gültigem Ticket! Kommen.", role, _cyan, 1.0, seed);
                    Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Haha, verstanden Wagen {sw}! Solange der Weihnachtsmann einen Fahrschein hat, darf er natürlich mit. Frohes Fest, Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
                    return true;
                case 1:
                    Speak($"WAGEN {aiWagon}", $"Hier Wagen {sw} an alle Kollegen und die Leitstelle: Ich wünsche euch allen frohe Weihnachten und eine ganz ruhige Feiertags-Schicht! Kommen.", role, _cyan, 1.0, seed);
                    Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Danke dir Wagen {sw}, das wünschen wir dir auch! Gute und besinnliche Fahrt, Ende.", FunkVoiceRole.Leitstelle, _green, 1.0);
                    return true;
                default:
                    Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Weihnachts-Info der Leitstelle {MapTitle} an alle Wagen: Im Aufenthaltsraum auf dem Betriebshof warten heute heißer Kinderpunsch, Lebkuchen und Spekulatius auf euch! Ende.", FunkVoiceRole.Leitstelle, _green, 1.0);
                    return true;
            }
        }
        // Silvester (31.12.)
        if (m == 12 && d == 31)
        {
            if (Random.Shared.Next(100) < _cfg.PctSpeed)
            {
                Speak($"WAGEN {aiWagon}", $"Wagen {sw} an Leitstelle. Im Bereich {stop} werden schon fleißig Böller gezündet, bitte die anderen Kollegen vorwarnen! Kommen.", role, _cyan, 1.0, seed);
                Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Danke Wagen {sw}, Warnung für {stop} geht raus. Bitte alle besonders vorsichtig fahren! Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            }
            else
            {
                Speak($"WAGEN {aiWagon}", $"Hier Wagen {sw}. Mein Bus ist voll mit gut gelaunten Silvester-Gästen Richtung {stop}, dauert beim Aussteigen heute eine Minute länger. Kommen.", role, _cyan, 1.0, seed);
                Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Verstanden Wagen {sw}, Hauptsache alle kommen sicher zur Feier. Guten Rutsch, Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            }
            return true;
        }
        // Neujahr (01.01.)
        if (m == 1 && d == 1)
        {
            Speak($"WAGEN {aiWagon}", $"Wagen {sw} an Zentrale. An der Haltestelle {stop} liegen noch reichlich Feuerwerks-Reste und Glasscherben auf der Fahrbahn, ich fahre vorsichtig drum herum. Kommen.", role, _cyan, 1.0, seed);
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Danke für die Meldung, Wagen {sw}. Stadtreinigung ist schon unterwegs, frohes neues Jahr! Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            return true;
        }
        // Halloween (31.10.)
        if (m == 10 && d == 31)
        {
            if (Random.Shared.Next(100) < _cfg.PctSpeed)
            {
                Speak($"WAGEN {aiWagon}", $"Wagen {sw} an Leitstelle. An {stop} sind gerade vier Zombies und ein Vampir eingestiegen – alle brav mit Fahrschein! Kommen.", role, _cyan, 1.0, seed);
                Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Verstanden Wagen {sw}, solange niemand die Fahrgäste beißt, ist alles im grünen Bereich. Happy Halloween, Ende!", FunkVoiceRole.Leitstelle, _amber, 1.0);
            }
            else
            {
                Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Achtung an alle Wagen: Heute sind wegen Halloween viele verkleidete Kinder im Dunkeln unterwegs. Bitte an allen Haltestellen extra aufmerksam anfahren! Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            }
            return true;
        }
        // 1. April
        if (m == 4 && d == 1)
        {
            Speak($"WAGEN {aiWagon}", $"Dringend, Wagen {sw} an Leitstelle! An der Haltestelle {stop} steht gerade ein ausgebüxtes Känguru auf der Busspur! … Kleiner Scherz, April April! Kommen.", role, _cyan, 1.02, seed);
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Haha, guter Versuch Wagen {sw}! Und jetzt wieder schön auf die Straße gucken, Ende!", FunkVoiceRole.Leitstelle, _amber, 1.0);
            return true;
        }
        // Nikolaus (06.12.)
        if (m == 12 && d == 6)
        {
            Speak($"WAGEN {aiWagon}", $"Wagen {sw} an Leitstelle. An {stop} verteilt gerade ein Nikolaus Schokolade an die Wartenden, deswegen leichte Verzögerung beim Einsteigen. Kommen.", role, _cyan, 1.0, seed);
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Verstanden Wagen {sw}, hoffentlich fällt für dich auch ein Schoko-Nikolaus ab! Gute Fahrt, Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            return true;
        }
        // Valentinstag (14.02.)
        if (m == 2 && d == 14)
        {
            Speak($"WAGEN {aiWagon}", $"Hier Wagen {sw}. Mein halber Bus besteht heute aus riesigen Blumensträußen, man sieht im Rückspiegel vor lauter Rosen fast nichts mehr! Kommen.", role, _cyan, 1.0, seed);
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Typisch Valentinstag, Wagen {sw}! Einfach ruhig und sanft fahren, damit die Blumen heil ankommen. Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            return true;
        }
        // Freitag der 13.
        if (dt.DayOfWeek == DayOfWeek.Friday && d == 13)
        {
            Speak($"WAGEN {aiWagon}", $"Wagen {sw} an Leitstelle. Erst läuft mir eine schwarze Katze vor den Bus, jetzt hängt die Ampel an {stop} – typisch Freitag der Dreizehnte! Kommen.", role, _cyan, 1.0, seed);
            Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", $"Nicht abergläubisch werden, Wagen {sw}! Du bringst das Ding sicher nach Hause. Ende.", FunkVoiceRole.Leitstelle, _amber, 1.0);
            return true;
        }
        return false;
    }

    private HashSet<string> GetNearbyVisibleWagons()
    {
        var near = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MyWagon };
        if (_lastState.AiBuses != null)
        {
            foreach (var b in _lastState.AiBuses)
            {
                if (!string.IsNullOrWhiteSpace(b.Wagon) && b.DistM >= 0 && b.DistM < 450)
                    near.Add(b.Wagon);
            }
        }
        return near;
    }

    private string PickRealAiWagon(string alsoExclude = "")
    {
        var excluded = GetNearbyVisibleWagons();
        if (!string.IsNullOrWhiteSpace(alsoExclude)) excluded.Add(alsoExclude);
        // 1. Bevorzugt echte Wagennummern aus der geladenen Flotte (ohne eigenen Bus & ohne direkt sichtbare Busse < 450m!)
        if (_lastState.FleetWagons != null && _lastState.FleetWagons.Count > 0)
        {
            var others = _lastState.FleetWagons.Where(w => !string.IsNullOrWhiteSpace(w) && !excluded.Contains(w)).ToList();
            if (others.Count > 0) return others[Random.Shared.Next(others.Count)];
        }
        // 2. Sonst weit entfernte geladene KI-Busse aus der Spielwelt
        if (_lastState.AiBuses != null && _lastState.AiBuses.Count > 0)
        {
            var others = _lastState.AiBuses.Where(b => !string.IsNullOrWhiteSpace(b.Wagon) && !excluded.Contains(b.Wagon)).ToList();
            if (others.Count > 0) return others[Random.Shared.Next(others.Count)].Wagon;
        }
        string fb;
        do { fb = Random.Shared.Next(1200, 8800).ToString(); } while (excluded.Contains(fb));
        return fb;
    }

    private string PickRealPlanLine(string preferred = "")
    {
        if (!string.IsNullOrWhiteSpace(preferred)) return preferred;
        if (_lastState.PlanLines != null && _lastState.PlanLines.Count > 0)
            return _lastState.PlanLines[Random.Shared.Next(_lastState.PlanLines.Count)];
        return MyLine;
    }

    private static string BuildEscalationHint(string what, int count) => count switch
    {
        <= 1 => $"Es ist heute das 1. Mal ({what}) – reagiere noch ruhig, sachlich und kollegial.",
        2 => $"Es ist schon das 2. Mal auf dieser Tour ({what}) – reagiere spürbar genervt und sag ihm, er soll sich zusammenreißen.",
        3 => $"Es ist bereits das 3. Mal ({what}) – werde deutlich strenger und kündige eine Meldung an den Betriebsleiter an.",
        4 => $"Schon das 4. Mal ({what}) – werde richtig sauer und sag direkt, dass die Werkstattkosten bzw. der Strafzettel bald auf seine eigene Kappe gehen!",
        5 => $"Schon Nummer 5 ({what}) – sei fassungslos, frag ob er den Bus heute komplett zerlegen will und bestell ihn nach der Schicht zum Chef!",
        6 or 7 => $"Bereits {count} Vorfälle ({what}) – sei bitter-genervt: Die Werkstatt macht wegen ihm heute Überstunden und er zahlt den Schaden bald selbst!",
        8 or 9 => $"Unglaublich, schon {count} Mal ({what}) – komplett am Ende: Sag ihm, die Versicherung hat gerade angerufen und will ihn persönlich sprechen!",
        10 or 11 or 12 => $"Schon {count} Vorfälle ({what}) – tiefer Sarkasmus: Gratulier ihm ironisch und frag, ob du ihm lieber ein Fahrrad oder ein Tretauto rausschicken sollst!",
        13 or 14 or 15 => $"Bereits {count} Mal ({what}) – völlig verzweifelt: Sag ihm, der Abschleppwagen fährt ihm ab jetzt einfach dauerhaft hinterher!",
        16 or 17 or 18 => $"Schon Nummer {count} ({what}) – Galgenhumor: Sag ihm, du hast ein Spendenkonto für die Bus-Flotte eröffnet und er zahlt jeden Cent aus eigener Tasche!",
        19 => $"SCHON 19 VORFÄLLE ({what}) – kurz vor dem Nervenzusammenbruch: Warn ihn, noch ein einziger Kratzer und du nimmst ihm persönlich den Schlüssel weg!",
        _ => $"ABSOLUTE ESKALATION – NUMMER {count} ({what})!! Neuer negativer Betriebsrekord! Sag ihm völlig fassungslos, die Werkstatt weint schon und sein Monatsgehalt ist offiziell futsch!"
    };

    private static string BuildSpeedEscalationHint(int count, bool isFlash)
    {
        string kind = isFlash ? "Blitzer" : "Zu schnell gefahren";
        return count switch
        {
            <= 1 => $"1. Verstoß ({kind}): Ermahne ihn ruhig und sachlich, das Tempo einzuhalten.",
            2 => $"WICHTIG – SCHON DER 2. VERSTOSS ({kind}) auf dieser Tour! Nenne ausdrücklich das 'zweite Mal' und sag spürbar genervt, er soll jetzt endlich vom Gas gehen!",
            3 => $"WICHTIG – SCHON DAS 3. MAL ({kind})! Sag ihm ausdrücklich, dass es das dritte Mal ist und er den Strafzettel diesmal selbst zahlt!",
            4 => $"WICHTIG – SCHON DAS 4. MAL ({kind})! Werde richtig sauer und erinner ihn ausdrücklich an die Punkte in Flensburg!",
            5 => $"WICHTIG – NUMMER 5 ({kind})! Bestell ihn ausdrücklich nach der Schicht zum Betriebsleiter wegen seiner Raserei!",
            6 or 7 => $"WICHTIG – BEREITS {count} MAL ({kind})! Sag bitter-ironisch, die Polizei legt bald ein eigenes Fotoalbum für ihn an und er zahlt jedes Bußgeld selbst!",
            8 or 9 => $"WICHTIG – SCHON {count} MAL ({kind})! Warn ihn ernsthaft, dass sein Bus-Führerschein jetzt in akuter Gefahr ist!",
            10 or 11 or 12 => $"WICHTIG – BEREITS {count} MAL ({kind})! Frag ihn sarkastisch, ob er heute ein Formel-1-Rennen fährt oder einen Linienbus steuert!",
            13 or 14 or 15 => $"WICHTIG – SCHON {count} MAL ({kind})! Sag verzweifelt, das Ordnungsamt bedankt sich herzlich für seine großzügige Spende!",
            16 or 17 or 18 => $"WICHTIG – NUMMER {count} ({kind})! Sag mit Galgenhumor, in Flensburg gibt es bald keinen Platz mehr auf seinem Punktekonto!",
            19 => $"WICHTIG – SCHON 19 MAL ({kind})! Warn ihn kurz vor dem Kollaps: Noch ein einziger Verstoß und sein Führerschein ist offiziell weg!",
            _ => $"WICHTIG – BLITZER-WELTREKORD NUMMER {count} ({kind})!! Sag völlig fassungslos, sein ganzes Monatsgehalt geht direkt an die Bußgeldstelle und er kann ab morgen zu Fuß gehen!"
        };
    }

    private void TriggerAiChatter()
    {
        bool liveLlm = _cfg.UseLocalLlm && _llm.IsReady;
        string holidayName = GetHolidayName();
        string customAiTopic = null;

        // An Feiertagen / Spezialtagen: 28% Chance auf Feiertags-Funksprüche (nur wenn Smalltalk & Easter Eggs an!)
        if (_cfg.FunMode && !string.IsNullOrEmpty(holidayName) && Random.Shared.Next(100) < 12)
        {
            if (liveLlm)
                customAiTopic = $"Feiertags-Funkspruch passend zu {holidayName} (locker, originell, kollegial)";
            else if (TryTriggerHolidayChatter())
                return;
        }

        // 10% Chance: Seltene lustige Easter-Egg-Funksprüche (nur wenn Smalltalk & Easter Eggs an!)
        int effMonth = GetEffectiveDate().Month;
        bool isWinterNow = effMonth is 11 or 12 or 1 or 2;
        if (customAiTopic == null && _cfg.FunMode && Random.Shared.Next(100) < 10)
        {
            if (liveLlm)
            {
                customAiTopic = isWinterNow
                    ? "Lustiges, kurioses winterliches ÖPNV-Alltags-Easter-Egg (z. B. kurioses Fundstück, Fahrgast mit Holzschlitten oder heißer Kaffee-Scherz – KEINE Tiere auf der Straße, es ist Winter!)"
                    : "Lustiges, kurioses ÖPNV-Alltags-Easter-Egg (z. B. kurioses Fundstück, lustiger Fahrgast, Entenfamilie auf der Busspur oder Kaffee-Scherz – frei erfinden!)";
            }
            else
            {
                string eeStop = PickRandomMapStop();
                string eeWagon = PickRealAiWagon();
                int eeSeed = int.TryParse(eeWagon, out int ewn) ? ewn : 4242;
                int eeHour = DateTime.Now.Hour;
                var ehm = Regex.Match(_lastState.Time ?? "", @"^(\d{1,2}):\d{2}");
                if (ehm.Success && int.TryParse(ehm.Groups[1].Value, out int eh)) eeHour = eh;
                var (sp1, txt1, role1, sp2, txt2) = FunkPhrases.RareEasterEgg(MapTitle, eeWagon, eeStop, eeHour);
                Speak(sp1, txt1, role1, role1 == FunkVoiceRole.Leitstelle ? _green : _cyan, 1.0, eeSeed);
                if (!string.IsNullOrEmpty(sp2) && !string.IsNullOrEmpty(txt2))
                    Speak(sp2, txt2, FunkVoiceRole.Leitstelle, _amber, 1.0);
                return;
            }
        }

        // ~3% Chance + mind. 25 Min Cooldown: Echte Leitstellen-Durchsage (Fahrscheinkontrolleure auf deiner Route)
        if (customAiTopic == null && _lastState.TourActive && _lastState.RouteStops != null && _lastState.RouteStops.Count >= 2
            && (DateTime.UtcNow - _lastInspectorCall).TotalMinutes >= 25 && Random.Shared.Next(30) == 0)
        {
            _lastInspectorCall = DateTime.UtcNow;
            string ctrlStop = _lastState.RouteStops[Random.Shared.Next(1, Math.Min(5, _lastState.RouteStops.Count))];
            string msg = Pick(
                $"Leitstelle {MapTitle} an Wagen {MyWagon}. Kurze Info für Linie {MyLine}: An der Haltestelle {ctrlStop} steigen gleich unsere Fahrscheinkontrolleure zu. Ende.",
                $"Allgemeine Info der Leitstelle {MapTitle} für Linie {MyLine}: Prüfdienst steigt voraussichtlich ab {ctrlStop} ein. Gute Weiterfahrt, Ende."
            );
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}", msg,
                $"Kurze Info an den Fahrer: An der Haltestelle {ctrlStop} steigen gleich Fahrscheinkontrolleure / Prüfdienst in seinen Bus zu.",
                FunkVoiceRole.Leitstelle, _amber, 1.0, stopOverride: ctrlStop);
            return;
        }

        string aiWagon = null;
        string aiLine = null;
        string aiStop = null;
        int aiDistM = -1;

        // 1. Bevorzugt echte, freie 3D-KI-Busse (50–1200 m)
        var realBuses = (_lastState.AiBuses ?? new List<AiBusInfo>())
            .Where(b => (b.DistM < 0 || b.DistM >= 50) && !string.IsNullOrWhiteSpace(b.Wagon) && IsWagonAvailableForChatter(b.Wagon))
            .GroupBy(b => RadioAudioEngine.NormalizeWagonId(b.Wagon)).Select(g => g.First())
            .ToList();

        // Netz-Ereignis NUR ehrlich aufgreifen: entweder ein ECHTER 3D-KI-Bus vor Ort, oder Leitstellen-Kamera an großem Knoten/Endstelle!
        bool isNetFollowup = false;
        AiBusInfo netFollowupBus = null;
        if (customAiTopic == null && _netIncidentUntil > DateTime.UtcNow && !_netIncidentFollowupDone &&
            !string.IsNullOrWhiteSpace(_netIncidentStop) &&
            (DateTime.UtcNow - (_netIncidentUntil - TimeSpan.FromMinutes(14))).TotalSeconds >= 85)
        {
            netFollowupBus = realBuses.FirstOrDefault(b =>
                !b.Wagon.Equals(_netIncidentWagon, StringComparison.OrdinalIgnoreCase) &&
                CleanStopName(b.CurStop).Equals(_netIncidentStop, StringComparison.OrdinalIgnoreCase));

            if (netFollowupBus != null)
            {
                _netIncidentFollowupDone = true;
                isNetFollowup = true;
                bool moving = netFollowupBus.SpeedKmh > 6;
                customAiTopic = moving
                    ? $"meldet der Leitstelle als kurzes Lage-Update (KEINE Frage!), dass er gerade selbst bei {_netIncidentStop} durchfährt und sich das vorherige Problem von Wagen {_netIncidentWagon} jetzt langsam auflöst"
                    : $"meldet der Leitstelle als kurzes Lage-Update (KEINE Frage!), dass er gerade selbst bei {_netIncidentStop} steht und es wegen der vorherigen Meldung von Wagen {_netIncidentWagon} leider immer noch ziemlich eng ist";
            }
            else if (Random.Shared.Next(100) < 35)
            {
                string incLow = _netIncidentStop.ToLowerInvariant();
                bool isBigHub = incLow.Contains("bahnhof") || incLow.Contains("hbf") || incLow.Contains("zob") ||
                                incLow.Contains("zentrum") || incLow.Contains("rathaus") || incLow.Contains("markt") ||
                                incLow.Contains("platz") || incLow.Contains("post") ||
                                (!string.IsNullOrWhiteSpace(_lastState.EndStop) && CleanStopName(_lastState.EndStop).Equals(_netIncidentStop, StringComparison.OrdinalIgnoreCase));
                if (isBigHub)
                {
                    _netIncidentFollowupDone = true;
                    bool cleared = Random.Shared.Next(100) < 60;
                    string fbCam = cleared
                        ? $"Kurze Info an alle Wagen: Ich sehe gerade auf unseren Kameras an {_netIncidentStop}, dass sich der Rückstau von vorhin langsam wieder auflöst. Gute Fahrt, Ende."
                        : $"Kurze Info an alle Wagen: Auf den Kameras an {_netIncidentStop} steht der Verkehr leider immer noch ziemlich dicht – stellt euch dort weiter auf leichten Verzug ein, Ende.";
                    string camSit = cleared
                        ? $"Du schaust in der Leitstelle auf die Verkehrskameras am großen Knotenpunkt {_netIncidentStop} und gibst eine kurze Entwarnung an alle Fahrer: Das vorherige Problem von Wagen {_netIncidentWagon} löst sich langsam wieder auf."
                        : $"Du schaust in der Leitstelle auf die Verkehrskameras am großen Knotenpunkt {_netIncidentStop} und warnst kurz alle Fahrer: Dort staut es sich nach der Meldung von Wagen {_netIncidentWagon} leider immer noch.";
                    LogLine("AUSLÖSER", $"Kamera-Check Leitstelle an {_netIncidentStop}", _muted);
                    FunkDebugLog.Write("TRIGGER", $"NetIncidentCamCheck stop={_netIncidentStop} cleared={cleared}");
                    SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()} (AN ALLE)", fbCam, camSit,
                        FunkVoiceRole.Leitstelle, _cyan, 1.0, stopOverride: _netIncidentStop, isBroadcast: true);
                    return;
                }
            }
        }

        if (realBuses.Count > 0)
        {
            var near = realBuses.Where(b => b.DistM <= 600).ToList();
            var ai = netFollowupBus ?? (near.Count > 0 ? near[Random.Shared.Next(near.Count)] : realBuses[Random.Shared.Next(realBuses.Count)]);
            aiWagon = ai.Wagon;
            aiDistM = ai.DistM;
            var shift = GetOrCreateShift(aiWagon);
            if (!string.IsNullOrWhiteSpace(ai.Line)) shift.Line = ai.Line;
            aiLine = shift.Line;
            string bStop = CleanStopName(ai.CurStop);
            if (bStop.Contains("abstellplatz", StringComparison.OrdinalIgnoreCase) || bStop.Contains("pausenplatz", StringComparison.OrdinalIgnoreCase) || bStop.Contains("betriebshaltestelle", StringComparison.OrdinalIgnoreCase) || bStop.Contains("depot", StringComparison.OrdinalIgnoreCase)) bStop = "";
            aiStop = !string.IsNullOrWhiteSpace(bStop) ? bStop : PickStopForLine(aiLine, allowPlayerVicinity: ai.DistM < 350);

            bool atEnd = !string.IsNullOrWhiteSpace(ai.EndStop) && CleanStopName(ai.EndStop).Equals(bStop, StringComparison.OrdinalIgnoreCase);
            if (customAiTopic == null && ai.DistM <= 600 && ai.SpeedKmh >= 0 && ai.SpeedKmh <= 2 && !atEnd)
            {
                customAiTopic = Pick(
                    $"steht bei {aiStop} im Rückstau und kommt kaum voran",
                    $"steht bei {aiStop} hinter einem Falschparker in der Haltebucht",
                    $"hängt an der Ampel bei {aiStop} schon die zweite Rotphase fest");
            }
        }

        // 2. Sonst: freier Flottenwagen + automatischer Linien-Pool (wenn Flotte klein ist)
        if (aiWagon == null)
        {
            string myNorm = RadioAudioEngine.NormalizeWagonId(MyWagon);
            if (_lastState.TourAssignments != null)
            {
                foreach (var ta in _lastState.TourAssignments)
                {
                    string tw = RadioAudioEngine.NormalizeWagonId(ta.Wagon);
                    if (!string.IsNullOrWhiteSpace(tw) && !tw.Equals(myNorm, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(ta.Line) && !_wagonShifts.ContainsKey(tw))
                        _wagonShifts[tw] = new WagonShiftInfo { Line = ta.Line, AssignedAt = DateTime.UtcNow };
                }
            }
            var planLines = (_lastState.PlanLines ?? new List<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            if (planLines.Count > 0 && _wagonShifts.Count < Math.Min(24, planLines.Count * 2))
            {
                for (int li = 0; li < Math.Min(planLines.Count, 20); li++)
                {
                    for (int slot = 1; slot <= 2; slot++)
                    {
                        string vWagon = (2000 + li * 100 + slot).ToString();
                        if (vWagon.Equals(myNorm, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!_wagonShifts.ContainsKey(vWagon))
                        {
                            _wagonShifts[vWagon] = new WagonShiftInfo
                            {
                                Line = planLines[li],
                                AssignedAt = DateTime.UtcNow
                            };
                        }
                    }
                }
            }

            var pool = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string w in (_lastState.FleetWagons ?? new List<string>()))
            {
                string nw = RadioAudioEngine.NormalizeWagonId(w);
                if (!string.IsNullOrWhiteSpace(nw) && !nw.Equals(myNorm, StringComparison.OrdinalIgnoreCase))
                    pool.Add(nw);
            }
            foreach (string w in _wagonShifts.Keys)
            {
                if (!string.IsNullOrWhiteSpace(w) && !w.Equals(myNorm, StringComparison.OrdinalIgnoreCase))
                    pool.Add(w);
            }

            var free = pool.Where(w => IsWagonAvailableForChatter(w)).ToList();
            if (free.Count == 0)
                free = pool.Where(w => IsWagonAvailableForChatter(w, relaxCooldown: true)).ToList();

            aiWagon = free.Count > 0 ? free[Random.Shared.Next(free.Count)] : PickRealAiWagon();
            aiLine = GetOrCreateShift(aiWagon).Line;
            aiStop = PickStopForLine(aiLine);
        }

        // Kollege sw2: gleiche Linie oder weiterer naher 3D-Bus bevorzugt
        string aiWagon2 = null;
        string normMain = RadioAudioEngine.NormalizeWagonId(aiWagon);
        var sameLine = _wagonShifts
            .Where(kv => !kv.Key.Equals(normMain, StringComparison.OrdinalIgnoreCase) &&
                         kv.Value.Line.Equals(aiLine ?? "", StringComparison.OrdinalIgnoreCase) &&
                         IsWagonAvailableForChatter(kv.Key, relaxCooldown: true))
            .Select(kv => kv.Key).ToList();
        if (sameLine.Count > 0) aiWagon2 = sameLine[Random.Shared.Next(sameLine.Count)];
        if (aiWagon2 == null)
        {
            var otherReal = realBuses.Where(b => !RadioAudioEngine.NormalizeWagonId(b.Wagon).Equals(normMain, StringComparison.OrdinalIgnoreCase)).ToList();
            if (otherReal.Count > 0) aiWagon2 = otherReal[Random.Shared.Next(otherReal.Count)].Wagon;
        }
        aiWagon2 ??= PickRealAiWagon(aiWagon);

        if (!string.IsNullOrWhiteSpace(aiStop) && _recentAiStops.Contains(aiStop, StringComparer.OrdinalIgnoreCase))
        {
            string altStop = PickStopForLine(aiLine);
            if (!string.IsNullOrWhiteSpace(altStop)) aiStop = altStop;
        }
        if (!string.IsNullOrWhiteSpace(aiStop))
        {
            _recentAiStops.Enqueue(aiStop);
            while (_recentAiStops.Count > 3) _recentAiStops.Dequeue();
        }

        FunkDebugLog.Write("AI_PICK", $"wagon={aiWagon} dist={aiDistM}m line={aiLine} stop={aiStop} topic=\"{customAiTopic}\"");
        if (isNetFollowup && !string.IsNullOrWhiteSpace(_netIncidentStop)) aiStop = _netIncidentStop;
        var (driverRole, aiSeed, drvRate) = GetDriverForWagon(aiWagon);
        string sw = aiWagon;
        var (colRole, aiSeed2, colRate) = GetDriverForWagon(aiWagon2);
        string sw2 = aiWagon2;
        var mood = GetCurrentMood();
        int curHour = DateTime.Now.Hour;
        var hm = Regex.Match(_lastState.Time ?? "", @"^(\d{1,2}):\d{2}");
        if (hm.Success && int.TryParse(hm.Groups[1].Value, out int parsedH)) curHour = parsedH;
        string badge = FormatLineBadge(aiLine);

        void EmitAiDialogue(string firstMsg, string secondMsg, bool leitstelleStarts, bool replyIsColleague)
        {
            if (leitstelleStarts)
            {
                Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", firstMsg, FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(mood));
                Speak($"WAGEN {aiWagon} ({badge})", secondMsg, driverRole, _cyan, drvRate, aiSeed, aiDistM, aiWagon, delayBeforeMs: Random.Shared.Next(1900, 3500));
            }
            else
            {
                Speak($"WAGEN {aiWagon} ({badge})", firstMsg, driverRole, _cyan, drvRate, aiSeed, aiDistM, aiWagon);
                if (replyIsColleague)
                {
                    Speak($"WAGEN {aiWagon2} (KOLLEGE)", secondMsg, colRole, _green, colRate, aiSeed2, -1, aiWagon2, delayBeforeMs: Random.Shared.Next(1900, 3500));
                    RegisterWagonRadio(aiWagon2, secondMsg);
                }
                else
                {
                    Speak($"LEITSTELLE {MapTitle.ToUpperInvariant()}", secondMsg, FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(mood), delayBeforeMs: Random.Shared.Next(1200, 2300));
                }
            }
            RegisterWagonRadio(aiWagon, firstMsg + " " + secondMsg);

            if (!isNetFollowup && !string.IsNullOrWhiteSpace(aiStop))
            {
                string driverTxt = leitstelleStarts ? secondMsg : firstMsg;
                string lowTxt = (driverTxt ?? "").ToLowerInvariant();
                if (lowTxt.Contains("stau") || lowTxt.Contains("falschparker") || lowTxt.Contains("blockiert") ||
                    lowTxt.Contains("baustelle") || lowTxt.Contains("ampel") || lowTxt.Contains("rückstau") ||
                    lowTxt.Contains("unfall") || lowTxt.Contains("sperrung") || lowTxt.Contains("umleitung") ||
                    lowTxt.Contains("glatt") || lowTxt.Contains("rutschig") || lowTxt.Contains("polizei") ||
                    lowTxt.Contains("feuerwehr") || lowTxt.Contains("liegengeblieben") || lowTxt.Contains("verzug"))
                {
                    _netIncidentWagon = aiWagon;
                    _netIncidentLine = aiLine;
                    _netIncidentStop = CleanStopName(aiStop);
                    _netIncidentDesc = driverTxt.Length > 140 ? driverTxt[..140] + "…" : driverTxt;
                    _netIncidentUntil = DateTime.UtcNow.AddMinutes(14);
                    _netIncidentFollowupDone = false;
                    _netIncidentPlayerWarned = false;
                    FunkDebugLog.Write("NET_INCIDENT", $"wagon={_netIncidentWagon} line={_netIncidentLine} stop={_netIncidentStop}");
                }
            }
        }

        if (liveLlm)
        {
            string mapSnap = MapTitle;
            bool rainSnap = _lastState.Rain;
            bool funSnap = _cfg.FunMode;
            string topicSnap = customAiTopic;
            string lineSnap = aiLine, stopSnap = aiStop, extraDestSnap = PickStopForLine(aiLine, allowPlayerVicinity: true), timeSnap = _lastState.Time ?? "";
            string altLineSnap = PickRealPlanLine(), altDestSnap = PickStopForLine(altLineSnap, allowPlayerVicinity: true);
            System.Threading.Tasks.Task.Run(async () =>
            {
                var gen = await _llm.GenerateAiDialogueAsync(mapSnap, aiWagon, aiWagon2, lineSnap, stopSnap, curHour, rainSnap, funSnap, mood, topicSnap, effMonth, extraDestSnap, timeSnap, altLineSnap, altDestSnap);
                if (gen == null && _llm.IsPlayerPriorityActive) return;
                BeginInvoke(() =>
                {
                    if (gen != null)
                    {
                        _lastGenSource = "Live-KI";
                        EmitAiDialogue(gen.Value.firstLine, gen.Value.secondLine, gen.Value.leitstelleStarts, gen.Value.replyIsColleague);
                    }
                    else
                    {
                        _lastGenSource = "Fallback";
                        var fb = FunkPhrases.AiScenario(mood, mapSnap, sw, lineSnap, stopSnap, curHour, funSnap, sw2);
                        EmitAiDialogue(fb.drv, fb.reply, false, fb.replyIsColleague);
                    }
                });
            });
            return;
        }

        _lastGenSource = "Aus";
        var (fbDrv, fbRep, fbCol) = FunkPhrases.AiScenario(mood, MapTitle, sw, aiLine, aiStop, curHour, _cfg.FunMode, sw2);
        EmitAiDialogue(fbDrv, fbRep, false, fbCol);
    }

    private static string CleanStopName(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ||
                "äöüÄÖÜß .,/-()".IndexOf(c) >= 0)
                sb.Append(c);
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private string PickRandomMapStop()
    {
        // Nie die eigene aktuelle oder direkt nächste Haltestelle nehmen (sonst steht man da und sieht keinen KI-Bus!)
        var candidates = new List<string>();
        string cur = CleanStopName(_lastState.CurStop);
        string nxt = CleanStopName(_lastState.NextStop);

        bool IsFarEnough(string s) =>
            !string.IsNullOrWhiteSpace(s) && !s.Contains("abstellplatz", StringComparison.OrdinalIgnoreCase) && !s.Contains("pausenplatz", StringComparison.OrdinalIgnoreCase) && !s.Contains("betriebshaltestelle", StringComparison.OrdinalIgnoreCase) && !s.Contains("depot", StringComparison.OrdinalIgnoreCase) &&
            !s.Equals(cur, StringComparison.OrdinalIgnoreCase) &&
            !s.Equals(nxt, StringComparison.OrdinalIgnoreCase);

        if (_lastState.MapStops != null)
            candidates.AddRange(_lastState.MapStops.Select(CleanStopName).Where(IsFarEnough));
        if (_lastState.RouteStops != null && _lastState.RouteStops.Count > 3)
            candidates.AddRange(_lastState.RouteStops.Skip(3).Select(CleanStopName).Where(IsFarEnough));

        if (candidates.Count > 0)
            return candidates[Random.Shared.Next(candidates.Count)];
        string end = CleanStopName(_lastState.EndStop);
        return !string.IsNullOrWhiteSpace(end) && IsFarEnough(end)
            ? end
            : "Stadtmitte";
    }

    private void ScheduleNextAiCall()
    {
        int minSec = _cfg.Frequency == "Viel" ? 60 : (_cfg.Frequency == "Ruhig" ? 240 : 140);
        int maxSec = _cfg.Frequency == "Viel" ? 110 : (_cfg.Frequency == "Ruhig" ? 420 : 240);

        // Tageszeitabhängiger Faktor (echte Ingame-Uhrzeit!)
        int hour = DateTime.Now.Hour;
        var m = Regex.Match(_lastState.Time ?? "", @"^(\d{1,2}):\d{2}");
        if (m.Success && int.TryParse(m.Groups[1].Value, out int h)) hour = h;

        double timeMult;
        if ((hour >= 7 && hour <= 9) || (hour >= 16 && hour <= 18))
            timeMult = 0.72; // Berufsverkehr: deutlich lebhafterer Funk!
        else if (hour >= 23 || hour < 5)
            timeMult = 2.40; // Nachtschicht: schön ruhig!
        else if (hour >= 21 || hour == 5)
            timeMult = 1.55; // Spätabend / Frühmorgens: merklich ruhiger
        else
            timeMult = 1.0;

        int adjMin = Math.Max(20, (int)(minSec * timeMult));
        int adjMax = Math.Max(adjMin + 15, (int)(maxSec * timeMult));
        _nextAiCall = DateTime.UtcNow.AddSeconds(Random.Shared.Next(adjMin, adjMax));
    }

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

    private void OnTick()
    {
        bool busRunning = Process.GetProcesses().Any(p => p.ProcessName.StartsWith("TheBus", StringComparison.OrdinalIgnoreCase));
        if (busRunning) _sawGame = true;
        else if (_autoStarted && _sawGame) { Close(); return; }

        if (!File.Exists(_stateFile)) return;
        FunkState st;
        try
        {
            using var fs = new FileStream(_stateFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            st = JsonSerializer.Deserialize<FunkState>(sr.ReadToEnd());
            if (st == null) return;
        }
        catch { return; }

        _lastState = st;
        _mic.DynamicContext = $"Betriebsfunk, Leitstelle, Wagen {MyWagon}, Linie {MyLine}, Verkehrsunfall, Sachschaden, Notfall, Verletzte, Rettungswagen, Polizei, Haltestellenbremse, Druckluft, Lagebericht, Verstärker, Pause, Haltestelle {CleanStopName(st.CurStop)}, {CleanStopName(st.NextStop)}, {CleanStopName(st.EndStop)}.";
        string llmTag = !_cfg.UseLocalLlm ? "" : (_llm.IsGenerating ? $" | KI: Denkt... ({_llm.GeneratingMs / 1000}s)" : (_llm.IsReady ? $" | KI: {_lastGenSource}" : " | KI: Lädt..."));
        _lblVoices.Text = $"{_audio.LastSynthEngine}{llmTag}";
        _lblStatus.Text = st.InWorld ? $"LIVE  |  {st.Time}  |  {st.SpeedKmh} km/h" : "Standby (warte auf Bus...)";
        _lblStatus.ForeColor = st.InWorld ? _green : _amber;
        _lblMeta.Text = $"Wagen: {MyWagon}  |  Linie: {(string.IsNullOrEmpty(st.Line) ? "--" : st.Line)}  |  Map: {MapTitle}  |  KI: {st.AiBuses?.Count ?? 0}";

                if (!st.InWorld) return;

        if (st.GamePaused)
        {
            _lblStatus.Text = "SPIEL PAUSIERT";
            _lblStatus.ForeColor = _muted;
            _nextAiCall = _nextAiCall.AddSeconds(1);
            return;
        }

        if (!string.IsNullOrWhiteSpace(st.Map) && !st.Map.Equals(_lastMapForShifts, StringComparison.OrdinalIgnoreCase))
        {
            _lastMapForShifts = st.Map;
            _hasStartedFirstTour = false; _lastShiftBand = -1; _lastTourKey = ""; _pendingTourKey = "";
            _wagonShifts.Clear(); _netIncidentUntil = DateTime.MinValue;
            _lineStopPools.Clear();
            _audio.ResetWagonVoices();
            _spawnGraceUntil = DateTime.UtcNow.AddSeconds(6);
            _lastPedInjured = -1; _lastSteerings = -1; _lastSafetyBroken = -1; _lastCurbstones = -1; _lastLeftBehind = -1; _offroadSec = 0; _prevSpeedKmh = -1;
            _loggedInitialState = false;
        }
        int curPlanCnt = st.PlanLines?.Count ?? 0;
        if (!_loggedInitialState || (curPlanCnt > 0 && curPlanCnt != _lastLoggedPlanCount))
        {
            _loggedInitialState = true;
            _lastLoggedPlanCount = curPlanCnt;
            string plTxt = string.Join(",", st.PlanLines ?? new List<string>());
            string flTxt = string.Join(",", (st.FleetWagons ?? new List<string>()).Take(20));
            FunkDebugLog.Write("STATE_LOAD", $"map={st.Map} depotDist={st.DepotDistM}m wagon={st.Wagon} line={st.Line} tour={st.TourActive} planLines={curPlanCnt}[{plTxt}] fleet={st.FleetWagons?.Count ?? 0}[{flTxt}] mapStops={st.MapStops?.Count ?? 0} lineStops={st.LineStops?.Count ?? 0} tours={st.TourAssignments?.Count ?? 0} routeStops={st.RouteStops?.Count ?? 0} aiBuses={st.AiBuses?.Count ?? 0} liveEv={st.LiveEvents?.Count ?? 0} fuel={st.FuelPct}% speedLim={st.SpeedLimit} pax={st.Onboard}");
        }
        if (!string.IsNullOrWhiteSpace(st.Wagon) && !st.Wagon.Equals(_lastWagonForGrace, StringComparison.OrdinalIgnoreCase))
        {
            _lastWagonForGrace = st.Wagon;
            _hasStartedFirstTour = false; _lastShiftBand = -1; _lastTourKey = ""; _pendingTourKey = "";
            _spawnGraceUntil = DateTime.UtcNow.AddSeconds(6);
            _lastPedInjured = -1; _lastSteerings = -1; _lastSafetyBroken = -1; _lastCurbstones = -1; _lastLeftBehind = -1; _offroadSec = 0; _prevSpeedKmh = -1;
        }

        string sw = MyWagon;
        var mood = GetCurrentMood();
                double lsRate = FunkPhrases.MoodRate(mood);
        if (DateTime.UtcNow < _driverPauseUntilUtc)
        {
            if (st.SpeedKmh >= 12)
            {
                _pauseDriveTicks++;
                if (_pauseDriveTicks >= 4)
                {
                    _driverPauseUntilUtc = DateTime.MinValue;
                    _pauseEndIngameMins = -1;
                    _pauseDriveTicks = 0;
                    LogLine("SYSTEM", "Pause automatisch beendet (Bus fährt wieder).", _cyan);
                }
            }
            else _pauseDriveTicks = 0;

            if (_pauseEndIngameMins >= 0)
            {
                int? curIm = ParseClockMinutes(st.Time);
                if (curIm.HasValue)
                {
                    int rem = (_pauseEndIngameMins - curIm.Value + 1440) % 1440;
                    if (rem == 0 || rem > 1300)
                    {
                        _driverPauseUntilUtc = DateTime.MinValue;
                        _pauseEndIngameMins = -1;
                        _pauseDriveTicks = 0;
                        LogLine("SYSTEM", $"Pause beendet ({st.Time} Uhr erreicht).", _cyan);
                    }
                }
            }
        }
        bool onDepot = st.DepotDistM >= 0 && st.DepotDistM <= 180;
        bool inPause = st.Finished || DateTime.UtcNow < _driverPauseUntilUtc;
        if (!onDepot && st.DepotDistM > 350) _announcedDepotReturn = false;
        if (inPause)
        {
            _stoppedOutsideSec = 0;
            string pLabel = (st.Finished && DateTime.UtcNow >= _driverPauseUntilUtc) ? "WENDEZEIT" : "PAUSE";
            _lblStatus.Text = $"{pLabel}  |  {st.Time}  |  {st.SpeedKmh} km/h";
            _lblStatus.ForeColor = _cyan;
        }

        // Stress beruhigt sich langsam von selbst, wenn alles ruhig läuft
        if (Random.Shared.Next(15) == 0 && _stressScore > 15) AdjustStress(-1);

        // A. Unfall / Kollision erkannt (auch außerhalb aktiver Tour!)
        if (_lastAccidents >= 0 && st.Accidents > _lastAccidents && DateTime.UtcNow >= _spawnGraceUntil && _cfg.PctDriving > 0)
        {
            AdjustStress(35);
            mood = GetCurrentMood();
            SetPromptContext("accident");
            string where = !string.IsNullOrWhiteSpace(st.CurStop) ? st.CurStop : ActiveStop;
            FunkDebugLog.Write("TRIGGER", $"Accident count={st.Accidents} stop={where}");
            LogLine("AUSLÖSER", $"Unfall (#{st.Accidents}) bei {where}", _muted);
            int accCount = Math.Max(1, st.Accidents - _tourStartAccidents);
            string accEsc = BuildEscalationHint("Unfall", accCount);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.Accident(mood, MapTitle, sw, where),
                $"Dringend: Wagen {sw} hat SELBST gerade schon Unfall #{accCount} gebaut (Kollision bei {where})! {accEsc} Frag kurz nach, ob alle unverletzt sind und ob Hilfe gebraucht wird.",
                FunkVoiceRole.Leitstelle, _red, FunkPhrases.MoodRate(mood), stopOverride: where);
        }
        _lastAccidents = st.Accidents;

        // A2. Sachschaden (z. B. Schild/Bordstein/Poller gestreift)
        int propCoolSec = _cfg.PctDriving >= 85 ? 10 : (_cfg.PctDriving >= 45 ? 25 : 45);
        if (_lastPropDamages >= 0 && st.PropertyDamages > _lastPropDamages && DateTime.UtcNow >= _spawnGraceUntil && (DateTime.UtcNow - _lastPropWarn).TotalSeconds >= propCoolSec && Random.Shared.Next(100) < _cfg.PctDriving)
        {
            AdjustStress(18);
            mood = GetCurrentMood();
            SetPromptContext("accident");
            string where = !string.IsNullOrWhiteSpace(st.CurStop) ? st.CurStop : ActiveStop;
            _lastPropWarn = DateTime.UtcNow;
            int dmgCount = Math.Max(1, (st.PropertyDamages - _tourStartPropDamages) + Math.Max(0, st.Accidents - _tourStartAccidents));
            string dmgEsc = BuildEscalationHint("Sachschaden", dmgCount);
            FunkDebugLog.Write("TRIGGER", $"PropertyDamage count={st.PropertyDamages} tourDmg={dmgCount} stop={where}");
            LogLine("AUSLÖSER", $"Leichter Sachschaden (#{st.PropertyDamages}) bei {where}", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.PropertyDamage(mood, MapTitle, sw, where),
                $"Das Bordsystem meldet Sachschaden #{dmgCount} (z. B. Poller oder Schild gestreift) bei {where}. {dmgEsc} Frag ob der Bus noch fahrbereit ist.",
                FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(mood), stopOverride: where);
        }
        _lastPropDamages = st.PropertyDamages;

        // A3. Vollbremsung erkannt (Spielzähler ODER eigene km/h-Verzögerungsmessung!)
        int brakeDropThresh = _cfg.PctDriving >= 85 ? 20 : (_cfg.PctDriving >= 45 ? 26 : 32);
        int brakeCoolSec = _cfg.PctDriving >= 85 ? 10 : (_cfg.PctDriving >= 45 ? 25 : 45);
        int speedDrop = _prevSpeedKmh >= 0 ? (_prevSpeedKmh - st.SpeedKmh) : 0;
        bool gameBrake = _lastExtremeBrakes >= 0 && st.ExtremeBrakes > _lastExtremeBrakes;
        bool sensorBrake = _prevSpeedKmh >= 24 && speedDrop >= brakeDropThresh && st.InWorld && !st.GamePaused;
        if ((gameBrake || sensorBrake) && DateTime.UtcNow >= _spawnGraceUntil && (DateTime.UtcNow - _lastHardBrakeCall).TotalSeconds >= brakeCoolSec && Random.Shared.Next(100) < _cfg.PctDriving)
        {
            _lastHardBrakeCall = DateTime.UtcNow;
            _tourHardBrakeEvents++;
            AdjustStress(22);
            mood = GetCurrentMood();
            SetPromptContext("brake");
            string where = !string.IsNullOrWhiteSpace(st.CurStop) ? st.CurStop : ActiveStop;
            string brakeDetail = sensorBrake ? $"(-{speedDrop} km/h)" : $"(#{st.ExtremeBrakes})";
            string brkEsc = BuildEscalationHint("Vollbremsung", _tourHardBrakeEvents);
            FunkDebugLog.Write("TRIGGER", $"ExtremeBrake {brakeDetail} tourBrk={_tourHardBrakeEvents} stop={where}");
            LogLine("AUSLÖSER", $"Vollbremsung {brakeDetail} bei {where}", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.ExtremeBrake(mood, MapTitle, sw, where),
                $"Telemetrie meldet Vollbremsung #{_tourHardBrakeEvents} {brakeDetail} bei {where}. {brkEsc} Frag ob bei den Fahrgästen alles ok ist.",
                FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(mood), stopOverride: where);
        }
        _lastExtremeBrakes = st.ExtremeBrakes;
        _prevSpeedKmh = st.InWorld && !st.GamePaused ? st.SpeedKmh : -1;

        // A3b. Fussgaenger angefahren -> hoechster Notruf!
        if (_lastPedInjured >= 0 && st.PedestrianInjureds > _lastPedInjured && DateTime.UtcNow >= _spawnGraceUntil && _cfg.PctDriving > 0)
        {
            AdjustStress(45);
            SetPromptContext("accident");
            string where = !string.IsNullOrWhiteSpace(st.CurStop) ? st.CurStop : ActiveStop;
            FunkDebugLog.Write("TRIGGER", $"PedestrianInjured count={st.PedestrianInjureds} stop={where}");
            LogLine("AUSLÖSER", $"Fußgänger-Unfall (#{st.PedestrianInjureds}) bei {where}", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"NOTRUF! Leitstelle {MapTitle} an Wagen {sw}! System meldet Personenschaden bei {where} – sofort anhalten, Warnblinker an, Polizei und Rettung sind informiert! Kommen!",
                $"HOECHSTE DRINGLICHKEIT: System meldet einen angefahrenen Fußgänger bei Wagen {MyWagon} nahe {where}! Sofort anhalten lassen und Notarzt/Polizei schicken.",
                FunkVoiceRole.Leitstelle, _red, 1.05, stopOverride: where, isPriority: true);
        }
        _lastPedInjured = st.PedestrianInjureds;

        // A3c. Erweiterte Fahrweise-Sensoren (Bordsteine, extremes Lenken, Sicherheitsabstand, Offroad) nach PctDriving (%)
        double driveCoolMin = _cfg.PctDriving >= 85 ? 2.5 : (_cfg.PctDriving >= 45 ? 7.0 : 12.0);
        bool canDriveWarn = !inPause && _cfg.PctDriving > 0 && DateTime.UtcNow >= _spawnGraceUntil && (DateTime.UtcNow - _lastDrivingWarn).TotalMinutes >= driveCoolMin;
        if (st.Offroad && st.SpeedKmh >= 10) _offroadSec++; else _offroadSec = 0;

        if (canDriveWarn)
        {
            string driveReason = null;
            if (_offroadSec >= 4)
                driveReason = $"Wagen {MyWagon} ist seit {_offroadSec} Sekunden abseits der Straße (Offroad) bei {ActiveStop}!";
            else if (_lastCurbstones >= 0 && (st.Curbstones - _lastCurbstones) >= (_cfg.PctDriving >= 75 ? 1 : 2))
                driveReason = $"Wagen {MyWagon} hatte gerade Bordstein-Kontakt nahe {ActiveStop}.";
            else if (_lastSteerings >= 0 && st.ExtremeSteerings > _lastSteerings)
                driveReason = $"Wagen {MyWagon} hatte ein sehr ruckartiges Lenkmanöver bei {ActiveStop}.";
            else if (_lastSafetyBroken >= 0 && st.SafetyBroken > _lastSafetyBroken)
                driveReason = $"Wagen {MyWagon} hat den Sicherheitsabstand zum Vordermann unterschritten.";

            if (driveReason != null && Random.Shared.Next(100) < _cfg.PctDriving)
            {
                _lastDrivingWarn = DateTime.UtcNow;
                _offroadSec = 0;
                AdjustStress(10);
                FunkDebugLog.Write("TRIGGER", $"DrivingStyle ({_cfg.PctDriving}%) {driveReason}");
                LogLine("AUSLÖSER", driveReason, _muted);
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    $"Leitstelle {MapTitle} an Wagen {sw}: Fahr bitte etwas ruhiger und sauberer im Bereich {ActiveStop}, denk an Fahrgäste und Fahrzeug, Ende.",
                    $"{driveReason} Kurzer kollegialer Hinweis der Leitstelle, sauberer zu fahren.",
                    FunkVoiceRole.Leitstelle, _amber, lsRate);
            }
        }
        _lastCurbstones = st.Curbstones;
        _lastSteerings = st.ExtremeSteerings;
        _lastSafetyBroken = st.SafetyBroken;

        // A4. Echte Live-Events (je 10 Varianten pro Event-Typ!)
        if (st.LiveEvents != null && st.LiveEvents.Count > 0)
        {
            foreach (var ev in st.LiveEvents)
            {
                if (string.IsNullOrWhiteSpace(ev.Id) || _announcedEvents.Contains(ev.Id)) continue;
                _announcedEvents.Add(ev.Id);
                AdjustStress(10);
                string loc = string.IsNullOrWhiteSpace(ev.Stop) ? "im Stadtgebiet" : $"im Bereich {ev.Stop}";
                FunkDebugLog.Write("TRIGGER", $"LiveEvent type={ev.Type} stop={ev.Stop}");
                LogLine("AUSLÖSER", $"Map-Event: {ev.Type} {loc}", _muted);
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                FunkPhrases.LiveEvent(ev.Type, MapTitle, sw, MyLine, loc),
                    $"Aktuelles Live-Verkehrsereignis ({ev.Type}) {loc} auf oder nahe Linie {MyLine} durchgeben.",
                    FunkVoiceRole.Leitstelle, _amber, lsRate, stopOverride: ev.Stop);
                break;
            }
        }

        // B. Warnblinker im Stand erkannt (BP_IndicatorModule.WarningLights)
        if (!inPause && _cfg.PctSchedule > 0 && st.Hazard && st.SpeedKmh <= 2 && (DateTime.UtcNow - _lastHazardCall).TotalMinutes >= 6)
        {
            _lastHazardCall = DateTime.UtcNow;
            AdjustStress(15);
            SetPromptContext("hazard");
            FunkDebugLog.Write("TRIGGER", $"HazardLights stop={ActiveStop}");
            LogLine("AUSLÖSER", $"Warnblinker im Stand bei {ActiveStop}", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.HazardLights(GetCurrentMood(), MapTitle, sw, ActiveStop),
                $"Der Bus steht bei {ActiveStop} mit eingeschaltetem Warnblinker. Kurz nachfragen ob alles ok ist oder Unterstützung benötigt wird.",
                FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()));
        }

        // C. Niedriger Akku / Tank (BP_EnergyBusModule)
        if ((st.LowEnergy || (st.FuelPct > 0 && st.FuelPct <= 20)) && !_announcedLowFuel)
        {
            _announcedLowFuel = true;
            AdjustStress(12);
            string pctTxt = st.FuelPct > 0 ? $"bei nur noch {st.FuelPct} Prozent" : "im kritischen Bereich";
            FunkDebugLog.Write("TRIGGER", $"LowEnergy pct={st.FuelPct}");
            LogLine("AUSLÖSER", $"Energie niedrig ({pctTxt})", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.LowEnergy(GetCurrentMood(), MapTitle, sw, pctTxt),
                $"Niedriger Energie-/Tankstand ({pctTxt}) im System gemeldet. Kurz darauf hinweisen, ob er die Runde noch schafft oder einen Tauschbus braucht.",
                FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()));
        }
        else if (!st.LowEnergy && st.FuelPct > 30) _announcedLowFuel = false;

        // D. Regen / Glätte-Warnung (einmalig bei einsetzendem Regen -> Sammelruf an ALLE Wagen!)
        bool waitTourStart = st.TourActive && string.IsNullOrEmpty(_lastTourKey) && !string.IsNullOrEmpty(st.Line);
        if (st.Rain && !_announcedRain && !waitTourStart)
        {
            _announcedRain = true;
            AdjustStress(10);
            FunkDebugLog.Write("TRIGGER", "RainWarning (Broadcast)");
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()} (AN ALLE)",
            FunkPhrases.RainWarning(GetCurrentMood(), MapTitle, sw, MyLine),
                "Es fängt gerade im gesamten Stadtgebiet an zu regnen – kurze kollegiale Sammel-Warnung an alle Wagen (nasser Asphalt / mehr Fahrgäste).",
                FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()), isBroadcast: true);
        }
        else if (!st.Rain) _announcedRain = false;

                // E. Druckluft niedrig / stark verschmutzter Bus
        if (st.AirPressureLow && _cfg.PctSchedule > 0 && st.SpeedKmh <= 2 && (DateTime.UtcNow - _lastAirWarn).TotalMinutes >= 10 && DateTime.UtcNow >= _spawnGraceUntil && Random.Shared.Next(100) < Math.Max(40, _cfg.PctSchedule))
        {
            _lastAirWarn = DateTime.UtcNow;
            FunkDebugLog.Write("TRIGGER", "AirPressureLow");
            LogLine("AUSLÖSER", "Druckluft zu niedrig", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Leitstelle {MapTitle} an Wagen {sw}. Dein System meldet niedrigen Druckluft-Vorrat – lass ihn kurz im Leerlauf aufpumpen, Ende.",
                $"Bordsystem meldet zu niedrigen Druckluft-Vorrat bei Wagen {MyWagon}. Kurz hinweisen, im Leerlauf Luft zu pumpen.",
                FunkVoiceRole.Leitstelle, _amber, lsRate);
        }
        if (st.TourActive && _cfg.PctService > 0 && st.DirtPct >= 75 && !_announcedDirtyBus && Random.Shared.Next(100) < _cfg.PctService)
        {
            _announcedDirtyBus = true;
            FunkDebugLog.Write("TRIGGER", $"DirtyBus pct={st.DirtPct}");
            LogLine("AUSLÖSER", $"Bus verschmutzt ({st.DirtPct}%)", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Kurzer Hinweis an Wagen {sw}: Dein Bus ist ziemlich dreckig, denk nach der Schicht an die Waschanlage an {ActiveDepot}, Ende.",
                $"Der Bus (Wagen {MyWagon}) ist zu {st.DirtPct} Prozent verschmutzt – kurzer lockerer Hinweis, nach der Schicht bei {ActiveDepot} durch die Waschanlage zu fahren.",
                FunkVoiceRole.Leitstelle, _amber, lsRate);
        }

                if (onDepot && st.SpeedKmh <= 5 && !_announcedDepotReturn && (!st.TourActive || st.Finished) && (st.DirtPct >= 65 || (st.FuelPct > 0 && st.FuelPct <= 35)))
        {
            _announcedDepotReturn = true;
            string todo = (st.DirtPct >= 65 && st.FuelPct > 0 && st.FuelPct <= 35) ? "Ladesäule und Waschanlage" : (st.DirtPct >= 65 ? "Waschanlage" : "Ladesäule");
            FunkDebugLog.Write("TRIGGER", $"DepotReturn dirt={st.DirtPct}% fuel={st.FuelPct}%");
            LogLine("AUSLÖSER", $"Zurück auf Betriebshof ({todo})", _muted);
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Willkommen zurück auf {ActiveDepot}, Wagen {sw}! Denk kurz an die {todo}, schönen Feierabend, Ende.",
                $"Wagen {MyWagon} ist gerade auf den Betriebshof {ActiveDepot} eingerückt (Schmutz {st.DirtPct}%, Energie {st.FuelPct}%). Kurz freundlich willkommen heißen und an {todo} erinnern.",
                FunkVoiceRole.Leitstelle, _green, lsRate);
        }

        if (!st.TourActive) { _inactiveTourSec++; _lastTourKey = ""; _pendingTourKey = ""; return; }
        string curCleanForTrack = CleanStopName(st.CurStop);
        if (!string.IsNullOrEmpty(curCleanForTrack))
        {
            if (!string.IsNullOrEmpty(_tourStartStop) && !curCleanForTrack.Equals(_tourStartStop, StringComparison.OrdinalIgnoreCase) && st.SpeedKmh > 5)
                _leftStartStop = true;
        }

        // 1. Tour-Start Begruessung + erste Hinweise in EINEM Spruch zusammenlegen
        string tKey = $"{st.Wagon}|{st.Line}|{st.EndStop}";
        if (tKey != _pendingTourKey)
        {
            _pendingTourKey = tKey;
            _pendingTourSince = DateTime.UtcNow;
        }
        bool tourKeyStable = (DateTime.UtcNow - _pendingTourSince).TotalSeconds >= 3.0;
        if (tourKeyStable && tKey != _lastTourKey && !string.IsNullOrEmpty(st.Line) && (!_cfg.UseLocalLlm || _llm.IsReady || (DateTime.UtcNow - _appStartedUtc).TotalSeconds >= 20))
        {
            _lastTourKey = tKey;
            _announcedFinished = false;
            _announcedDirtyBus = false;
            _tourFullReportedPax = 0;
            _tourDeclinedReinforcement = false;
            _tourTimeline.Clear();
            _hadPassengersThisTour = false;
            _pendingLeftBehindAt = DateTime.MinValue;
            _wasLate = false;
            _stoppedOutsideSec = 0;
            _lastCrowdedStop = "";
            string newStartStop = CleanStopName(st.CurStop);
            bool sameLocation = !string.IsNullOrEmpty(newStartStop) && (
                newStartStop.Equals(_lastActiveStop, StringComparison.OrdinalIgnoreCase) ||
                newStartStop.Equals(CleanStopName(_lastEndStop), StringComparison.OrdinalIgnoreCase));
            _tourFullReportedPax = 0;
            bool isSwitch = _hasStartedFirstTour && _inactiveTourSec < 25 && (_announcedFinished || sameLocation);
            _inactiveTourSec = 0;
            if (!isSwitch) { _tourDeclinedReinforcement = false; _tourTimeline.Clear(); }
            _leftStartStop = false;
            _hasStartedFirstTour = true;
            _tourStartedUtc = DateTime.UtcNow;
            _tourStartStop = CleanStopName(st.CurStop);
            _tourStartAccidents = st.Accidents; _tourStartPropDamages = st.PropertyDamages; _tourStartBrakes = st.ExtremeBrakes; _tourStartSpeeding = st.Speeding; _tourStartCurbs = st.Curbstones;
            _tourHardBrakeEvents = 0; _tourSpeedEvents = 0;
            string dest = string.IsNullOrWhiteSpace(st.EndStop) ? "Ziel" : st.EndStop;
            _lastEndStop = dest;
            

            var startExtras = new List<string>();
            var fbExtras = new List<string>();

            if (st.Rain && !_announcedRain)
            {
                _announcedRain = true;
                startExtras.Add("Draußen regnet es, bitte vorsichtig fahren.");
                fbExtras.Add("Draußen regnet es, fahr bitte vorsichtig.");
            }

            int? startOff = ParseOffsetSeconds(st.Offset);
            if (startOff != null)
            {
                if (startOff >= 300 && st.SpeedKmh > 8)
                {
                    _lastEarlyCall = DateTime.UtcNow;
                    int mins = Math.Max(1, startOff.Value / 60);
                    startExtras.Add($"Du bist aktuell {mins} Minuten zu früh dran – warte bitte noch bis zur Abfahrt.");
                    fbExtras.Add($"Außerdem bist du noch {mins} Minuten vor Plan, warte noch bis zur Abfahrt.");
                }
                else if (startOff <= -300)
                {
                    _lastLateCall = DateTime.UtcNow;
                    int mins = Math.Abs(startOff.Value) / 60;
                    startExtras.Add($"Du liegst schon {mins} Minuten hinter Plan.");
                    fbExtras.Add($"Du hast schon {mins} Minuten Verspätung.");
                }
            }

            if (!_announcedHoliday)
            {
                string holName = GetHolidayName();
                if (!string.IsNullOrEmpty(holName))
                {
                    _announcedHoliday = true;
                    startExtras.Add($"Kurzer Gruß zu {holName}.");
                    fbExtras.Add($"Schöne Feiertage zu {holName}!");
                }
            }

            string fbTour = FunkPhrases.TourStart(mood, MapTitle, sw, st.Line, dest, GetTimeGreeting());
            if (fbExtras.Count > 0)
            {
                string baseFb = Regex.Replace(fbTour, @"\s*(Ende|Kommen)[.!]*$", "", RegexOptions.IgnoreCase).TrimEnd('.', ' ', ',');
                fbTour = $"{baseFb}. {string.Join(" ", fbExtras)} Ende.";
            }

            string extraPrompt = startExtras.Count > 0 ? " " + string.Join(" ", startExtras) : "";
            string memPrompt = (!isSwitch && !string.IsNullOrWhiteSpace(_memory.LastSummary) && _memory.TotalTours > 0) ? $" Hinweis aus letzter Schicht: {_memory.LastSummary}" : "";
            string sitTour = isSwitch
                ? Pick(
                    $"Wagen {MyWagon} hat gerade auf die nächste Tour gewechselt: Linie {st.Line} Richtung {dest} (KEIN 'Guten Tag/Abend'!). Bestätige kurz und locker, dass der neue Umlauf im System steht.{extraPrompt}",
                    $"Wagen {MyWagon} startet seine Rückfahrt auf Linie {st.Line} Richtung {dest} (er war schon im Dienst, KEIN 'Guten Tag'!). Wünsch ihm knapp eine ruhige Rücktour.{extraPrompt}",
                    $"Linien-/Richtungswechsel bei Wagen {MyWagon} auf Linie {st.Line} nach {dest} (KEIN 'Guten Tag'!). Gib ihm kurz frei und wünsch knitterfreie Weiterfahrt.{extraPrompt}")
                : Pick(
                    $"Begrüße Wagen {MyWagon} ({GetTimeGreeting()}) locker zum Dienstbeginn auf Linie {st.Line} Richtung {dest} und gib die Fahrt frei.{extraPrompt}{memPrompt}",
                    $"Heiß Wagen {MyWagon} ({GetTimeGreeting()}) kurz und kollegial auf Linie {st.Line} Richtung {dest} willkommen und wünsch eine entspannte Schicht.{extraPrompt}{memPrompt}",
                    $"Kurzer Schichtstart-Gruß ({GetTimeGreeting()}) an Wagen {MyWagon}: Linie {st.Line} Richtung {dest} ist angemeldet, komm gut durch den Verkehr.{extraPrompt}{memPrompt}",
                    $"Melde dich ({GetTimeGreeting()}) kurz bei Wagen {MyWagon} – dein Kurs auf der {st.Line} nach {dest} ist im Rechner drin, viel Spaß auf der Runde.{extraPrompt}{memPrompt}");
            if (isSwitch) fbTour = $"Alles klar Wagen {sw}, Linienwechsel auf die {st.Line} Richtung {dest} ist im System. Gute Weiterfahrt, Ende.";
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                fbTour,
                sitTour,
                FunkVoiceRole.Leitstelle, _amber, lsRate, stopOverride: dest, isPriority: true);

            ScheduleNextAiCall();
        }

        // 1b. Echter Blitzer (100% melden!) vs. freies Zu-schnell-Fahren (einheitliche Spiel-Toleranz: +10 km/h überall!)
        int speedTol = 10;
        double speedCoolMin = _cfg.PctSpeed >= 85 ? 3.5 : (_cfg.PctSpeed >= 45 ? 9.0 : 15.0);
        double speedRetryMin = _cfg.PctSpeed >= 85 ? 1.0 : 3.0;
        bool gotFlashed = (_lastSpeeding >= 0 && st.Speeding > _lastSpeeding && DateTime.UtcNow >= _spawnGraceUntil);
        bool gpsTooFast = !gotFlashed && ((st.SpeedLimit > 0 && st.SpeedKmh >= st.SpeedLimit + speedTol) || (st.SpeedLimit <= 0 && st.SpeedKmh >= 95));
        _lastSpeeding = st.Speeding;
        if (gotFlashed && _cfg.PctSpeed > 0 && (DateTime.UtcNow - _lastFlashCall).TotalSeconds >= 45)
        {
            _lastFlashCall = DateTime.UtcNow;
            _lastSpeedCall = DateTime.UtcNow;
            _tourSpeedEvents++;
            AdjustStress(20);
            string spdEsc = BuildSpeedEscalationHint(_tourSpeedEvents, isFlash: true);
            FunkDebugLog.Write("TRIGGER", $"BLITZER (100%) count={st.Speeding} tourSpd={_tourSpeedEvents} kmh={st.SpeedKmh} lim={st.SpeedLimit}");
            LogLine("AUSLÖSER", $"Blitzer ausgelöst ({st.SpeedKmh} km/h bei {st.SpeedLimit})", _muted);
            AddTourMemory("Geblitzt worden");
            string flashInfo = st.SpeedLimit > 0
                ? $"Der Bus wurde gerade bei {st.SpeedKmh} km/h (erlaubt {st.SpeedLimit} km/h) geblitzt!"
                : $"Der Bus hat gerade eine Blitzer-Auslösung bei {st.SpeedKmh} km/h gemeldet!";
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                FunkPhrases.Speeding(GetCurrentMood(), MapTitle, sw, MyLine),
                $"{flashInfo} {spdEsc}",
                FunkVoiceRole.Leitstelle, _red, FunkPhrases.MoodRate(GetCurrentMood()), isPriority: true);
        }
        else if (gpsTooFast && _cfg.PctSpeed > 0 && (DateTime.UtcNow - _lastSpeedCall).TotalMinutes >= speedCoolMin && DateTime.UtcNow >= _nextSpeedRollAllowed)
        {
            _nextSpeedRollAllowed = DateTime.UtcNow.AddMinutes(speedRetryMin);
            if (Random.Shared.Next(100) < _cfg.PctSpeed)
            {
                _lastSpeedCall = DateTime.UtcNow;
                _tourSpeedEvents++;
                AdjustStress(15);
                string spdEsc = BuildSpeedEscalationHint(_tourSpeedEvents, isFlash: false);
                FunkDebugLog.Write("TRIGGER", $"Speeding HIT tourSpd={_tourSpeedEvents} kmh={st.SpeedKmh} lim={st.SpeedLimit}");
                LogLine("AUSLÖSER", $"Zu schnell ({st.SpeedKmh} km/h bei {st.SpeedLimit})", _muted);
                string limitInfo = st.SpeedLimit > 0
                    ? $"Der Bus fährt {st.SpeedKmh} km/h bei erlaubten {st.SpeedLimit} km/h."
                    : $"Das System meldet eine Tempolimit-Überschreitung bei aktuell {st.SpeedKmh} km/h.";
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    FunkPhrases.Speeding(GetCurrentMood(), MapTitle, sw, MyLine),
                    $"{limitInfo} {spdEsc}",
                    FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()));
            }
            else
            {
                FunkDebugLog.Write("TRIGGER", $"Speeding MISS kmh={st.SpeedKmh} lim={st.SpeedLimit}");
            }
        }

        // 2. Tour beendet / Endhaltestelle erreicht
        if (st.Finished && !_announcedFinished && !_pttHeld && !_llm.IsGenerating)
        {
            _announcedFinished = true;
            RecordTourSummary(st);
            AdjustStress(-15);
            string dest = string.IsNullOrWhiteSpace(st.EndStop) ? "Endhaltestelle" : st.EndStop;
            FunkDebugLog.Write("TRIGGER", $"TourEnd dest={dest}");
            string tourEndSit = Pick(
                $"Wagen {MyWagon} hat die Endhaltestelle {dest} auf Linie {MyLine} erreicht – gib kurz frei für die Wendezeit und wünsch eine entspannte Pause.",
                $"Ankunft von Wagen {MyWagon} am Endpunkt {dest} (Linie {MyLine}) bestätigen – wünsch ihm kurz Zeit für einen Kaffee oder zum Durchatmen.",
                $"Bestätige Wagen {MyWagon} knapp und freundlich, dass die Runde bis {dest} sauber im System abgeschlossen ist und er kurz Pause machen kann.",
                $"Wagen {MyWagon} ist an {dest} angekommen – sag kurz danke für die Runde auf der {MyLine} und wünsch eine ruhige Pause.");
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.TourEnd(GetCurrentMood(), MapTitle, sw, MyLine, dest),
                tourEndSit,
                FunkVoiceRole.Leitstelle, _green, FunkPhrases.MoodRate(GetCurrentMood()), stopOverride: dest, isPriority: true);
        }

        // 3. Verspätung (ab -5 Min), Verspätung aufgeholt & Verfrühung (ab +5 Min)
        int? offSec = ParseOffsetSeconds(st.Offset);
        int schedLimitSec = _cfg.PctSchedule >= 85 ? 180 : (_cfg.PctSchedule >= 45 ? 300 : 420);
        double lateCoolMin = _cfg.PctSchedule >= 85 ? 3.5 : (_cfg.PctSchedule >= 45 ? 6.5 : 10.0);
        double earlyCoolMin = _cfg.PctSchedule >= 85 ? 3.0 : (_cfg.PctSchedule >= 45 ? 6.0 : 10.0);
        if (!inPause && !onDepot && _cfg.PctSchedule > 0 && offSec != null)
        {
            if (offSec <= -schedLimitSec)
            {
                _wasLate = true;
                if ((DateTime.UtcNow - _lastLateCall).TotalMinutes >= lateCoolMin && Random.Shared.Next(100) < Math.Max(35, _cfg.PctSchedule))
                {
                    _lastLateCall = DateTime.UtcNow;
                    AdjustStress(15);
                    int mins = Math.Abs(offSec.Value) / 60;
                    string stop = string.IsNullOrWhiteSpace(st.CurStop) ? "aktueller Haltestelle" : st.CurStop;
                    SetPromptContext("delay");
                    FunkDebugLog.Write("TRIGGER", $"Delay mins={mins} stop={stop}");
                    LogLine("AUSLÖSER", $"Verspätung ({mins} Min.) bei {stop}", _muted);
                    SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    FunkPhrases.Delay(GetCurrentMood(), MapTitle, sw, MyLine, stop, st.EndStop, mins),
                        $"Der Bus hat aktuell ca. {mins} Minuten Verspätung bei {stop} Richtung {st.EndStop}. Kurz nachfragen ob alles läuft oder Stau ist.",
                        FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()), stopOverride: stop);
                }
            }
            else if (_wasLate && offSec >= -60 && offSec <= 60 && (DateTime.UtcNow - _lastRecoveredCall).TotalMinutes >= 10)
            {
                _wasLate = false;
                _lastRecoveredCall = DateTime.UtcNow;
                AdjustStress(-20);
                FunkDebugLog.Write("TRIGGER", "DelayRecovered");
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                FunkPhrases.DelayRecovered(GetCurrentMood(), MapTitle, sw, MyLine),
                    $"Der Fahrer hat seine Verspätung wieder komplett aufgeholt und ist wieder pünktlich im Plan. Kurzes Lob!",
                    FunkVoiceRole.Leitstelle, _green, FunkPhrases.MoodRate(GetCurrentMood()));
            }
            else if (offSec >= schedLimitSec && _leftStartStop && (DateTime.UtcNow - _lastEarlyCall).TotalMinutes >= earlyCoolMin && Random.Shared.Next(100) < Math.Max(35, _cfg.PctSchedule))
            {
                _lastEarlyCall = DateTime.UtcNow;
                AdjustStress(15);
                int mins = Math.Max(1, offSec.Value / 60);
                FunkDebugLog.Write("TRIGGER", $"Early mins={mins}");
                LogLine("AUSLÖSER", $"Verfrühung ({mins} Min.)", _muted);
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                FunkPhrases.Early(GetCurrentMood(), MapTitle, sw, MyLine, mins),
                    $"Der Bus ist {mins} Minuten zu früh dran (Verfrühung)! Kurz bitten, an der nächsten Haltestelle die Abfahrtszeit abzuwarten.",
                    FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()));
            }
        }

        // 4. Stau-Erkennung: Steht >= 75 Sek. außerhalb einer Haltestelle
        if (!inPause && !onDepot && st.SpeedKmh <= 2 && !st.IsInStop && st.NearestStopM > 45 && !st.Finished)
        {
            _stoppedOutsideSec++;
            if (_stoppedOutsideSec >= 75 && _cfg.PctSchedule > 0 && (DateTime.UtcNow - _lastStauCall).TotalMinutes >= 8 && Random.Shared.Next(100) < Math.Max(40, _cfg.PctSchedule))
            {
                _lastStauCall = DateTime.UtcNow;
                _stoppedOutsideSec = 0;
                AdjustStress(12);
                SetPromptContext("stau");
                FunkDebugLog.Write("TRIGGER", $"TrafficJam stop={ActiveStop}");
                LogLine("AUSLÖSER", $"Stau (>75s Stand vor {ActiveStop})", _muted);
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                FunkPhrases.TrafficJam(GetCurrentMood(), MapTitle, sw, ActiveStop),
                    $"Der Bus steht seit über einer Minute auf freier Strecke nahe {ActiveStop}. Kurz fragen ob dort Stau oder eine Blockade ist.",
                    FunkVoiceRole.Leitstelle, _amber, FunkPhrases.MoodRate(GetCurrentMood()));
            }
        }
        else if (st.SpeedKmh > 5 || st.NearestStopM <= 45)
        {
            _stoppedOutsideSec = 0;
        }

        // 5. Hohes Fahrgastaufkommen an nächster Haltestelle (Kamera an Haupt-Haltestellen / Gegenkurs an Neben-Haltestellen)
        if (!inPause && !string.IsNullOrWhiteSpace(st.NextStop) && st.NextStopWaiting >= 8 && st.NextStop != _lastCrowdedStop && (DateTime.UtcNow - _lastCrowdedCall).TotalMinutes >= 6)
        {
            _lastCrowdedStop = st.NextStop;
            _lastCrowdedCall = DateTime.UtcNow;
            string nsLow = st.NextStop.ToLowerInvariant();
            bool isMainHub = nsLow.Contains("bahnhof") || nsLow.Contains("hbf") || nsLow.Contains("zob")
                          || nsLow.Contains("zentrum") || nsLow.Contains("markt") || nsLow.Contains("rathaus")
                          || nsLow.Contains("platz") || nsLow.Contains("mitte") || nsLow.Contains("schule")
                          || nsLow.Contains("klinik") || nsLow.Contains("krankenhaus") || nsLow.Contains("terminal")
                          || nsLow.Contains("bhf") || nsLow.Contains("busbahnhof");

            string msg = isMainHub
                ? FunkPhrases.CrowdedMainHub(mood, MapTitle, sw, st.NextStop)
                : FunkPhrases.CrowdedSideStop(mood, MapTitle, sw, st.NextStop);
            LogLine("AUSLÖSER", $"Volle Haltestelle ({st.NextStopWaiting} Wartende) an {st.NextStop}", _muted);
            string src = isMainHub ? "laut Haltestellen-Kamera" : "laut Meldung vom Gegenkurs";
            string crowdSit = Pick(
                $"Kurze Vorwarnung an Wagen {MyWagon}: An der nächsten Haltestelle {st.NextStop} stehen {src} gerade richtig viele Fahrgäste.",
                $"Info an Wagen {MyWagon}: Bei {st.NextStop} hat sich {src} eine größere Gruppe gesammelt – plan dort kurz etwas mehr Einsteigezeit ein.",
                $"Hinweis für Wagen {MyWagon}: {src} ist an {st.NextStop} gerade ordentlich Betrieb am Wartehäuschen, es wird gleich voll im Bus.",
                $"Kurz zur Info an Wagen {MyWagon}: An {st.NextStop} wartet {src} eine ganze Traube Leute auf deine Linie {MyLine}.");
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}", msg,
                crowdSit,
                FunkVoiceRole.Leitstelle, _amber, lsRate, stopOverride: st.NextStop);
        }

        // 6. Hohes Fahrgastaufkommen im Bus
                if (!inPause && st.TourActive && _cfg.PctService > 0 && DateTime.UtcNow >= _spawnGraceUntil)
        {
            if (_lastLeftBehind >= 0 && st.PeopleLeftBehind > _lastLeftBehind && st.Onboard < 26 && _pendingLeftBehindAt == DateTime.MinValue && (DateTime.UtcNow - _lastServiceWarn).TotalMinutes >= 10)
            {
                if (Random.Shared.Next(100) < _cfg.PctService)
                {
                    _pendingLeftBehindCount = st.PeopleLeftBehind - _lastLeftBehind;
                    _pendingLeftBehindStop = !string.IsNullOrWhiteSpace(st.CurStop) ? CleanStopName(st.CurStop) : CleanStopName(ActiveStop);
                    int delaySec = Random.Shared.Next(50, 105);
                    _pendingLeftBehindAt = DateTime.UtcNow.AddSeconds(delaySec);
                    FunkDebugLog.Write("TRIGGER", $"PeopleLeftBehind +{_pendingLeftBehindCount} gemerkt bei {_pendingLeftBehindStop} -> Anruf in {delaySec}s");
                }
            }
            if (_pendingLeftBehindAt != DateTime.MinValue && DateTime.UtcNow >= _pendingLeftBehindAt)
            {
                _pendingLeftBehindAt = DateTime.MinValue;
                _lastServiceWarn = DateTime.UtcNow;
                string lbStop = string.IsNullOrWhiteSpace(_pendingLeftBehindStop) ? CleanStopName(ActiveStop) : _pendingLeftBehindStop;
                string paxText = _pendingLeftBehindCount == 1 ? "ein Fahrgast" : $"{_pendingLeftBehindCount} Fahrgäste";
                string pronText = _pendingLeftBehindCount == 1 ? "ihn" : "die";
                SetPromptContext("leftbehind");
                AddTourMemory($"Anruf wegen stehengelassener Fahrgäste ({lbStop})");
                FunkDebugLog.Write("TRIGGER", $"PeopleLeftBehind ANRUF stop={lbStop} count={_pendingLeftBehindCount}");
                LogLine("AUSLÖSER", $"Fahrgast-Anruf: {_pendingLeftBehindCount} stehen gelassen bei {lbStop}", _muted);
                string lbPrompt = Pick(
                    $"In der Leitstelle hat gerade ein verärgerter Pendler angerufen: Wagen {MyWagon} sei vorhin bei {lbStop} einfach durchgefahren (aktuell {st.Onboard} Fahrgäste im Bus). Frag locker nach, was dort los war (mit 'Kommen.' beenden).",
                    $"Hier hat gerade eine Fahrgast-Dame angerufen – sie meint, sie wäre bei {lbStop} noch angerannt und Wagen {MyWagon} wäre ihr vor der Nase weggefahren. Frag kollegial nach, ob du sie überhaupt sehen konntest (mit 'Kommen.' beenden).",
                    $"In der Zentrale kam eine Beschwerde rein, dass {paxText} bei {lbStop} nicht mehr mitgenommen wurde (im Bus sind {st.Onboard} Leute). Frag kurz nach, ob die Tür gezickt hat oder ob niemand eingestiegen ist (mit 'Kommen.' beenden).",
                    $"Ein Fahrgast hat sich telefonisch beschwert, weil Wagen {MyWagon} ihn bei {lbStop} stehen gelassen hat. Frag den Fahrer ruhig und kollegial nach seiner Sicht der Dinge (mit 'Kommen.' beenden)."
                );
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    $"Leitstelle {MapTitle} an Wagen {sw}: Hier hat gerade {paxText} angerufen – du sollst {pronText} vorhin bei {lbStop} stehen gelassen haben. Was war da los? Kommen.",
                    lbPrompt,
                    FunkVoiceRole.Leitstelle, _amber, lsRate, stopOverride: lbStop);
            }
            if (st.TempBad && (DateTime.UtcNow - _lastTempWarn).TotalMinutes >= 15)
            {
                _lastTempWarn = DateTime.UtcNow;
                if (Random.Shared.Next(100) < _cfg.PctService)
                {
                    FunkDebugLog.Write("TRIGGER", "TempBad");
                    LogLine("AUSLÖSER", "Innenraum-Temperatur zu kalt/warm", _muted);
                    SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                        $"Wagen {sw}, ein Hinweis: Die Innenraum-Temperatur passt wohl nicht – schau mal kurz auf Heizung oder Klima, Ende.",
                        $"Fahrgäste bei Wagen {MyWagon} beschweren sich Über die Temperatur im Bus. Kurzer Hinweis, Klima/Heizung anzupassen.",
                        FunkVoiceRole.Leitstelle, _amber, lsRate);
                }
            }
        }
        _lastLeftBehind = st.PeopleLeftBehind;

                int fullMinPax = _cfg.PctService >= 80 ? 28 : (_cfg.PctService >= 40 ? 34 : 42);
        bool canAskFull = !_tourDeclinedReinforcement && st.Onboard >= fullMinPax && (_tourFullReportedPax == 0 || st.Onboard >= _tourFullReportedPax + 15);
        if (!inPause && _cfg.PctService > 0 && canAskFull && (DateTime.UtcNow - _lastFullCall).TotalMinutes >= 12 && Random.Shared.Next(100) < Math.Max(35, _cfg.PctService))
        {
            _lastFullCall = DateTime.UtcNow;
            _tourFullReportedPax = st.Onboard;
            SetPromptContext("fullbus");
            AddTourMemory($"Bus gut voll ({st.Onboard} Fahrgäste)");
            LogLine("AUSLÖSER", $"Bus voll ({st.Onboard} Fahrgäste)", _muted);
            FunkDebugLog.Write("TRIGGER", $"FullBus pax={st.Onboard}");
            string fullSit = Pick(
                $"Der Bus von Wagen {MyWagon} ist mit {st.Onboard} Fahrgästen richtig gut gefüllt. Frag kurz und kollegial, ob ein Verstärker geschickt werden soll (mit 'Kommen.' beenden).",
                $"Wagen {MyWagon} meldet laut Zählsystem schon {st.Onboard} Leute an Bord. Frag kurz nach, ob du einen E-Wagen hinterherschicken sollst oder ob es noch passt (mit 'Kommen.' beenden).",
                $"Bei Wagen {MyWagon} wird es mit {st.Onboard} Fahrgästen langsam eng. Frag locker, ob du noch alle mitkriegst oder Unterstützung brauchst (mit 'Kommen.' beenden).",
                $"Im System leuchtet bei Wagen {MyWagon} hohe Auslastung ({st.Onboard} Fahrgäste) auf. Frag kurz, ob ein Verstärkerwagen sinnvoll wäre (mit 'Kommen.' beenden).");
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
            FunkPhrases.FullBus(mood, MapTitle, sw, MyLine),
                fullSit,
                FunkVoiceRole.Leitstelle, _amber, lsRate);
        }

        // 7. Kollegen-Gruß im Vorbeifahren (echter KI-Bus < 45m entfernt während der Fahrt, Cooldown 7 Min)
        if (!inPause && !_llm.IsGenerating && _cfg.AiChatter && st.SpeedKmh >= 8 && st.AiBuses != null && (DateTime.UtcNow - _lastPassGreeting).TotalMinutes >= 7)
        {
            var nearBus = st.AiBuses.FirstOrDefault(b => b.DistM >= 5 && b.DistM <= 45 && !string.IsNullOrWhiteSpace(b.Wagon) && b.Wagon != MyWagon && !_greetedAiWagons.Contains(b.Wagon));
            if (nearBus != null)
            {
                _lastPassGreeting = DateTime.UtcNow;
                FunkDebugLog.Write("TRIGGER", $"PassGreeting wagon={nearBus.Wagon} dist={nearBus.DistM}m");
                _greetedAiWagons.Add(nearBus.Wagon);
                if (_greetedAiWagons.Count > 20) _greetedAiWagons.Clear();
                var (pRole, pSeed, pRate) = GetDriverForWagon(nearBus.Wagon);
                _lastColleagueWagon = nearBus.Wagon;
                _lastColleagueSeed = pSeed;
                _lastColleagueRole = pRole;
                _lastColleagueTime = DateTime.UtcNow;
                _lastColleagueWasMeet = false;
                string nearSw = nearBus.Wagon;
                string pMsg = Pick(
                    $"Hey Wagen {sw}, hier Wagen {nearSw}! Hab dich gerade vorbeifahren sehen – gute Fahrt, Kollege! Ende.",
                    $"Moin Wagen {sw}, Wagen {nearSw} hier im Gegenverkehr. Schöne Schicht dir noch! Ende.",
                    $"Na Wagen {sw}, hier ist {nearSw} – hab dich eben gegrüßt! Komm gut durch die {MyLine}, Ende.",
                    $"Wagen {nearSw} an Wagen {sw}: Hab dich gerade an der Strecke gesehen, alles ruhig bei dir? Gute Weiterfahrt, Ende."
                );
                string passPrompt = Pick(
                    $"Du fährst gerade im Gegenverkehr an deinem Kollegen (Wagen {sw}) vorbei. Wink ihm kurz rüber und wünsch ihm locker eine ruhige Schicht (keine Frage, mit 'Ende.' beenden).",
                    $"Du fährst gerade im Gegenverkehr an deinem Kollegen (Wagen {sw}) auf der Linie {MyLine} vorbei. Mach einen ganz kurzen, kumpelhaften Spruch über die Strecke oder die Zeit und wünsch gute Fahrt (mit 'Ende.' beenden).",
                    $"Du fährst gerade an deinem Kollegen (Wagen {sw}) vorbei. Frag ihn kurz und locker, ob der Verkehr in deiner Fahrtrichtung voraus frei ist (mit 'Kommen.' beenden).",
                    $"Du fährst gerade an deinem Kollegen (Wagen {sw}) vorbei. Sag kurz hallo und frag locker, wie seine Schicht heute läuft (mit 'Kommen.' beenden).",
                    $"Du fährst gerade an deinem Kollegen (Wagen {sw}) vorbei. Sag ihm kurz grinsend, dass du ihn eben noch rechtzeitig erkannt hast und wünsch ihm knitterfreie Fahrt (mit 'Ende.' beenden).",
                    $"Du fährst gerade an deinem Kollegen (Wagen {sw}) vorbei. Grüß ihn kurz und wünsch ihm später eine entspannte Pause auf dem Hof (mit 'Ende.' beenden)."
                );
                SpeakLiveOrFallback($"WAGEN {nearBus.Wagon} ({nearBus.DistM}m)", pMsg,
                    passPrompt,
                    pRole, _cyan, pRate, pSeed, nearBus.DistM, asColleague: true, colleagueWagonSpoken: nearSw);
                RegisterWagonRadio(nearBus.Wagon, pMsg);
            }
        }

                if (!inPause && !onDepot && !_llm.IsGenerating && _netIncidentUntil > DateTime.UtcNow && !_netIncidentPlayerWarned &&
            (DateTime.UtcNow - (_netIncidentUntil - TimeSpan.FromMinutes(14))).TotalSeconds >= 45)
        {
            bool onMyRoute = _netIncidentLine.Equals(MyLine, StringComparison.OrdinalIgnoreCase) ||
                             (_lastState.RouteStops != null && _lastState.RouteStops.Any(rs => CleanStopName(rs).Equals(_netIncidentStop, StringComparison.OrdinalIgnoreCase)));
            if (onMyRoute)
            {
                _netIncidentPlayerWarned = true;
                LogLine("AUSLÖSER", $"Vorwarnung auf deiner Strecke durch Kollege {_netIncidentWagon} ({_netIncidentStop})", _muted);
                FunkDebugLog.Write("TRIGGER", $"NetIncidentPlayerWarn wagon={_netIncidentWagon} stop={_netIncidentStop}");
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    $"Kurze Info an Wagen {sw}: Kollege {_netIncidentWagon} hat bei {_netIncidentStop} gerade Probleme gemeldet – stell dich dort auf leichten Verzug ein, Ende.",
                    $"Warne Wagen {MyWagon} kurz und kollegial für seine Strecke: Kollege {_netIncidentWagon} hat gerade bei {_netIncidentStop} Folgendes gemeldet: \"{_netIncidentDesc}\".",
                    FunkVoiceRole.Leitstelle, _amber, lsRate, stopOverride: _netIncidentStop);
            }
        }

                if (st.Onboard >= 4) _hadPassengersThisTour = true;

        // 7b. Schichtwechsel am Leitstand (06:00 Frueh / 14:00 Spaet / 22:00 Nacht)
        var shm = Regex.Match(st.Time ?? "", @"^(\d{1,2}):\d{2}");
        if (shm.Success && int.TryParse(shm.Groups[1].Value, out int shHour))
        {
            int band = (shHour >= 6 && shHour < 14) ? 1 : ((shHour >= 14 && shHour < 22) ? 2 : 0);
            if (_lastShiftBand < 0) { if (DateTime.UtcNow >= _spawnGraceUntil.AddSeconds(2)) _lastShiftBand = band; }
            else if (band != _lastShiftBand && !inPause && !_llm.IsGenerating)
            {
                _lastShiftBand = band;
                _stressScore = Random.Shared.Next(15, 65);
                string sName = band == 1 ? "Frühschicht" : (band == 2 ? "Spätschicht" : "Nachtschicht");
                LogLine("AUSLÖSER", $"Schichtwechsel am Leitstand ({sName})", _muted);
                FunkDebugLog.Write("TRIGGER", $"ShiftChange {sName}");
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()} (AN ALLE)",
                    $"Kurze Info an alle Wagen: Hier übernimmt jetzt die {sName} am Leitstand. Ruhigen Dienst euch allen, Ende.",
                    $"Kurze Sammel-Durchsage an alle Fahrer: Gerade ist Schichtwechsel am Leitstand – ab sofort übernimmt die {sName} das Funkpult.",
                    FunkVoiceRole.Leitstelle, _cyan, 1.0, isBroadcast: true);
            }
        }

        // 7c. Lost & Found direkt fuer DEINEN Bus (Mitspiel-Moment per PTT!)
        if (!inPause && !onDepot && !_llm.IsGenerating && st.TourActive && _hadPassengersThisTour &&
            (DateTime.UtcNow - _tourStartedUtc).TotalMinutes >= 4 &&
            (DateTime.UtcNow - _lastLostFoundAsk).TotalMinutes >= 28 && Random.Shared.Next(240) == 0)
        {
            _lastLostFoundAsk = DateTime.UtcNow;
            string lostObj = Pick(
                "einen blauen Rucksack", "einen schwarzen Regenschirm", "einen grauen Wollschal",
                "ein schwarzes Brillenetui", "einen Schlüsselbund mit rotem Band", "ein Handy in einer schwarzen Hülle",
                "eine braune Geldbörse", "weiße In-Ear-Kopfhörer", "eine schwarze Sporttasche",
                "ein kleines Kinder-Kuscheltier", "eine graue Wollmütze", "eine volle Einkaufstüte",
                "eine dunkle Laptoptasche", "eine silberne Thermoskanne", "eine bunte Schulmappe",
                "eine grüne Regenjacke", "ein Paar schwarze Lederhandschuhe", "einen Fahrradhelm",
                "ein kleines Päckchen", "einen schwarzen Gehstock", "ein Taschenbuch",
                "eine Kinder-Trinkflasche", "eine kleine Powerbank", "ein Ausweis-Mäppchen",
                "einen roten Turnbeutel");
            string whereLost = !string.IsNullOrWhiteSpace(st.CurStop) ? CleanStopName(st.CurStop) : CleanStopName(ActiveStop);
            SetPromptContext("lostfound");
            LogLine("AUSLÖSER", $"Fundsachen-Nachfrage für deinen Bus ({lostObj})", _muted);
            FunkDebugLog.Write("TRIGGER", $"PlayerLostFound item={lostObj}");
            string lostPrompt = Pick(
                $"Ein Fahrgast hat gerade angerufen, weil der Fahrgast selbst (NICHT der Fahrer!) vorhin im Bus von Wagen {MyWagon} hinten {lostObj} liegen gelassen hat. Frag den Fahrer kurz, ob er am nächsten Halt nachschauen kann, ob {lostObj} noch im Bus liegt (mit Fragezeichen und 'Kommen.' beenden!).",
                $"Kurze Fundsachen-Anfrage an Wagen {MyWagon}: Eine etwas aufgeregte Kundin vermutet, dass sie vorhin auf den hinteren Sitzen {lostObj} vergessen hat. Frag den Fahrer kurz, ob er beim nächsten Stopp mal schauen kann (mit Fragezeichen und 'Kommen.' beenden!).",
                $"Bei der Leitstelle ging gerade eine Verlustmeldung ein: Ein Fahrgast vermisst {lostObj} aus Wagen {MyWagon}. Frag den Fahrer locker, ob er am nächsten Halt kurz durch den Gang gucken kann (mit Fragezeichen und 'Kommen.' beenden!).");
            SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                $"Wagen {sw}, hier hat gerade ein Fahrgast angerufen – er glaubt, er hat bei dir hinten {lostObj} liegen lassen. Schau am nächsten Halt mal kurz nach, kommen.",
                lostPrompt,
                FunkVoiceRole.Leitstelle, _amber, lsRate, stopOverride: whereLost);
        }

        // 7d. Direkter Anschluss-Kontakt an DEINER naechsten Haltestelle (echter 3D-KI-Bus auf anderer Linie!)
        if (!inPause && !onDepot && !_llm.IsGenerating && st.TourActive && _cfg.AiChatter &&
            !string.IsNullOrWhiteSpace(st.NextStop) && st.AiBuses != null &&
            (DateTime.UtcNow - _lastMeetCall).TotalMinutes >= 14)
        {
            string nxtClean = CleanStopName(st.NextStop);
            var meetBus = st.AiBuses.FirstOrDefault(b =>
                b.DistM >= 60 && b.DistM <= 420 &&
                !string.IsNullOrWhiteSpace(b.Wagon) && b.Wagon != MyWagon &&
                !string.IsNullOrWhiteSpace(b.Line) && !b.Line.Equals(MyLine, StringComparison.OrdinalIgnoreCase) &&
                CleanStopName(b.CurStop).Equals(nxtClean, StringComparison.OrdinalIgnoreCase) &&
                IsWagonAvailableForChatter(b.Wagon));
            if (meetBus != null && ((offSec != null && offSec <= -90) || st.NextStopWaiting >= 2 || Random.Shared.Next(20) == 0))
            {
                _lastMeetCall = DateTime.UtcNow;
                var (mRole, mSeed, mRate) = GetDriverForWagon(meetBus.Wagon);
                _lastColleagueWagon = meetBus.Wagon;
                _lastColleagueSeed = mSeed;
                _lastColleagueRole = mRole;
                _lastColleagueTime = DateTime.UtcNow;
                _lastColleagueWasMeet = true;
                string badgeM = FormatLineBadge(meetBus.Line);
                LogLine("AUSLÖSER", $"Anschluss-Bus {meetBus.Wagon} ({badgeM}) an {nxtClean}", _muted);
                FunkDebugLog.Write("TRIGGER", $"MeetConnection wagon={meetBus.Wagon} line={meetBus.Line} stop={nxtClean} dist={meetBus.DistM}m");
                string fbMeet = $"Hey {MyWagon}, hier ist {meetBus.Wagon} auf der {meetBus.Line} an {nxtClean} – ich fahre gleich ab, hast du noch Umsteiger für mich oder kann ich los? Kommen.";
                string meetSit = Pick(
                    $"Du stehst mit Wagen {meetBus.Wagon} (Linie {meetBus.Line}) gerade an der Haltestelle {nxtClean} und musst gleich abfahren. Frag deinen Kollegen in Wagen {MyWagon} (Linie {MyLine}) kurz, ob er noch Umsteiger für deine Linie {meetBus.Line} an Bord hat und ob du kurz auf ihn warten sollst (mit 'Kommen.' beenden).",
                    $"Du stehst mit Wagen {meetBus.Wagon} (Linie {meetBus.Line}) an {nxtClean} und hast gleich Abfahrt. Frag Wagen {MyWagon} locker, ob er gleich da ist und noch Anschluss-Fahrgäste für dich hat oder ob du pünktlich losfahren kannst (mit 'Kommen.' beenden).",
                    $"Du kommst mit Wagen {meetBus.Wagon} (Linie {meetBus.Line}) gerade an {nxtClean} an und hast noch zwei Umsteiger für die Linie {MyLine} von Wagen {MyWagon}. Frag ihn kurz, ob ER dort eine Minute auf deine Umsteiger warten kann (mit 'Kommen.' beenden).",
                    $"Du stehst mit Wagen {meetBus.Wagon} (Linie {meetBus.Line}) am Knotenpunkt {nxtClean}. Frag deinen Kollegen in Wagen {MyWagon} (Linie {MyLine}) kurz, ob noch jemand aus seinem Bus in deine {meetBus.Line} umsteigen will (mit 'Kommen.' beenden)."
                );
                SpeakLiveOrFallback($"WAGEN {meetBus.Wagon} ({badgeM})", fbMeet,
                    meetSit,
                    mRole, _cyan, mRate, mSeed, meetBus.DistM, stopOverride: nxtClean, asColleague: true, colleagueWagonSpoken: meetBus.Wagon, wagonId: meetBus.Wagon);
                RegisterWagonRadio(meetBus.Wagon, fbMeet);
            }
        }

        if (!string.IsNullOrWhiteSpace(st.CurStop)) _lastActiveStop = CleanStopName(st.CurStop);

        // 7e. Echtes Fahrgast-Feedback (Lob bei sauberer Fahrt ODER Beschwerde bei ruppiger Fahrt, 28 Min Cooldown)
        if (!inPause && !onDepot && !_llm.IsGenerating && st.TourActive && _hadPassengersThisTour &&
            (DateTime.UtcNow - _tourStartedUtc).TotalMinutes >= 6 &&
            (DateTime.UtcNow - _lastPaxFeedbackCall).TotalMinutes >= 28 && Random.Shared.Next(260) == 0)
        {
            int tourDmg = Math.Max(0, st.Accidents - _tourStartAccidents) + Math.Max(0, st.PropertyDamages - _tourStartPropDamages);
            int tourCurbs = Math.Max(0, st.Curbstones - _tourStartCurbs);
            bool roughRide = _tourHardBrakeEvents >= 2 || tourCurbs >= 3;
            bool cleanRide = tourDmg == 0 && _tourHardBrakeEvents == 0 && tourCurbs == 0 && (offSec == null || Math.Abs(offSec.Value) <= 180);

            if (roughRide)
            {
                _lastPaxFeedbackCall = DateTime.UtcNow;
                LogLine("AUSLÖSER", "Fahrgast-Anruf: Beschwerde über ruppige Fahrweise", _muted);
                FunkDebugLog.Write("TRIGGER", $"PaxComplaintRough brakes={_tourHardBrakeEvents} curbs={tourCurbs}");
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    $"Wagen {sw}, hier hat sich gerade ein Fahrgast telefonisch über deinen recht ruppigen Fahrstil beschwert – fahr bitte etwas sanfter, Ende.",
                    $"Ein Fahrgast aus Wagen {MyWagon} hat in der Leitstelle angerufen und sich über scharfes Bremsen und unruhige Fahrweise beschwert. Kurzer, klarer Hinweis an den Fahrer, etwas sanfter zu fahren (mit 'Ende.' beenden).",
                    FunkVoiceRole.Leitstelle, _amber, lsRate);
            }
            else if (cleanRide)
            {
                _lastPaxFeedbackCall = DateTime.UtcNow;
                AdjustStress(-15);
                LogLine("AUSLÖSER", "Fahrgast-Anruf: Lob für deine ruhige Fahrweise", _muted);
                FunkDebugLog.Write("TRIGGER", "PaxPraiseCleanRide");
                SpeakLiveOrFallback($"LEITSTELLE {MapTitle.ToUpperInvariant()}",
                    $"Schöne Info für dich, Wagen {sw}: Ein Fahrgast hat gerade angerufen und deine ruhige, freundliche Fahrweise gelobt. Weiter so, Ende!",
                    $"Mal was Positives: Ein Fahrgast von Linie {MyLine} hat angerufen und ausdrücklich die ruhige, angenehme und pünktliche Fahrweise von Wagen {MyWagon} gelobt! Gib das Lob kurz und herzlich weiter (mit 'Ende.' beenden).",
                    FunkVoiceRole.Leitstelle, _green, 1.0);
            }
        }

        // 8. Echter KI-Bus Hintergrund-Funk
        if (_cfg.AiChatter && DateTime.UtcNow >= _nextAiCall)
        {
            ScheduleNextAiCall();
            TriggerAiChatter();
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("TheBusFunk/" + Program.AppVersion);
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
                    LogLine("SYSTEM", $"Neues Update verfügbar: v{tag} -> {htmlUrl}", _green);
                });
            }
        }
        catch { }
    }
}
