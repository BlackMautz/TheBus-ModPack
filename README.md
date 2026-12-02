# The Bus – ModPack (`UE4SS` + `BusStopRadar` + `TheBusTwitch`)

Komplettes Open-Source-ModPack für **The Bus** mit nativen C#/.NET 8 Desktop-Apps (`.exe`, kein PowerShell!), 1:1 OBS-Browser-Overlay (Single-PC & Dual-PC), animiertem ATRON-Schichtbon, Twitch-Chat-Fahrgästen und automatischem GitHub-Release-Update-Check.

---

## Enthaltene Komponenten

1. **UE4SS Mod-Loader** *(im fertigen Release-Download unter [Releases](../../releases) direkt mit enthalten)*
2. **`BusStopRadar` (Live-Fahrtverlauf & Schichtbon)**
   - Alle Haltestellen der aktiven Tour, Pünktlichkeit, automatische Pausen-Erkennung (`☕ Pause`), Live-Fahrgäste (`+X`, `-X`, `Tickets`), `STOP` & `KASSE`.
   - Animierter 19s **ATRON-Schichtbon** inkl. Thermodrucker-Sound (`Druckersound.mp3`), automatischem PNG-Export (`Schichtbons\`) und 32 Bewertungssprüchen.
   - 1:1 synchronisiertes **OBS-Overlay** für **Single-PC (`localhost:38450`)** und **Dual-PC (LAN-IP + 1-Klick-Firewall-Button)**.
   - 9 Verkehrsbetrieb-Presets (u. a. BSAG, BVG, HVV, MVG, KVB, NEW, westVerkehr, DB Regio), eigenes Logo, `custom.css` & Auto-Scroll.
3. **`TheBusTwitch` (Twitch-Zuschauer als Fahrgäste)**
   - Verbindet sich mit deinem Twitch-Chat und setzt Zuschauer inkl. **Rollen (`MOD`, `VIP`, `FOUNDER`, `SUB`)**, **exakten Sub-Monaten (`14M`)**, **Partner-Tag**, **echten Twitch-Farben** und **8s Chat-Sprechblasen** als echte 3D-Fahrgäste in deinen Bus.
   - Flackerfreie Live-Liste mit 5 Filtern (`Alle`, `Im Bus`, `Wartet`, `Anderer Bus`, `Im Pool`) und **User-Markieren (`Zeigen` / Doppelklick)** mit Neon-Cyan-Licht & Distanz im Spiel.

---

## Installation (aus dem Release)

1. Unter **Releases** das aktuelle `TheBus_ModPack_BusStopRadar_Twitch_UE4SS.rar` herunterladen.
2. Den Ordner `TheBus` direkt in dein Steam-Spielverzeichnis (`...\steamapps\common\The Bus\`) entpacken.
3. *The Bus* starten – `BusStopRadar.exe` und `TheBusTwitch.exe` starten vollautomatisch mit dem Spiel!

*(Voraussetzung: [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) – auf den meisten Windows-10/11-PCs bereits installiert.)*

---

## Automatische Releases & Auto-Update

Beide Apps (`BusStopRadar.exe` & `TheBusTwitch.exe`) prüfen beim Start automatisch über die GitHub Releases API (`BlackMautz/TheBus-ModPack`), ob eine neuere Version verfügbar ist, und zeigen einen 1-Klick-Update-Hinweis an.

Sobald ein neuer Tag gepusht wird (z. B. `git tag v1.1.0 && git push origin v1.1.0`), baut die GitHub Action (`.github/workflows/release.yml`) automatisch beide `.exe`-Dateien frisch aus dem Quellcode und veröffentlicht das Release!
