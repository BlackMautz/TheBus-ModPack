using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BusStopRadarApp;

public class AppSettings
{
    [JsonPropertyName("topMost")] public bool TopMost { get; set; }
    [JsonPropertyName("overlayMode")] public bool OverlayMode { get; set; }
    [JsonPropertyName("muted")] public bool Muted { get; set; }
    [JsonPropertyName("volume")] public int Volume { get; set; } = 85;
    [JsonPropertyName("winOpacity")] public int WinOpacity { get; set; } = 100;
    [JsonPropertyName("obsOpacity")] public int ObsOpacity { get; set; } = 86;
    [JsonPropertyName("preset")] public string Preset { get; set; } = "BSAG Bremen";
    [JsonPropertyName("accentHex")] public string AccentHex { get; set; } = "#E30613";
    [JsonPropertyName("accentTextHex")] public string AccentTextHex { get; set; } = "#ffffff";
    [JsonPropertyName("customLogo")] public string CustomLogo { get; set; } = "";
    [JsonPropertyName("showBoarding")] public bool ShowBoarding { get; set; } = true;
    [JsonPropertyName("showAlighting")] public bool ShowAlighting { get; set; } = true;
    [JsonPropertyName("showTickets")] public bool ShowTickets { get; set; } = true;
    [JsonPropertyName("language")] public string Language { get; set; } = "auto";
}

public class ThemePreset
{
    public string Brand { get; set; } = "BUS";
    public string Logo { get; set; } = "";
    public string Accent { get; set; } = "#E30613";
    public string Text { get; set; } = "#ffffff";
    public string HeaderBg { get; set; } = "#E30613";
    public string HeaderText { get; set; } = "#ffffff";
    public string CardBg { get; set; } = "#111217";
    public string PanelBg { get; set; } = "#1a1c24";
}

public class StopsData
{
    [JsonPropertyName("inWorld")] public bool InWorld { get; set; }
    [JsonPropertyName("map")] public string Map { get; set; } = "";
    [JsonPropertyName("bus")] public string Bus { get; set; } = "";
    [JsonPropertyName("wagon")] public string Wagon { get; set; } = "";
    [JsonPropertyName("gamePaused")] public bool GamePaused { get; set; }
    [JsonPropertyName("line")] public string Line { get; set; } = "";
    [JsonPropertyName("time")] public string Time { get; set; } = "";
    [JsonPropertyName("offset")] public string Offset { get; set; } = "";
    [JsonPropertyName("curIdx")] public int CurIdx { get; set; }
    [JsonPropertyName("stats")] public LuaStats Stats { get; set; }
    [JsonPropertyName("tourStops")] public List<LuaTourStop> TourStops { get; set; }
    [JsonPropertyName("atronStops")] public List<LuaAtronStop> AtronStops { get; set; }
}

public class LuaStats
{
    [JsonPropertyName("onboard")] public int Onboard { get; set; }
    [JsonPropertyName("boarded")] public int Boarded { get; set; }
    [JsonPropertyName("alighted")] public int Alighted { get; set; }
    [JsonPropertyName("maxOnboard")] public int MaxOnboard { get; set; }
    [JsonPropertyName("tickets")] public int Tickets { get; set; }
    [JsonPropertyName("ticketQueue")] public int TicketQueue { get; set; }
    [JsonPropertyName("stopReq")] public bool StopReq { get; set; }
    [JsonPropertyName("finished")] public bool Finished { get; set; }
    [JsonPropertyName("wheelReq")] public bool WheelReq { get; set; }
    [JsonPropertyName("leftBehind")] public int LeftBehind { get; set; }
    [JsonPropertyName("accidents")] public int Accidents { get; set; }
    [JsonPropertyName("propDamages")] public int PropDamages { get; set; }
    [JsonPropertyName("brakes")] public int Brakes { get; set; }
    [JsonPropertyName("speedings")] public int Speedings { get; set; }
}

public class LuaTourStop
{
    [JsonPropertyName("idx")] public int Idx { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("arr")] public string Arr { get; set; } = "";
    [JsonPropertyName("dep")] public string Dep { get; set; } = "";
    [JsonPropertyName("distM")] public int DistM { get; set; } = -1;
    [JsonPropertyName("pax")] public int Pax { get; set; }
    [JsonPropertyName("tickets")] public int Tickets { get; set; }
    [JsonPropertyName("out")] public int Out { get; set; }
    [JsonPropertyName("ev")] public string Ev { get; set; } = "";
}

public class LuaAtronStop
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("time")] public string Time { get; set; } = "";
    [JsonPropertyName("distM")] public int DistM { get; set; } = -1;
    [JsonPropertyName("pax")] public int Pax { get; set; }
}

public class StopHistoryEntry
{
    public string Name { get; set; } = "";
    public string Time { get; set; } = "";
    public string ArrOff { get; set; } = "";
    public string DepOff { get; set; } = "";
    public int Sec { get; set; }
}

public class ObsPayload
{
    [JsonPropertyName("inWorld")] public bool InWorld { get; set; }
    [JsonPropertyName("lang")] public string Lang { get; set; } = "de";
    [JsonPropertyName("clock")] public string Clock { get; set; } = "Standby";
    [JsonPropertyName("busInfo")] public string BusInfo { get; set; } = "Warte auf Tour...";
    [JsonPropertyName("busModel")] public string BusModel { get; set; } = "";
    [JsonPropertyName("line")] public string Line { get; set; } = "--";
    [JsonPropertyName("startStop")] public string StartStop { get; set; } = "-";
    [JsonPropertyName("endStop")] public string EndStop { get; set; } = "Keine aktive Tour";
    [JsonPropertyName("routeTitle")] public string RouteTitle { get; set; } = "Keine aktive Tour";
    [JsonPropertyName("summary")] public string Summary { get; set; } = "";
    [JsonPropertyName("stats")] public ObsStats Stats { get; set; } = new();
    [JsonPropertyName("bon")] public BonPayload Bon { get; set; } = new();
    [JsonPropertyName("scroll")] public ObsScroll Scroll { get; set; } = new();
    [JsonPropertyName("theme")] public ObsTheme Theme { get; set; } = new();
    [JsonPropertyName("opts")] public ObsOpts Opts { get; set; } = new();
    [JsonPropertyName("rows")] public List<RenderRow> Rows { get; set; } = new();
}

public class ObsStats
{
    [JsonPropertyName("stops")] public int Stops { get; set; }
    [JsonPropertyName("early")] public string Early { get; set; } = "+0:00";
    [JsonPropertyName("late")] public string Late { get; set; } = "-0:00";
    [JsonPropertyName("currentOff")] public string CurrentOff { get; set; } = "+0:00";
    [JsonPropertyName("onboard")] public int Onboard { get; set; }
    [JsonPropertyName("boarded")] public int Boarded { get; set; }
    [JsonPropertyName("alighted")] public int Alighted { get; set; }
    [JsonPropertyName("maxOnboard")] public int MaxOnboard { get; set; }
    [JsonPropertyName("tickets")] public int Tickets { get; set; }
    [JsonPropertyName("ticketQueue")] public int TicketQueue { get; set; }
    [JsonPropertyName("leftBehind")] public int LeftBehind { get; set; }
    [JsonPropertyName("speedings")] public int Speedings { get; set; }
    [JsonPropertyName("incidents")] public int Incidents { get; set; }
    [JsonPropertyName("stopReq")] public bool StopReq { get; set; }
    [JsonPropertyName("wheelReq")] public bool WheelReq { get; set; }
    [JsonPropertyName("punctual")] public int Punctual { get; set; } = 100;
}

public class BonPayload
{
    [JsonPropertyName("triggerId")] public int TriggerId { get; set; }
    [JsonPropertyName("visible")] public bool Visible { get; set; }
    [JsonPropertyName("map")] public string Map { get; set; } = "The Bus";
    [JsonPropertyName("bus")] public string Bus { get; set; } = "The Bus";
    [JsonPropertyName("line")] public string Line { get; set; } = "--";
    [JsonPropertyName("startStop")] public string StartStop { get; set; } = "-";
    [JsonPropertyName("endStop")] public string EndStop { get; set; } = "-";
    [JsonPropertyName("clock")] public string Clock { get; set; } = "--:--:--";
    [JsonPropertyName("stops")] public int Stops { get; set; }
    [JsonPropertyName("boarded")] public int Boarded { get; set; }
    [JsonPropertyName("alighted")] public int Alighted { get; set; }
    [JsonPropertyName("onboard")] public int Onboard { get; set; }
    [JsonPropertyName("maxOnboard")] public int MaxOnboard { get; set; }
    [JsonPropertyName("tickets")] public int Tickets { get; set; }
    [JsonPropertyName("leftBehind")] public int LeftBehind { get; set; }
    [JsonPropertyName("speedings")] public int Speedings { get; set; }
    [JsonPropertyName("incidents")] public int Incidents { get; set; }
    [JsonPropertyName("early")] public string Early { get; set; } = "+0:00";
    [JsonPropertyName("late")] public string Late { get; set; } = "-0:00";
    [JsonPropertyName("punctualPct")] public int PunctualPct { get; set; } = 100;
    [JsonPropertyName("worstEarlyStop")] public string WorstEarlyStop { get; set; } = "-";
    [JsonPropertyName("worstEarlyTxt")] public string WorstEarlyTxt { get; set; } = "+0:00";
    [JsonPropertyName("worstLateStop")] public string WorstLateStop { get; set; } = "-";
    [JsonPropertyName("worstLateTxt")] public string WorstLateTxt { get; set; } = "-0:00";
    [JsonPropertyName("rating")] public string Rating { get; set; } = "Gute Fahrt!";

    public BonPayload Clone() => (BonPayload)MemberwiseClone();
}

public class ObsScroll
{
    [JsonPropertyName("manual")] public bool Manual { get; set; }
    [JsonPropertyName("row")] public double Row { get; set; }
}

public class ObsTheme
{
    [JsonPropertyName("brand")] public string Brand { get; set; } = "BSAG";
    [JsonPropertyName("logo")] public string Logo { get; set; } = "";
    [JsonPropertyName("accent")] public string Accent { get; set; } = "#E30613";
    [JsonPropertyName("accentText")] public string AccentText { get; set; } = "#ffffff";
    [JsonPropertyName("headerBg")] public string HeaderBg { get; set; } = "#E30613";
    [JsonPropertyName("headerText")] public string HeaderText { get; set; } = "#ffffff";
    [JsonPropertyName("cardBg")] public string CardBg { get; set; } = "#111217";
    [JsonPropertyName("panelBg")] public string PanelBg { get; set; } = "#1a1c24";
    [JsonPropertyName("obsOpacity")] public int ObsOpacity { get; set; } = 86;
}

public class ObsOpts
{
    [JsonPropertyName("boarding")] public bool Boarding { get; set; } = true;
    [JsonPropertyName("alighting")] public bool Alighting { get; set; } = true;
    [JsonPropertyName("tickets")] public bool Tickets { get; set; } = true;
}

public class RenderRow
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("arrTime")] public string ArrTime { get; set; } = "--:--";
    [JsonPropertyName("depTime")] public string DepTime { get; set; } = "--:--";
    [JsonPropertyName("arrOff")] public string ArrOff { get; set; } = "";
    [JsonPropertyName("depOff")] public string DepOff { get; set; } = "";
    [JsonPropertyName("distM")] public int DistM { get; set; } = -1;
    [JsonPropertyName("pax")] public int Pax { get; set; }
    [JsonPropertyName("tickets")] public int Tickets { get; set; }
    [JsonPropertyName("out")] public int Out { get; set; }
    [JsonPropertyName("pauseMin")] public int PauseMin { get; set; }
    [JsonPropertyName("isPast")] public bool IsPast { get; set; }
    [JsonPropertyName("isCurrent")] public bool IsCurrent { get; set; }
    [JsonPropertyName("ev")] public string Ev { get; set; } = "";
}