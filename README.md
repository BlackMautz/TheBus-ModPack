# The Bus – ModPack v2.0 (`UE4SS` + `BusStopRadar` + `TheBusTwitch` + `TheBusFunk`)

Komplettes Open-Source-ModPack für **The Bus** mit drei nativen C#/.NET 8 Desktop-Apps (`.exe`), 1:1 OBS-Browser-Overlays (Single-PC & Dual-PC), animiertem ATRON-Schichtbon, Twitch-Chat-Fahrgästen, 100 % offline KI-Betriebsfunk & Leitstelle (`Gemma-3-4B` + `Whisper` + `Piper TTS`) sowie automatischem GitHub-Release-Update-Check in allen 3 Apps.

---

## Enthaltene Mods (alle v2.0.0)

1. **`BusStopRadar` (Live-Fahrtverlauf & Schichtbon)**
   - Alle Haltestellen der aktiven Tour, Pünktlichkeit, automatische Pausen-Erkennung (`☕ Pause`), Live-Fahrgäste (`+X`, `-X`, `Tickets`), `STOP` & `KASSE`.
   - Animierter 19s **ATRON-Schichtbon** inkl. Thermodrucker-Sound (`Druckersound.mp3`), automatischem PNG-Export (`Schichtbons\`) und 32 Bewertungssprüchen.
   - 1:1 synchronisiertes **OBS-Overlay** für **Single-PC (`localhost:38450`)** und **Dual-PC (LAN-IP + 1-Klick-Firewall-Button)**.
   - 9 Verkehrsbetrieb-Presets (u. a. BSAG, BVG, HVV, MVG, KVB, NEW, westVerkehr, DB Regio), eigenes Logo, `custom.css`, Auto-Scroll & DE/EN-Sprachumschaltung.

2. **`TheBusTwitch` (Twitch-Zuschauer als 3D-Fahrgäste)**
   - Verbindet sich mit deinem Twitch-Chat und setzt Zuschauer inkl. **Rollen (`MOD`, `VIP`, `FOUNDER`, `SUB`)**, **exakten Sub-Monaten (`14M`)**, **Partner-Tag**, **echten Twitch-Farben** und **Chat-Sprechblasen** als echte 3D-Fahrgäste in deinen Bus.
   - Flackerfreie Live-Liste mit 5 Filtern (`Alle`, `Im Bus`, `Wartet`, `Anderer Bus`, `Im Pool`), **User-Markieren (`Zeigen` / Doppelklick)** mit Neon-Cyan-Licht & Distanz im Spiel sowie DE/EN-Sprachumschaltung.

3. **`TheBusFunk` (NEU in v2.0 – Realistischer ÖPNV-Betriebsfunk & Offline Live-KI)**
   - **100 % kostenlos & lokal offline:** `Gemma-3-4B-IT` (Live-KI-Leitstelle & KI-Bus-Funk), `Whisper` (Push-to-Talk Mikrofon-Erkennung) und `Piper Neural TTS` (6 deutsche Stimmen + Funk-DSP-Filter).
   - **Leitstellen-Kommandostand:** Die Leitstelle kennt deine echte Linie, Haltestellen, Fahrplanabweichung, echtes Tempolimit, Blitzer, Regen, Akku/Tank, Fahrgäste an Bord, Unfälle/Vollbremsungen, Warnblinker und nahe KI-Busse.
   - **Realistischer Funk-Alltag:** Feste Fahrerstimmen & feste Umläufe pro Bus für 4 Stunden, Sende-Cooldown & Notfall-Sperre, echte 3D-KI-Busse in der Nähe als Hauptquelle, Leitstelle-ruft-zuerst-Anweisungen, Bosch-Handset-Fenster (`HandsetForm`) & OBS-Funk-Overlay (`OverlayServer`).
   - **Automatische Erst-Einrichtung in der App:** Beim ersten Start erkennt `TheBusFunk.exe` automatisch fehlende Offline-KI-Modelle (Piper + 236 MLS-Stimmen, Whisper & `Gemma-3-4B`) und lädt sie sauber mit Fortschrittsbalken herunter – ganz ohne extra Skripte.

---

## Installation

1. Unter **[Releases](../../releases)** das aktuelle Release herunterladen (oder dieses Repository klonen).
2. Die Ordner `BusStopRadar`, `TheBusTwitch` und `TheBusFunk` nach `...\steamapps\common\The Bus\TheBus\Binaries\Win64\ue4ss\Mods\` kopieren.
3. *The Bus* starten – alle 3 Apps starten vollautomatisch mit dem Spiel! Beim ersten Start bietet `TheBusFunk` automatisch den Download der Offline-KI-Modelle an.

*(Voraussetzung: [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) – auf den meisten Windows-10/11-PCs bereits installiert.)*

---

## Automatische Releases & Auto-Update

Alle 3 Apps (**`BusStopRadar.exe`**, **`TheBusTwitch.exe`** und **`TheBusFunk.exe`**) prüfen beim Start automatisch über die GitHub Releases API (`BlackMautz/TheBus-ModPack`), ob eine neuere Version verfügbar ist, und zeigen einen 1-Klick-Update-Hinweis an.
