using System;

namespace TheBusFunkApp;

public enum DispatcherMood
{
    Entspannt,
    Gestresst,
    Gereizt
}

public static class FunkPhrases
{
    private static readonly Queue<int> _aiDeckReal = new();
    private static readonly Queue<int> _aiDeckAll = new();
    private static readonly Queue<int> _eeDeck = new();

    // Rein betrieblich relevante Kategorien (echter ÖPNV-Funk, 0 Smalltalk)
    private static readonly int[] _realOpsCats = { 0, 1, 2, 3, 4, 5, 8, 9, 10, 12, 16, 17, 18, 21, 22, 23 };

    private static int NextFromList(Queue<int> deck, int[] pool)
    {
        if (deck.Count == 0)
        {
            var list = (int[])pool.Clone();
            for (int i = list.Length - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            foreach (int x in list) deck.Enqueue(x);
        }
        return deck.Dequeue();
    }

    private static int NextFromDeck(Queue<int> deck, int count)
    {
        if (deck.Count == 0)
        {
            var list = new int[count];
            for (int i = 0; i < count; i++) list[i] = i;
            for (int i = count - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            foreach (int x in list) deck.Enqueue(x);
        }
        return deck.Dequeue();
    }

    private static T Pick<T>(params T[] items) => items[Random.Shared.Next(items.Length)];

    public static double MoodRate(DispatcherMood mood) => mood switch
    {
        DispatcherMood.Entspannt => 0.98,
        DispatcherMood.Gestresst => 1.09,
        DispatcherMood.Gereizt => 1.06,
        _ => 1.0
    };

    // =========================================================================
    // 1. TOUR-START (15 Varianten, nach Stimmung)
    // =========================================================================
    public static string TourStart(DispatcherMood mood, string map, string sw, string line, string dest, string greet) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"{greet}, Leitstelle {map} an Wagen {sw}. Einsatz auf Linie {line} Richtung {dest} ist bestätigt. Mach dir keinen Stress, ganz ruhige Fahrt dir, kommen.",
            $"Leitstelle {map} an Wagen {sw}. {greet} Kollege! Deine Runde auf der {line} nach {dest} ist aktiv. Kaffee steht später bereit, gute Fahrt, Ende.",
            $"{greet} Wagen {sw}, hier ist die Zentrale {map}. Linie {line} Richtung {dest} ist freigegeben. Genieß die Tour und komm gut an, Ende.",
            $"Schönen Dienststart, Wagen {sw}! Linie {line} nach {dest} steht sauber im System. Alles ganz entspannt heute, gute Fahrt, kommen.",
            $"Hey Wagen {sw}, Leitstelle {map}. {greet}! Du bist auf der {line} Richtung {dest} eingeloggt. Schöne, unfallfreie Runde wünsche ich dir, Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Leitstelle {map} an Wagen {sw}, kurz angebunden – hier brennt gerade die Leitung. Linie {line} Richtung {dest} ist bestätigt, ab geht's! Ende.",
            $"Wagen {sw}, {greet}, wir haben hier heute ordentlich Druck. Deine {line} nach {dest} ist aktiv – schau, dass du sauber rauskommst. Kommen.",
            $"Zentrale {map} an Wagen {sw}. Linie {line} Richtung {dest} freigegeben. Bleib bitte am Funk, wir haben heute viel Verkehr auf allen Linien. Ende.",
            $"Wagen {sw}, Einsatz auf der {line} nach {dest} ist drin. Ich muss direkt weiter zum nächsten Kanal – gute Fahrt und melde Störungen sofort, Ende.",
            $"Leitstelle {map}, Wagen {sw} auf Linie {line} Richtung {dest} bestätigt. Hier stapeln sich die Meldungen, also bitte pünktlich bleiben. Ende."
        ),
        _ => Pick(
            $"Leitstelle {map} an Wagen {sw}. Linie {line} Richtung {dest} ist aktiv. Heute bitte keine Spielchen und sauber am Fahrplan bleiben, verstanden? Kommen.",
            $"Wagen {sw}, aufwachen! Deine Tour auf der {line} nach {dest} läuft. Ich will heute keine unnötigen Verspätungen sehen, los geht's. Ende.",
            $"Zentrale {map} an Wagen {sw}. Linie {line} Richtung {dest} freigegeben. Und bitte diesmal ohne Vollbremsungen und ohne Kratzer am Bus, Ende.",
            $"Wagen {sw}, {line} nach {dest} steht im System. Ich hab heute sowieso schon schlechte Laune, also fahr vernünftig! Kommen.",
            $"Leitstelle {map} an Wagen {sw}. Einsatz auf der {line} nach {dest} läuft. Pünktlich abfahren, keine Faxen, Ende."
        )
    };

    // =========================================================================
    // 2. TOUR-ENDE / WENDEZEIT (15 Varianten)
    // =========================================================================
    public static string TourEnd(DispatcherMood mood, string map, string sw, string line, string dest) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Fahrt an {dest} super abgeschlossen! Gönn dir eine entspannte Wendezeit, hast du dir verdient. Ende.",
            $"Klasse gefahren, Wagen {sw}. Ankunft an {dest} ist gebucht, Füße kurz hochlegen und durchatmen. Leitstelle Ende.",
            $"Wagen {sw}, Endhaltestelle {dest} erreicht. Danke für die ruhige Runde auf der {line} – angenehme Pause dir! Ende.",
            $"Alles im Kasten, Wagen {sw}! {dest} ist sauber verbucht. Hol dir was zu trinken und bis zur nächsten Abfahrt, Ende.",
            $"Wunderbar Wagen {sw}, Linie {line} an {dest} beendet. Genieß die kurze Pause, Leitstelle {map} Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Leitstelle {map} an Wagen {sw}. {dest} ist gebucht – kurze Wendezeit, mach dich direkt bereit für den nächsten Umlauf! Ende.",
            $"Wagen {sw}, Ankunft an {dest} registriert. Bitte die Pause nicht überziehen, wir sind heute eng getaktet. Ende.",
            $"Verstanden Wagen {sw}, Tour auf der {line} an {dest} beendet. Kurz durchatmen, aber pünktlich wieder einsetzen! Kommen.",
            $"Zentrale {map}, {dest} erreicht für Wagen {sw}. Danke, und behalt die Abfahrtszeit im Auge, hier ist Land unter. Ende.",
            $"Wagen {sw}, {line} an {dest} abgeschlossen. Schnell durchlüften und dann geht's gleich wieder raus. Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, endlich an {dest} angekommen. Pause machen und beim nächsten Umlauf bitte etwas zügiger, Ende.",
            $"Leitstelle {map} an Wagen {sw}. {dest} ist im System. Mach kurz Pause, aber ich will dich auf die Sekunde pünktlich zur nächsten Abfahrt sehen! Ende.",
            $"Na also, Wagen {sw}, {dest} geschafft. Hoffentlich läuft die nächste Runde auf der {line} etwas runder. Ende.",
            $"Zentrale an Wagen {sw}, Tour an {dest} zu Ende. Kurz durchpusten und danach zusammenreißen, Ende.",
            $"Wagen {sw}, {dest} gebucht. Nicht einschlafen in der Wendezeit, die nächste Abfahrt wartet nicht! Ende."
        )
    };

    // =========================================================================
    // 3. VERSPÄTUNG >= 5 MIN (15 Varianten)
    // =========================================================================
    public static string Delay(DispatcherMood mood, string map, string sw, string line, string stop, string endStop, int mins) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Wir sehen gerade {mins} Minuten Verspätung bei {stop}. Alles gut, mach dir keinen Kopf – Sicherheit geht vor, der Anschluss Richtung {endStop} hält. Kommen.",
            $"Hey Wagen {sw}, ganz entspannt bleiben. Du hast minus {mins} Minuten auf der {line} bei {stop}, aber der Verkehr ist heute halt zäh. Fahr einfach ruhig weiter, kommen.",
            $"Wagen {sw}, kurze Info von der Leitstelle {map}: aktuell {mins} Minuten hinter Plan bei {stop}. Kein Stress, wir informieren die Umsteiger. Kommen.",
            $"Alles locker, Wagen {sw}. Minus {mins} Minuten an {stop} sind im System vermerkt, der Folgebus rückt schon nach. Gute Weiterfahrt, kommen.",
            $"Leitstelle {map} an Wagen {sw}. Du liegst {mins} Minuten zurück bei {stop}, aber mach bloß keine Hektik deswegen. Ruhig bleiben, kommen."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Du hast schon minus {mins} Minuten bei {stop} – mein Bildschirm blinkt hier komplett rot! Was ist da los? Kommen.",
            $"Leitstelle an Wagen {sw}, wir hängen auf der {line} massiv hinterher, aktuell {mins} Minuten bei {stop}! Bitte zügig abfertigen, wir verlieren sonst die Anschlüsse! Kommen.",
            $"Wagen {sw}, {mins} Minuten Verspätung bei {stop}! Ich hab hier schon drei Beschwerden auf dem Tisch, schau was du rausholen kannst! Kommen.",
            $"Zentrale {map} an Wagen {sw}. Minus {mins} Minuten bei {stop}, der ganze Takt auf der {line} reißt gerade auseinander! Bitte Gas geben im Rahmen der StVO, kommen.",
            $"Wagen {sw}, kurz und knapp: {mins} Minuten Verzug bei {stop}. Türen zügig schließen und dranbleiben, hier brennt die Hütte! Kommen."
        ),
        _ => Pick(
            $"Leitstelle {map} an Wagen {sw}. Minus {mins} Minuten bei {stop} – versuch bitte zügig wieder in den Takt zu kommen. Kommen.",
            $"Wagen {sw}, du liegst {mins} Minuten hinter Plan auf der {line} bei {stop}. Bitte Türen zügig schließen und dranbleiben. Kommen.",
            $"Zentrale {map} an Wagen {sw}. Minus {mins} Minuten Richtung {endStop} – hängt es bei {stop} im Verkehr? Kommen.",
            $"Wagen {sw}, {mins} Minuten Verspätung an {stop}. Halt den Anschluss im Blick und meld dich, wenn es gar nicht rollt. Kommen.",
            $"Hier Zentrale an Wagen {sw}. Minus {mins} Minuten bei {stop}, bitte etwas zügiger auf der {line}. Kommen."
        )
    };

    // =========================================================================
    // 4. VERSPÄTUNG WIEDER AUFGEHOLT (15 Varianten)
    // =========================================================================
    public static string DelayRecovered(DispatcherMood mood, string map, string sw, string line) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Stark gemacht! Du bist wieder komplett im Fahrplan auf der {line}. Weiter so, Ende.",
            $"Klasse Arbeit, Wagen {sw}! Verspätung sauber rausgefahren, alles wieder grün auf meinem Monitor. Danke dir, Ende.",
            $"Wagen {sw}, Respekt – du bist wieder auf die Minute pünktlich auf der {line}. So macht das Spaß, Ende.",
            $"Hey Wagen {sw}, wollte nur kurz sagen: super aufgeholt, Takt stimmt wieder perfekt! Gute Weiterfahrt, Ende.",
            $"Leitstelle {map} an Wagen {sw}. Alle roten Zahlen wieder weg, du liegst wieder top in der Zeit. Daumen hoch, Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, danke! Endlich wieder im Plan auf der {line} – eine Sorge weniger hier in der Zentrale. Dranbleiben, Ende.",
            $"Leitstelle {map} an Wagen {sw}. Gut aufgeholt, der Takt stimmt wieder. Bitte so halten, ich muss zum nächsten Bus. Ende.",
            $"Super Wagen {sw}, Verspätung ist weg. Genau das brauchten wir jetzt auf der {line}, weiter so! Ende.",
            $"Zentrale an Wagen {sw}, alles wieder im grünen Bereich. Danke für den Einsatz, halte den Schnitt! Ende.",
            $"Wagen {sw}, pünktlich auf der {line} – sauber gerettet! Jetzt bloß nicht wieder verlieren, Ende."
        ),
        _ => Pick(
            $"Na siehst du, Wagen {sw}, geht doch! Endlich wieder im Plan auf der {line}. Warum nicht gleich so? Ende.",
            $"Leitstelle {map} an Wagen {sw}. Verspätung rausgefahren – na bitte, du kannst es ja doch. Bleib jetzt bloß pünktlich, Ende.",
            $"Wagen {sw}, mein Bildschirm ist bei dir endlich nicht mehr rot. Hoffentlich bleibt das jetzt auch so! Ende.",
            $"Zentrale an Wagen {sw}, wieder im Takt. Geht doch, wenn man sich mal konzentriert. Weiterfahren, Ende.",
            $"Okay Wagen {sw}, ich nehm's zurück – gut aufgeholt auf der {line}. Aber jetzt nicht wieder trödeln! Ende."
        )
    };

    // =========================================================================
    // 5. VERFRÜHUNG >= 5 MIN (15 Varianten)
    // =========================================================================
    public static string Early(DispatcherMood mood, string map, string sw, string line, int mins) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Du bist gerade {mins} Minuten vor Fahrplan auf der {line}. Nimm dir an der nächsten Haltestelle ganz entspannt kurz Zeit zum Abwarten. Kommen.",
            $"Hey Wagen {sw}, du bist ja richtig flott unterwegs – plus {mins} Minuten! Warte bitte am nächsten Halt kurz die Zeit ab, sonst verpassen dich die Umsteiger. Kommen.",
            $"Wagen {sw}, kleiner Hinweis: {mins} Minuten zu früh auf der {line}. Kurz durchatmen an der nächsten Haltestelle und den Takt ausgleichen, danke dir! Kommen.",
            $"Ganz ruhig, Wagen {sw}, wir haben Zeit! Mit plus {mins} Minuten bitte an der nächsten Haltestelle kurz stehen bleiben. Ende.",
            $"Leitstelle {map} an Wagen {sw}. Schöne freie Strecke heute, wa? Du bist {mins} Minuten vor Plan – bitte kurz abwarten am nächsten Halt. Kommen."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Stopp! Du bist {mins} Minuten zu früh auf der {line}! Sofort an der nächsten Haltestelle abwarten, sonst stehen die Fahrgäste im Regen! Kommen.",
            $"Leitstelle {map} an Wagen {sw}, plus {mins} Minuten! Wenn du den Leuten vor der Nase wegfährst, glüht hier gleich wieder das Beschwerdetelefon! Bitte abwarten, kommen.",
            $"Wagen {sw}, du zerlegst mir den Takt nach vorne – {mins} Minuten Verfrühung! Bitte am nächsten Halt Zeit abstehen! Kommen.",
            $"Zentrale an Wagen {sw}: plus {mins} Minuten auf der {line}! Nicht durchrauschen, unbedingt Abfahrtszeit abwarten! Ende.",
            $"Wagen {sw}, zu früh! {mins} Minuten vor Plan geht gar nicht – an der nächsten Haltestelle bitte komplett ausgleichen! Kommen."
        ),
        _ => Pick(
            $"Wagen {sw}, du bist {mins} Minuten zu früh auf der {line}. Bitte am nächsten Halt sauber abwarten bis Planzeit. Kommen.",
            $"Leitstelle {map} an Wagen {sw}. Plus {mins} Minuten geht nicht, die Fahrgäste verpassen dich. Sofort abwarten am nächsten Halt. Kommen.",
            $"Zentrale an Wagen {sw}, {mins} Minuten vor Fahrplan. Bleib an der nächsten Haltestelle stehen, bis die Zeit stimmt. Kommen.",
            $"Wagen {sw}, {mins} Minuten Verfrühung auf der {line}. Bitte Tempo raus und am nächsten Halt komplett ausgleichen. Ende.",
            $"Hier Leitstelle {map} an Wagen {sw}. Plus {mins} Minuten, bitte unbedingt die Abfahrtszeit am Atron abwarten. Kommen."
        )
    };

    // =========================================================================
    // 6. STAU-ERKENNUNG (15 Varianten)
    // =========================================================================
    public static string TrafficJam(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Ich sehe auf der Karte, du stehst schon über eine Minute vor {stop}. Alles gut bei dir – nur Rückstau oder eine Störung? Kommen.",
            $"Hey Wagen {sw}, bewegt sich vor {stop} gerade gar nichts mehr? Gib mir gern kurz Bescheid, falls es Stau ist, dann weiß ich Bescheid. Kommen.",
            $"Wagen {sw}, hier Leitstelle {map}. Du rührst dich kurz vor {stop} nicht vom Fleck. Kleiner Stau oder klemmt was? Kommen.",
            $"Kurze Nachfrage an Wagen {sw}: Stehst du vor {stop} im Berufsverkehr fest? Alles entspannt, meld dich einfach kurz. Kommen.",
            $"Leitstelle an Wagen {sw}. Laut GPS stehst du vor {stop}. Ist da eine Ampel dicht oder Rückstau? Kommen."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Du stehst seit über einer Minute vor {stop}! Stau, Unfall oder technische Störung? Ich brauch sofort eine Rückmeldung, kommen!",
            $"Zentrale an Wagen {sw}, warum stehst du vor {stop}? Die nachfolgenden Busse laufen gleich auf dich auf! Was ist da los? Kommen.",
            $"Wagen {sw}, dein GPS-Punkt vor {stop} bewegt sich nicht! Melde sofort, ob die Straße dicht ist! Kommen.",
            $"Leitstelle {map} an Wagen {sw}, kurze Info bitte: Stillstand vor {stop} – kommen die anderen Linien da noch durch? Kommen.",
            $"Wagen {sw}, wir sehen kompletten Stillstand vor {stop}. Gib mal fix durch, wie lange es da voraussichtlich steht! Kommen."
        ),
        _ => Pick(
            $"Wagen {sw}, machst du vor {stop} gerade Picknick oder warum bewegt sich der Bus nicht? Meld dich mal! Kommen!",
            $"Leitstelle {map} an Wagen {sw}! Du stehst mitten auf der Strecke vor {stop}! Ist da Stau oder bist du eingeschlafen? Kommen!",
            $"Hallo Wagen {sw}, jemand zu Hause? Über eine Minute null km/h vor {stop} – was soll das werden? Rückmeldung, sofort! Kommen!",
            $"Wagen {sw}, wir bezahlen dich fürs Fahren und nicht fürs Parken vor {stop}! Was blockiert da? Kommen!",
            $"Zentrale an Wagen {sw}, dein Punkt klebt vor {stop} fest! Wenn da Stau ist, melde das gefälligst selbst! Kommen!"
        )
    };

    // =========================================================================
    // 7. WARNBLINKER IM STAND (15 Varianten)
    // =========================================================================
    public static string HazardLights(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Wir sehen deinen Warnblinker im Stand bei {stop}. Alles okay bei dir, oder sollen wir dir den Werkstattwagen schicken? Kommen.",
            $"Hey Wagen {sw}, dein Warnblinker blinkt bei {stop}. Brauchst du Unterstützung oder lässt du nur kurz jemanden vorbei? Kommen.",
            $"Wagen {sw}, kurze Nachfrage von der Zentrale {map}: Warnblinker aktiv bei {stop}. Alles unter Kontrolle? Kommen.",
            $"Leitstelle an Wagen {sw}. Ich seh hier Warnblinker im Bereich {stop} – brauchst du Hilfe oder einen Ersatzbus? Meld dich ruhig kurz, kommen.",
            $"Wagen {sw}, Warnblinker an bei {stop}. Sag einfach Bescheid, wenn wir den Servicewagen losschicken sollen, kommen."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Warnblinker im Stand bei {stop} – hast du eine Panne? Ich muss sofort wissen, ob wir einen Ersatzwagen rausschicken müssen! Kommen!",
            $"Zentrale an Wagen {sw}: Warnblinker bei {stop} registriert! Brauchst du Werkstatt oder Polizei? Bitte sofort melden, kommen!",
            $"Wagen {sw}, warum ist der Warnblinker bei {stop} an? Bleibst du liegen oder geht es gleich weiter? Kommen!",
            $"Leitstelle {map} an Wagen {sw}, Warnblinker-Alarm bei {stop}! Gib mir fix Status – fällt der Kurs aus? Kommen!",
            $"Achtung Wagen {sw}, Warnblinker aktiv bei {stop}. Kurz melden: Panne, Notfall oder alles harmlos? Kommen!"
        ),
        _ => Pick(
            $"Wagen {sw}, jetzt auch noch Warnblinker bei {stop}? Sag mir bitte nicht, dass der Bus jetzt liegen bleibt! Was ist los? Kommen!",
            $"Leitstelle {map} an Wagen {sw}! Warnblinker im Stand bei {stop} – hast du den Karren kaputt gemacht oder was? Meld dich sofort! Kommen!",
            $"Wagen {sw}, was blinkt da bei {stop} schon wieder rum? Wenn du liegen bleibst, sag das sofort, ich hab keinen Ersatzfahrer zum Verschenken! Kommen!",
            $"Zentrale an Wagen {sw}! Warnblinker an bei {stop} – ich hoffe sehr, das ist nichts Ernstes! Status, jetzt! Kommen!",
            $"Oh Mann, Wagen {sw}, Warnblinker bei {stop}… fehlt mir heute gerade noch! Brauchst du den Abschlepper oder fährst du gleich weiter? Kommen!"
        )
    };

    // =========================================================================
    // 8. VOLLBREMSUNG (15 Varianten)
    // =========================================================================
    public static string ExtremeBrake(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Unser System hat gerade eine starke Bremsung bei {stop} gemeldet. Ist bei dir und den Fahrgästen alles heil geblieben? Kommen.",
            $"Hey Wagen {sw}, das war ja eine ordentliche Gefahrenbremsung bei {stop}! Hat dir jemand die Vorfahrt genommen? Alle unverletzt im Bus? Kommen.",
            $"Wagen {sw}, kurze Sicherheitsfrage von der Zentrale: Starke Vollbremsung bei {stop}. Geht es dir und deinen Fahrgästen gut? Kommen.",
            $"Leitstelle an Wagen {sw}. Puh, heftiges Bremsmanöver bei {stop} – ich hoffe, alle sitzen noch auf ihren Plätzen! Kurz quittieren, kommen.",
            $"Wagen {sw}, System meldet Vollbremsung im Bereich {stop}. Alles in Ordnung bei dir? Kurz durchatmen und melden, kommen."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Achtung Wagen {sw}, Leitstelle {map}! Vollbremsung bei {stop} im System! Sind Fahrgäste gestürzt oder verletzt? Brauchst du einen Rettungswagen? Sofort melden, kommen!",
            $"Wagen {sw}, Gefahrenbremsung bei {stop}! Bitte sofort prüfen, ob hinten alle unverletzt sind und mir Bescheid geben! Kommen!",
            $"Zentrale {map} an Wagen {sw}, harter Bremseingriff bei {stop} registriert! Alles okay an Bord oder Notarzt nötig? Kommen!",
            $"Wagen {sw}, dein Telemetrie-Alarm schlägt wegen Vollbremsung bei {stop} an! Kurz Status: alle heil? Kommen!",
            $"Leitstelle an Wagen {sw}! Starke Bremsung bei {stop} – sag mir sofort, ob es Verletzte gibt! Kommen!"
        ),
        _ => Pick(
            $"Wagen {sw}, Leitstelle {map}. Vollbremsung bei {stop} gemeldet. Kurze Rückmeldung: Ist jemand im Bus verletzt? Kommen.",
            $"Zentrale an Wagen {sw}, harter Bremseingriff bei {stop} im System. Alles in Ordnung bei den Fahrgästen? Kommen.",
            $"Wagen {sw}, Telemetrie zeigt eine starke Bremsung bei {stop}. Bitte sofort prüfen, ob alle unverletzt sind. Kommen.",
            $"Leitstelle {map} an Wagen {sw}. Vollbremsung bei {stop} – brauch ich einen Rettungswagen oder geht es weiter? Kommen.",
            $"Wagen {sw}, extreme Bremsung bei {stop} registriert. Gib mir bitte kurz Status von den Fahrgästen. Kommen."
        )
    };

    // =========================================================================
    // 9. UNFALL / KOLLISION (15 Varianten)
    // =========================================================================
    public static string Accident(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Achtung, Leitstelle {map} an Wagen {sw}! Unser System meldet eine Kollision im Bereich {stop}. Erstmal tief durchatmen – bist du okay und sind alle Fahrgäste unverletzt? Kommen!",
            $"Wagen {sw}, hier Zentrale {map}. Wir haben gerade eine Unfallmeldung bei {stop} reinbekommen. Bitte Warnblinker an, ruhig bleiben und sofort melden, ob Hilfe nötig ist! Kommen!",
            $"Leitstelle an Wagen {sw}, Kollisions-Alarm bei {stop}! Geht es dir gut? Sollen wir Polizei oder Rettungsdienst schicken? Kommen!",
            $"Wagen {sw}, ich sehe eine Unfallmeldung im Bereich {stop}. Sicher bitte die Stelle ab und gib mir kurz durch, was passiert ist. Kommen!",
            $"Dringend an Wagen {sw}: Kollision bei {stop} erkannt. Alles okay bei dir und den Fahrgästen? Wir sind sofort für dich da, kommen!"
        ),
        DispatcherMood.Gestresst => Pick(
            $"NOTRUF! Leitstelle {map} an Wagen {sw}! Kollision bei {stop} gemeldet! Sofort Warnblinker an – gibt es Verletzte? Polizei und Einsatzleitung stehen auf Abruf, kommen!",
            $"Wagen {sw}, Unfall-Alarm bei {stop}! Sofort melden: Personenschaden ja oder nein? Wir schicken direkt die Einsatzleitung raus, kommen!",
            $"Zentrale {map} an Wagen {sw}! Kollision im Bereich {stop}! Alle anderen Kanäle sind gesperrt – gib mir sofort Lagebericht! Kommen!",
            $"Achtung Wagen {sw}, dein Bus meldet einen Unfall bei {stop}! Sofort anhalten, absichern und melden, ob Rettungswagen benötigt wird! Kommen!",
            $"Leitstelle {map}, höchste Priorität an Wagen {sw}! Unfall bei {stop} – bitte sofort melden, ist jemand verletzt? Kommen!"
        ),
        _ => Pick(
            $"Wagen {sw}, das darf doch nicht wahr sein! Kollision bei {stop}! Sofort anhalten, Warnblinker rein – ist jemand verletzt? Meld dich sofort, kommen!",
            $"Leitstelle {map} an Wagen {sw}! Du hast bei {stop} gerade einen Unfall gebaut! Warnblinker an, Unfallstelle sichern und sofort sagen, ob wir Polizei und Rettung brauchen! Kommen!",
            $"Um Himmels willen, Wagen {sw}, Kollision bei {stop}! Die Versicherung wird sich freuen… Aber erstmal das Wichtigste: sind alle unverletzt? Sofort antworten, kommen!",
            $"Wagen {sw}, Unfall-Alarm bei {stop}! Stehen bleiben, nichts anfassen, Warnblinker an! Brauchst du Polizei und Krankenwagen? Kommen!",
            $"Zentrale {map} an Wagen {sw}! Es hat gekracht bei {stop}! Ich hoffe wirklich, es ist nur Blechschaden – Status sofort, kommen!"
        )
    };

    // =========================================================================
    // 10. SACHSCHADEN / STREIFSCHADEN (15 Varianten)
    // =========================================================================
    public static string PropertyDamage(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Wir haben gerade eine kleine Kontakt-Meldung bei {stop} bekommen. Bordstein oder Schild gestreift? Alles fahrbereit bei dir? Kommen.",
            $"Hey Wagen {sw}, kurzer Hinweis: leichtes Kontakt-Signal bei {stop}. Spiegel noch dran und alles heil? Kommen.",
            $"Wagen {sw}, das System meldet einen kleinen Streifschaden bei {stop}. Kannst du sicher weiterfahren? Kommen.",
            $"Leitstelle an Wagen {sw}, kleine Rempler-Meldung im Bereich {stop}. Schau kurz im Spiegel, ob alles dran ist, und meld dich kurz. Kommen.",
            $"Wagen {sw}, leichter Sachschaden bei {stop} registriert. Alles okay am Fahrzeug? Kommen."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Kontakt-Meldung bei {stop} – ist der Bus noch fahrbereit oder müssen wir tauschen? Kurz melden, kommen!",
            $"Zentrale an Wagen {sw}: Sachschaden bei {stop} gemeldet! Spiegel ab oder nur gestreift? Gib mir fix Bescheid, kommen!",
            $"Wagen {sw}, Sachschaden-Alarm bei {stop}! Bitte kurz prüfen, ob Teile auf der Straße liegen und ob du weiterfahren kannst! Kommen!",
            $"Leitstelle {map} an Wagen {sw}, kleine Kollision mit Gegenstand bei {stop}. Alles verkehrssicher? Kommen!",
            $"Wagen {sw}, Sachschaden bei {stop} im System – bitte sofort melden, ob der Bus weiter im Einsatz bleiben kann! Kommen!"
        ),
        _ => Pick(
            $"Wagen {sw}, sag mal, nimmst du bei {stop} gerade die ganze Straßenbeleuchtung mit? Sachschaden gemeldet – ist der Bus noch heil? Kommen!",
            $"Leitstelle {map} an Wagen {sw}! Schon wieder ein Kratzer bei {stop}? Die Werkstatt dreht langsam durch! Kannst du wenigstens weiterfahren? Kommen!",
            $"Wagen {sw}, die Poller bei {stop} gehören der Stadt und nicht an deinen Kotflügel! Alles noch dran am Bus? Kommen!",
            $"Zentrale an Wagen {sw}: Sachschaden bei {stop}! Pass doch mal beim Ausschwenken auf! Bist du noch fahrbereit? Kommen!",
            $"Wagen {sw}, der Spiegel kostet ein Vermögen! Kontakt-Meldung bei {stop} – melde sofort, ob was kaputt ist! Kommen!"
        )
    };

    // =========================================================================
    // 11. HOHES FAHRGASTAUFKOMMEN – HAUPT-HALTESTELLE (KAMERA, 15 Varianten)
    // =========================================================================
    public static string CrowdedMainHub(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Wir sehen hier über die Haltestellen-Kamera an {stop} gerade richtig viel Betrieb. Ganz ruhig einfahren und entspannt einsteigen lassen, Ende.",
            $"Kurzer Hinweis für Wagen {sw}: Auf der Kamera am Knotenpunkt {stop} wartet aktuell eine größere Gruppe. Bitte alle Türen freigeben, Ende.",
            $"Hey Wagen {sw}, an {stop} ist laut unserer Videoüberwachung ordentlich was los. Plan dir beim Einstieg einfach ein bisschen mehr Zeit ein, Ende.",
            $"Leitstelle {map} an Wagen {sw}. Die Kamera an {stop} zeigt heute vollen Bahnsteig. Bitte sauber an den Bordstein fahren, danke dir! Ende.",
            $"Info aus der Zentrale an Wagen {sw}: Über die Kamera sehen wir an {stop} hohen Andrang. Ruhig bleiben und Fahrgäste nach hinten durchbitten, Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Auf der Kamera an {stop} ist der Bahnsteig rappelvoll! Bitte zügig abfertigen und alle Türen auf, sonst verlieren wir Zeit! Ende.",
            $"Achtung Wagen {sw}: Videoüberwachung an {stop} zeigt massiven Andrang! Sofort alle Türen freigeben und Fahrgäste durchwinken! Ende.",
            $"Zentrale an Wagen {sw}, an {stop} staut es sich auf dem Gehweg laut Kamera! Schau, dass du schnell alle reinbekommst! Ende.",
            $"Wagen {sw}, kurzer Hinweis: Kamera an {stop} meldet extrem viele Wartende. Halte dich bereit und zügig abfertigen, Ende.",
            $"Leitstelle {map} an Wagen {sw}! Riesen-Gruppe auf der Kamera bei {stop} – mach die Kiste auf und sieh zu, dass du wieder pünktlich wegkommst! Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, schau mal zu – auf der Kamera an {stop} steht gefühlt die halbe Stadt! Alle Türen auf und nicht trödeln beim Einsteigen! Ende.",
            $"Leitstelle {map} an Wagen {sw}! Laut Videoüberwachung ist an {stop} die Hölle los. Mach denen klar, dass sie durchgehen sollen, sonst stehen wir morgen noch da! Ende.",
            $"Wagen {sw}, an {stop} stapeln sich laut Kamera die Fahrgäste. Fahr vernünftig ran, sonst meckern wieder alle! Ende.",
            $"Zentrale an Wagen {sw}: Vollbetrieb auf der Kamera bei {stop}! Zügig einladen und keine Zeit vertrödeln! Ende.",
            $"Wagen {sw}, über unsere Kamera an {stop} sieht das nach Rushhour aus. Alle Türen aufreißen und zackig weiter! Ende."
        )
    };

    // =========================================================================
    // 12. HOHES FAHRGASTAUFKOMMEN – NEBEN-HALTESTELLE (GEGENKURS, 15 Varianten)
    // =========================================================================
    public static string CrowdedSideStop(DispatcherMood mood, string map, string sw, string stop) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Ein Kollege aus der Gegenrichtung hat gerade gemeldet, dass an {stop} ungewöhnlich viel los ist. Plan beim Einstieg lieber eine Minute mehr ein. Ende.",
            $"Kurze Info an Wagen {sw}: Laut Meldung vom Gegenkurs wartet an {stop} gerade eine größere Gruppe Fahrgäste. Ganz ruhig anfahren, Ende.",
            $"Hey Wagen {sw}, der entgegenkommende Kollege hat durchgegeben, dass an {stop} heute eine Schulklasse oder größere Gruppe steht. Nur damit du vorgewarnt bist, Ende.",
            $"Leitstelle {map} an Wagen {sw}. Ein Kollege im Gegenverkehr meinte eben, an {stop} sei es richtig voll. Entspannt einsteigen lassen, Ende.",
            $"Info für Wagen {sw}: Vom Gegenkurs kam gerade der Tipp, dass an {stop} ordentlich Fahrgäste warten. Gute Fahrt, Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Gegenkurs meldet gerade eine riesige Gruppe an {stop}! Bitte zügig abfertigen, damit wir keine Verspätung einfahren! Ende.",
            $"Achtung Wagen {sw}: Kollege aus der Gegenrichtung funkt, dass {stop} komplett überfüllt ist! Alle Türen freigeben und fix weiter! Ende.",
            $"Zentrale an Wagen {sw}, laut Gegenkurs steht an {stop} alles voll mit Fahrgästen. Mach schnell, der Takt ist heute eng! Ende.",
            $"Wagen {sw}, Gegenkurs warnt vor hohem Andrang an {stop}! Zügig einladen und dranbleiben! Ende.",
            $"Leitstelle {map} an Wagen {sw}: Meldung aus der Gegenrichtung – an {stop} ist gerade Stoßzeit. Bitte schnell abwickeln, Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, der Kollege aus der Gegenrichtung sagt gerade, an {stop} stehen sie Schlange. Also nicht träumen, alle rein und weiter! Ende.",
            $"Leitstelle {map} an Wagen {sw}! Laut Gegenkurs ist an {stop} richtig was los – sorg dafür, dass die Leute durchgehen und nicht vorne im Türbereich kleben! Ende.",
            $"Wagen {sw}, Gegenkurs meldet volle Haltestelle bei {stop}. Zügig abfertigen, ich will deswegen keine minus fünf Minuten sehen! Ende.",
            $"Zentrale an Wagen {sw}: Große Gruppe an {stop} laut Gegenrichtung. Zackig einsteigen lassen und weiter! Ende.",
            $"Wagen {sw}, an {stop} wartet laut Gegenkurs eine halbe Völkerwanderung. Mach hinne, Ende."
        )
    };

    // =========================================================================
    // 13. VOLLER BUS >= 20 FAHRGÄSTE (15 Varianten)
    // =========================================================================
    public static string FullBus(DispatcherMood mood, string map, string sw, string line) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Dein Bus auf der {line} ist gerade richtig gut gefüllt. Bitte die Fahrgäste freundlich bitten, weiter durchzugehen. Ende.",
            $"Hey Wagen {sw}, volles Haus auf der {line}! Denk dran, alle Türen zum Ausstieg freizugeben, dann läuft's am entspanntesten. Ende.",
            $"Wagen {sw}, hohe Auslastung auf Linie {line} im System. Danke, dass du die ganze Truppe sicher durch die Stadt bringst! Ende.",
            $"Leitstelle an Wagen {sw}: Gut besetzter Bus heute auf der {line}. Bitte besonders sanft bremsen, damit alle Stehplätze sicher bleiben. Ende.",
            $"Info an Wagen {sw}: Dein Fahrzeug ist stark ausgelastet. Ruhig über Mikro kurz bitten, die Kinderwagenfläche freizuhalten, Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Dein Bus auf der {line} ist am Limit! Bitte alle Türen öffnen und Leute nach hinten durchschieben, sonst kommen wir nicht weg! Ende.",
            $"Zentrale an Wagen {sw}: Sehr hohe Auslastung auf der {line}! Falls du niemanden mehr reinbekommst, sofort melden – wir schauen nach einem Verstärker! Kommen.",
            $"Wagen {sw}, dein Fahrgastzähler schlägt aus! Bitte konsequent alle Türen freigeben, sonst kostet jeder Halt eine Minute! Ende.",
            $"Leitstelle {map} an Wagen {sw}, voller Bus auf der {line}! Zügig abfertigen und Lichtschranken im Blick behalten! Ende.",
            $"Wagen {sw}, maximale Auslastung erreicht – wenn's zu voll wird, direkt durchfunken! Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, deine Kiste ist rappelvoll auf der {line}! Sag den Leuten mal deutlich, sie sollen nach hinten durchgehen und nicht die Tür blockieren! Ende.",
            $"Leitstelle {map} an Wagen {sw}! Bei der Auslastung auf der {line} bloß keine ruppigen Bremsungen – sonst haben wir gleich die nächste Beschwerde! Ende.",
            $"Wagen {sw}, volles Haus! Alle Türen aufreißen und die Leute raus- und reinscheuchen, wir haben keinen ganzen Tag Zeit! Ende.",
            $"Zentrale an Wagen {sw}: Dein Bus platzt aus allen Nähten auf der {line}. Fahr vernünftig und bleib im Takt! Ende.",
            $"Wagen {sw}, hohe Auslastung – mach deinen Fahrgästen klar, dass der hintere Teil vom Bus auch noch mitfährt! Ende."
        )
    };

    // =========================================================================
    // 14. REGEN / GLÄTTE (15 Varianten)
    // =========================================================================
    public static string RainWarning(DispatcherMood mood, string map, string sw, string line) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Achtung an alle Wagen auf Linie {line}, insbesondere Wagen {sw}. Es fängt an zu regnen – bitte vorsichtig bremsen und anfahren, die Straßen werden schmierig. Ende.",
            $"Leitstelle {map} an Wagen {sw}. Schmuddelwetter zieht auf! Denk an längeren Bremsweg auf dem nassen Asphalt und komm gut durch. Ende.",
            $"Hey Wagen {sw}, es regnet draußen. Mach ganz in Ruhe, bei Nässe zählt Sicherheit doppelt. Gute Fahrt, Ende.",
            $"Allgemeiner Hinweis der Zentrale {map} für Wagen {sw}: Durch den einsetzenden Regen besteht Rutschgefahr, besonders auf Kopfsteinpflaster und Zebrastreifen. Ende.",
            $"Wagen {sw}, Scheibenwischer an und Fuß leicht vom Gas – bei dem Regen werden die Kurven auf der {line} schnell rutschig. Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wichtige Durchsage an Wagen {sw}! Starker Regen auf der {line} – der ganze Stadtverkehr bricht gleich wieder zusammen! Vorsichtig fahren und Verzögerungen melden! Ende.",
            $"Leitstelle {map} an alle Wagen, auch Wagen {sw}: Rutschige Fahrbahn durch Regen! Bitte Abstand verdoppeln, wir können uns heute keinen Unfall leisten! Ende.",
            $"Achtung Wagen {sw}, Nässe auf der Strecke! Bei Regen drängen die Fahrgäste alle gleichzeitig in den Bus – vorsichtig an die Haltestellen ranfahren! Ende.",
            $"Zentrale an Wagen {sw}: Regenwarnung aktiv! Bremsweg beachten und Ruhe bewahren, auch wenn der Verkehr zäh wird! Ende.",
            $"Wagen {sw}, Wetterumschwung auf der {line} – bitte vorsichtig in den Kurven, ich brauch heute alle Busse heil zurück im Depot! Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, es regnet – also tu mir einen Gefallen und fahr jetzt bloß nicht wie auf trockener Rennstrecke! Abstand halten! Ende.",
            $"Leitstelle {map} an Wagen {sw}! Nasse Straßen auf der {line}! Wenn jetzt einer ins Rutschen kommt, flippt der Betriebsleiter aus – also vorsichtig! Ende.",
            $"Achtung Wagen {sw}, Regen! Brems rechtzeitig vor den Haltestellen, sonst spritzt du wieder die halbe Warteschlange nass! Ende.",
            $"Zentrale an Wagen {sw}: Nässe und Schmierfilm auf dem Asphalt! Runter vom Gas, wir brauchen heute keine Blechschäden! Ende.",
            $"Wagen {sw}, es schüttet! Fahr mit Hirn und Abstand, Ende."
        )
    };

    // =========================================================================
    // 15. AKKU / TANK NIEDRIG (15 Varianten)
    // =========================================================================
    public static string LowEnergy(DispatcherMood mood, string map, string sw, string pctTxt) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Dein Energie-Stand liegt {pctTxt}. Bitte nach dieser Runde ganz in Ruhe zum Betriebshof einrücken und an die Säule hängen. Kommen.",
            $"Hey Wagen {sw}, kleine Erinnerung: dein Akku bzw. Tank ist {pctTxt}. Fahr die Runde sauber zu Ende und dann ab zum Laden ins Depot. Ende.",
            $"Wagen {sw}, wir sehen hier niedrigen Energie-Stand, aktuell {pctTxt}. Wir planen dich nach der Tour direkt zum Nachladen ein. Kommen.",
            $"Leitstelle an Wagen {sw}: Energie-Reserve {pctTxt}. Heizung und Klima vielleicht eine Stufe runter, dann kommst du locker bis zum Hof. Ende.",
            $"Info an Wagen {sw}, Ladestand {pctTxt}. Nach Endhaltestelle bitte direkt zum Betriebshof fahren, danke dir! Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Achtung Wagen {sw}, Leitstelle {map}! Dein Energie-Stand ist {pctTxt}! Bloß nicht liegen bleiben – direkt nach dieser Fahrt einrücken! Kommen!",
            $"Wagen {sw}, Warnlampe im System: Energie {pctTxt}! Schau, dass du noch bis zum Betriebshof kommst, ich hab gerade keinen Abschlepper frei! Kommen!",
            $"Zentrale an Wagen {sw}: Kritischer Stand, {pctTxt}! Bitte stromsparend fahren und nach der Runde sofort an den Lader! Ende.",
            $"Wagen {sw}, dein Fahrzeug meldet niedrige Reserve, {pctTxt}! Gib sofort Bescheid, falls es nicht mehr bis zum Ziel reicht! Kommen!",
            $"Leitstelle {map} an Wagen {sw}! Akku-Warnung aktiv, {pctTxt} – nach der Tour ohne Umwege ins Depot! Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, hast du vergessen zu laden oder was? Dein Stand ist {pctTxt}! Wenn du mir mitten auf der Kreuzung stehen bleibst, schiebst du selbst! Sofort nach der Runde einrücken! Kommen!",
            $"Leitstelle {map} an Wagen {sw}! Energie {pctTxt} – das hättest du auch mal früher sehen können! Nach dieser Tour direkt an die Ladesäule! Ende.",
            $"Wagen {sw}, dein Bus läuft auf dem letzten Tropfen, {pctTxt}! Fahr bloß sparsam und komm heil auf den Hof! Ende.",
            $"Zentrale an Wagen {sw}: Reserve-Alarm, {pctTxt}! Keine Extra-Runden mehr, sofort danach einrücken, verstanden? Kommen!",
            $"Oh Mann, Wagen {sw}, schon wieder ein leerer Bus – {pctTxt}! Direkt nach Endhaltestelle ins Depot, Ende."
        )
    };

    // =========================================================================
    // 16. SPORTLICHES TEMPO >= 75 KM/H (15 Varianten)
    // =========================================================================
    public static string Speeding(DispatcherMood mood, string map, string sw, string line) => mood switch
    {
        DispatcherMood.Entspannt => Pick(
            $"Leitstelle {map} an Wagen {sw}. Unser GPS zeigt gerade ein sehr sportliches Tempo auf der {line}. Denk dran, die Blitzer schlafen nicht – lieber entspannt ankommen! Ende.",
            $"Haha, Wagen {sw}, hast du Rückenwind auf der {line}? Nimm den Fuß mal ein bisschen vom Gas, die Fahrgäste wollen noch die Aussicht genießen. Ende.",
            $"Hey Wagen {sw}, du fliegst ja förmlich über den Asphalt! Bitte etwas Tempo rausnehmen, wir fahren Linienbus und keinen ICE. Ende.",
            $"Kurzer Schmunzler aus der Leitstelle {map} an Wagen {sw}: Dein Tacho kratzt am Tiefflug. Mach ein bisschen langsamer, Kollege! Ende.",
            $"Wagen {sw}, schönes Tempo, aber denk an deinen Führerschein – ein bisschen ruhiger auf der {line}, Ende."
        ),
        DispatcherMood.Gestresst => Pick(
            $"Wagen {sw}, Leitstelle {map}! Tempo raus auf der {line}! Wenn dich jetzt ein Blitzer erwischt, hab ich den ganzen Papierkram auf dem Tisch! Ende.",
            $"Achtung Wagen {sw}, du bist deutlich zu schnell unterwegs! Sofort Geschwindigkeit drosseln, Sicherheit geht vor Fahrplan! Ende.",
            $"Zentrale an Wagen {sw}: GPS-Geschwindigkeitswarnung auf der {line}! Bitte sofort vom Gas gehen! Ende.",
            $"Wagen {sw}, wir sehen hier überhöhte Geschwindigkeit! Reiß dich zusammen, wir brauchen keinen Unfall! Ende.",
            $"Leitstelle {map} an Wagen {sw}! Runter vom Gas – zu schnell fahren holt dir nichts rein, wenn du im Graben landest! Ende."
        ),
        _ => Pick(
            $"Wagen {sw}, Leitstelle {map}. Dein Tempo auf der {line} ist deutlich über dem Limit. Bitte sofort Fuß vom Gas. Ende.",
            $"Zentrale an Wagen {sw}. GPS meldet zu hohes Tempo auf der {line}, bitte ans Tempolimit halten. Ende.",
            $"Wagen {sw}, bitte Tempo rausnehmen auf der {line}, sonst gibt es noch ein Blitzerfoto. Ende.",
            $"Leitstelle {map} an Wagen {sw}. Überhöhte Geschwindigkeit im System, bitte wieder ruhig im Limit fahren. Ende.",
            $"Zentrale {map} an Wagen {sw}. Bitte sofort Geschwindigkeit drosseln auf der {line}. Ende."
        )
    };

    // =========================================================================
    // 17. LIVE-EVENTS: JE 10 VARIANTEN PRO EVENT-TYP! (70 Sprüche!)
    // =========================================================================
    public static string LiveEvent(string evType, string map, string sw, string line, string loc) => evType switch
    {
        "feuer" => Pick(
            $"Achtung an alle Wagen auf Linie {line}, insbesondere Wagen {sw}. Aktueller Feuerwehreinsatz {loc}. Bitte langsam vorbeifahren, Einsatzkräfte haben Vorrang. Ende.",
            $"Leitstelle {map} an Wagen {sw}. Die Feuerwehr ist gerade {loc} im Großeinsatz. Rechne mit Schläuchen auf der Straße und Absperrungen. Ende.",
            $"Wichtige Durchsage für Wagen {sw}: Brandmeldung {loc}, mehrere Löschfahrzeuge vor Ort. Bitte extrem vorsichtig passieren und Rettungsgasse freihalten. Ende.",
            $"Zentrale {map} an alle Linien, auch Wagen {sw}: Rauch und Feuerwehr-Absperrung {loc}. Bitte Fenster und Lüftung kurz schließen, falls es qualmt. Ende.",
            $"Wagen {sw}, wir haben gerade die Info von der Feuerwehr bekommen: Einsatzstelle {loc}. Langsam fahren und auf Einweiser achten. Ende.",
            $"Achtung Wagen {sw}, Feuerwehreinsatz {loc} auf deiner Strecke! Bitte nicht hupen, Einsatzfahrzeuge jederzeit durchlassen. Ende.",
            $"Leitstelle {map} an Wagen {sw}: Löschzug blockiert teilweise die Spur {loc}. Leichte Verspätung ist komplett eingeplant, Sicherheit geht vor. Ende.",
            $"Kurze Warnung an Wagen {sw}: {loc} brennt es aktuell, Feuerwehr sperrt teilweise ab. Bitte vorsichtig vorbeischleichen. Ende.",
            $"Verkehrsmeldung für Linie {line}, Wagen {sw}: Blaulicht-Einsatz der Feuerwehr {loc}. Bitte Abstand halten und langsam passieren. Ende.",
            $"Wagen {sw}, hier Leitstelle {map}. {loc} ist die Feuerwehr im Einsatz, Schaulustige stehen teilweise auf der Fahrbahn – bitte besonders aufpassen! Ende."
        ),
        "polizei" => Pick(
            $"Leitstelle {map} an Wagen {sw}. Polizeieinsatz {loc} gemeldet, bitte mit Verzögerungen und Absperrungen rechnen. Ende.",
            $"Achtung Wagen {sw}: Die Polizei regelt gerade den Verkehr {loc}. Bitte den Handzeichen der Beamten genau folgen. Ende.",
            $"Zentrale {map} an Wagen {sw}. Größerer Polizeieinsatz {loc}, mehrere Streifenwagen auf der Spur. Langsam vorbeifahren, Ende.",
            $"Kurze Info für Linie {line}, Wagen {sw}: Polizei-Kontrolle und Sperrung {loc}. Plan ein paar Minuten extra ein. Ende.",
            $"Wagen {sw}, hier Leitstelle {map}. {loc} ist die Polizei im Einsatz – bitte besonders vorsichtig einfädeln. Ende.",
            $"Verkehrswarnung an Wagen {sw}: Polizeifahrzeuge blockieren teilweise die rechte Spur {loc}. Ruhig bleiben und vorsichtig vorbei. Ende.",
            $"Leitstelle an Wagen {sw}: Einsatz der Landespolizei {loc}. Bitte nicht drängeln und Anweisungen vor Ort beachten. Ende.",
            $"Achtung alle Wagen auf der {line}, auch Wagen {sw}: Blaulicht-Einsatz der Polizei {loc}. Leichte Verzögerung ist vermerkt. Ende.",
            $"Wagen {sw}, wir haben eine Polizeimeldung für den Bereich {loc} reinbekommen. Bitte besonders aufmerksam fahren. Ende.",
            $"Zentrale {map} an Wagen {sw}: Polizei sichert aktuell eine Einsatzstelle {loc}. Bitte Tempo deutlich reduzieren, Ende."
        ),
        "baustelle" => Pick(
            $"Wichtige Verkehrsinfo für Wagen {sw}: Neue Baustelle {loc}. Bitte vorsichtig einfädeln, leichte Verspätung ist eingeplant. Ende.",
            $"Leitstelle {map} an Wagen {sw}. {loc} wurde gerade eine Tagesbaustelle eingerichtet – enges Durchkommen für große Busse! Ende.",
            $"Achtung Wagen {sw}: Straßenbauarbeiten {loc}, eine Spur ist gesperrt. Bitte auf entgegenkommende Fahrzeuge achten. Ende.",
            $"Zentrale {map} an Linie {line}, Wagen {sw}: Baustellen-Engstelle {loc}. Pass beim Ausschwenken auf die Absperrbaken auf! Ende.",
            $"Kurze Warnung an Wagen {sw}: {loc} stehen Bagger und Baustellen-Ampel. Rechne mit zwo bis drei Minuten Rückstau. Ende.",
            $"Wagen {sw}, frische Baustellen-Meldung {loc}. Fahr da bitte ganz in Ruhe durch, wir haben das im Fahrplan auf dem Schirm. Ende.",
            $"Leitstelle an Wagen {sw}: Tiefbauarbeiten {loc} mit verschwenkter Fahrspur. Spiegel im Auge behalten! Ende.",
            $"Info an alle Wagen, insbesondere Wagen {sw}: Wanderbaustelle {loc}, bitte rechtzeitig einordnen. Ende.",
            $"Wagen {sw}, {loc} ist die Fahrbahn wegen Bauarbeiten verengt. Bitte besonders vorsichtig an den Arbeitern vorbeifahren. Ende.",
            $"Verkehrsmeldung der Zentrale {map} für Wagen {sw}: Baustelle {loc} sorgt aktuell für zähen Verkehr. Ruhig bleiben, Ende."
        ),
        "unfall" => Pick(
            $"Achtung Wagen {sw}, Verkehrsunfall {loc} gemeldet. Bitte besonders aufmerksam fahren und Rettungsgasse freihalten. Ende.",
            $"Leitstelle {map} an Wagen {sw}. {loc} hat es gerade gekracht, mehrere PKW blockieren die Spur. Vorsichtig vorbeifahren, Ende.",
            $"Wichtige Warnung für Linie {line}, Wagen {sw}: Unfallstelle {loc} noch nicht geräumt. Bitte auf Trümmerteile auf der Fahrbahn achten! Ende.",
            $"Zentrale {map} an Wagen {sw}: Verkehrsunfall {loc} mit Rückstau. Verzögerung ist im System vermerkt, komm sicher durch. Ende.",
            $"Wagen {sw}, wir haben eine frische Unfallmeldung {loc}. Polizei und Abschlepper sind unterwegs, bitte langsam passieren. Ende.",
            $"Achtung alle Busse auf der {line}, auch Wagen {sw}: Auffahrunfall {loc}, Spur ist stark verengt. Bitte vorsichtig vorbei! Ende.",
            $"Leitstelle an Wagen {sw}: Blechschaden zwischen zwei PKW {loc}. Bitte nicht gaffen und zügig aber sicher vorbeifahren. Ende.",
            $"Kurze Verkehrsinfo für Wagen {sw}: Unfall {loc} blockiert die Abbiegespur. Plan ein paar Minuten Puffer ein, Ende.",
            $"Wagen {sw}, {loc} ist gerade ein Unfall passiert. Rechne mit abrupt bremsenden Autos vor dir! Ende.",
            $"Zentrale {map} an Wagen {sw}: Unfallstelle {loc}, Rettungskräfte fahren an – bitte sofort Platz machen, wenn Blaulicht kommt! Ende."
        ),
        "rettung" => Pick(
            $"Leitstelle {map} an Wagen {sw}. Rettungseinsatz {loc}, bitte langsam vorbeifahren. Ende.",
            $"Achtung Wagen {sw}: Rettungswagen und Notarzt stehen {loc} auf der Fahrbahn. Bitte vorsichtig passieren und Platz lassen. Ende.",
            $"Zentrale {map} an Wagen {sw}. Medizinischer Notfall {loc}, Einsatzkräfte sind vor Ort. Bitte nicht hupen und langsam vorbei. Ende.",
            $"Kurze Info für Linie {line}, Wagen {sw}: Krankenwagen blockiert teilweise die Haltebucht {loc}. Bitte vorsichtig daneben halten, falls nötig. Ende.",
            $"Wagen {sw}, Rettungseinsatz {loc} gemeldet. Bitte besonders auf Sanitäter und Passanten auf der Straße achten! Ende.",
            $"Verkehrsmeldung an Wagen {sw}: Notarzt-Einsatzfahrzeug {loc}, bitte Rettungsgasse offen halten. Ende.",
            $"Leitstelle an Wagen {sw}: Rettungsdienst arbeitet gerade {loc}. Ruhig abwarten, falls es kurz klemmt, Ende.",
            $"Achtung Wagen {sw}, Blaulicht-Einsatz des Rettungsdienstes {loc}. Tempo runter und vorsichtig vorbei, Ende.",
            $"Zentrale {map} an alle Wagen, auch Wagen {sw}: RTW-Einsatz {loc}, leichte Verzögerung ist völlig okay. Ende.",
            $"Wagen {sw}, {loc} steht aktuell ein Rettungswagen im Einsatz. Bitte respektvoll und langsam vorbeifahren, Ende."
        ),
        "blitzer" => Pick(
            $"Kurzer Hinweis der Leitstelle {map} an Wagen {sw}: Im Bereich {loc} ist heute eine Geschwindigkeitskontrolle aktiv. Bitte genau aufs Tempo achten. Ende.",
            $"Hey Wagen {sw}, kleiner Kollegen-Tipp: {loc} steht heute ein mobiler Blitzer! Schön brav ans Limit halten, Ende.",
            $"Achtung an alle Wagen auf Linie {line}, auch Wagen {sw}: Radarfalle {loc} gemeldet. Heute bitte kein teures Passfoto machen lassen! Ende.",
            $"Zentrale {map} an Wagen {sw}: Geschwindigkeitsmessung {loc} aktiv. Fuß vom Gas und genau auf die Schilder achten, Ende.",
            $"Wagen {sw}, ein Kollege hat gerade einen Blitzer {loc} durchgegeben. Denk an deinen Geldbeutel, Ende.",
            $"Leitstelle an Wagen {sw}: Laser-Kontrolle {loc}! Bitte exakt nach Vorschrift fahren, Ende.",
            $"Kurze Info für Wagen {sw}: {loc} wird heute scharf geblitzt. Lieber eine Minute später als ein Bußgeld, Ende.",
            $"Wagen {sw}, Blitzer-Warnung {loc} – die stehen da heute richtig fies versteckt! Tempo genau einhalten, Ende.",
            $"Allgemeiner Hinweis an Linie {line}, Wagen {sw}: Mobiler Blitzeranhänger {loc} gesichtet. Schön ruhig vorbeirollen, Ende.",
            $"Leitstelle {map} an Wagen {sw}: Tempokontrolle {loc} gemeldet. Bitte sauber im Limit bleiben, gute Fahrt! Ende."
        ),
        _ => Pick(
            $"Verkehrsmeldung der Leitstelle {map} an Wagen {sw}: Aktuelle Einsatzstelle {loc}, bitte vorsichtig fahren. Ende.",
            $"Achtung Wagen {sw}: Unklare Behinderung {loc} gemeldet, bitte Tempo drosseln und aufmerksam bleiben. Ende.",
            $"Leitstelle {map} an Wagen {sw}. {loc} ist gerade eine Sperrung aktiv, bitte vorsichtig vorbeifahren. Ende.",
            $"Kurze Info für Linie {line}, Wagen {sw}: Aktuelles Ereignis {loc}, rechne mit leichten Verzögerungen. Ende.",
            $"Zentrale {map} an Wagen {sw}: Einsatzfahrzeuge {loc} gemeldet, bitte jederzeit Platz machen. Ende.",
            $"Wagen {sw}, im Bereich {loc} ist gerade außergewöhnlich viel Betrieb. Bitte vorausschauend fahren, Ende.",
            $"Leitstelle an Wagen {sw}: Verkehrsstörung {loc} im System aufgetaucht. Bitte ruhig bleiben und sicher passieren, Ende.",
            $"Achtung Wagen {sw}, wir haben eine Live-Meldung für {loc}. Bitte besonders auf Personen auf der Fahrbahn achten! Ende.",
            $"Wagen {sw}, kleine Vorwarnung: {loc} klemmt es aktuell wegen eines Einsatzes. Alles gut, fahr vorsichtig! Ende.",
            $"Zentrale {map} an Wagen {sw}: Einsatzstelle {loc} aktiv – falls die Strecke komplett dicht ist, bitte kurz melden, kommen."
        )
    };

    // =========================================================================
    // 18. QUITTIREN (15 Varianten für KI-Fahrerstimme)
    // =========================================================================
    public static string DriverAck(string map, string sw) => Pick(
        $"Hier Wagen {sw}, verstanden, danke Leitstelle. Ende.",
        $"Wagen {sw} hat verstanden, alles klar bei mir. Ende.",
        $"Verstanden Leitstelle, Wagen {sw} bleibt dran. Ende.",
        $"Alles klar Leitstelle {map}, Wagen {sw} meldet sich ab.",
        $"Roger Leitstelle, Wagen {sw} hat's auf dem Schirm. Ende.",
        $"Geht klar Zentrale, Wagen {sw} fährt weiter. Ende.",
        $"Danke für die Info, Leitstelle – Wagen {sw} Ende.",
        $"Wagen {sw}, alles bestens verstanden. Bis später, Ende.",
        $"Alles in Ordnung bei Wagen {sw}, danke Leitstelle. Ende.",
        $"Verstanden, Wagen {sw} kümmert sich drum. Ende.",
        $"Jawoll Leitstelle {map}, Wagen {sw} hat verstanden. Ende.",
        $"Besten Dank Zentrale, Wagen {sw} bleibt am Ball. Ende.",
        $"Klare Sache, Wagen {sw} quittiert. Ende.",
        $"Hier Wagen {sw}, alles ruhig an Bord, verstanden. Ende.",
        $"Wagen {sw} sagt danke und wünscht ruhige Schicht. Ende."
    );

    // =========================================================================
    // 19. REALISTISCHER ÖPNV-BAUKASTEN (24 Kategorien x Bausteine = 5.000+ logische Funksprüche!)
    // =========================================================================
    public static (string drv, string reply, bool replyIsColleague) AiScenario(DispatcherMood mood, string map, string sw, string line, string stop, int hour = 12, bool allowSmalltalk = true, string sw2 = "")
    {
        int cat = allowSmalltalk ? NextFromDeck(_aiDeckAll, 24) : NextFromList(_aiDeckReal, _realOpsCats);
        bool isDark = hour >= 18 || hour < 7;
        bool isSchoolHours = hour >= 7 && hour <= 15;
        bool isRushHour = (hour >= 7 && hour <= 9) || (hour >= 15 && hour <= 18);
        bool isDayShop = hour >= 8 && hour <= 19;
        bool isMorningWork = hour >= 6 && hour <= 15;
        string c2 = string.IsNullOrWhiteSpace(sw2) ? "eins sechs, null zwo" : sw2;

        string open = Pick(
            $"Wagen {sw} an Leitstelle.",
            $"Leitstelle für Wagen {sw}.",
            $"Hier Wagen {sw} auf der {line}.",
            $"Zentrale, hier Wagen {sw}.",
            $"Wagen {sw} auf Linie {line} an Zentrale.",
            $"Moin Leitstelle, Wagen {sw} hier."
        );

        string close = Pick("Kommen.", "Ende.", "Nur zur Info, kommen.", "Wollte ich kurz melden, kommen.");

        string lsAck = mood switch
        {
            DispatcherMood.Entspannt => Pick(
                $"Alles klar, {sw}, ist notiert. Ende.",
                $"Verstanden {sw}, danke für die Info. Ende.",
                $"Jo, {sw}, hab's im System. Ende.",
                $"Danke {sw}, ist vermerkt. Ende."
            ),
            DispatcherMood.Gestresst => Pick(
                $"Verstanden {sw}, ist drin – muss direkt zum nächsten Kanal. Ende.",
                $"Notiert, {sw}. Danke, Ende.",
                $"Okay {sw}, geb ich nach hinten weiter. Ende.",
                $"Alles klar {sw}, hab's auf dem Schirm. Ende."
            ),
            _ => Pick(
                $"Verstanden {sw}, ist eingetragen. Meld dich, wenn's wieder läuft. Ende.",
                $"Okay {sw}, notiert. Ende.",
                $"Hab's gehört, {sw}. Danke, Ende.",
                $"Alles klar {sw}, steht im System. Ende."
            )
        };

        string mins = Pick("zwo", "drei", "zwo bis drei", "etwa vier");

        return cat switch
        {
            // 0: Verkehrsstau / Rückstau (tageszeitabhängig)
            0 => ($"{open} {Pick($"Stehe kurz vor {stop} im Rückstau", $"Bei {stop} ist die Kreuzung komplett zu", $"Vor {stop} geht's nur im Schritttempo voran", isRushHour ? $"Ab {stop} staut sich der Berufsverkehr" : $"Ab {stop} staut sich der Verkehr ziemlich stark", $"Am Kreisverkehr bei {stop} steht gerade alles")}, kostet etwa {mins} Minuten. {close}",
                  lsAck, false),

            // 1: Volle Haltestelle / Fahrgastandrang (tageszeitabhängig)
            1 => ($"{open} {Pick(isRushHour ? $"An {stop} ist ordentlich Pendlerbetrieb" : $"An {stop} ist gerade ziemlich viel los", $"Bei {stop} ist eben ein voller Zug angekommen, Bahnsteig voll", $"An {stop} wartet eine größere Gruppe", isDayShop ? $"Bei {stop} ist starker Einkaufsverkehr" : $"An {stop} steigen gerade auffällig viele Leute ein")}, dauert {Pick("eine Minute", "zwo Minuten", "etwas")} länger. {close}",
                  Pick(lsAck, $"Verstanden {sw}, Anschlüsse behalten wir im Blick. Ende."), false),

            // 2: Falschparker / Zweite-Reihe-Parker (oft direkt unter Kollegen!)
            2 => Random.Shared.Next(2) == 0
                ? ($"Info an alle auf der {line}, hier {sw}. {Pick($"Haltebucht {stop} ist zugeparkt", $"Kurz vor {stop} steht ein Paketdienst in zweiter Reihe", $"Bei {stop} steht ein Lieferwagen im Kurvenbereich")}. {Pick("Komme kaum vorbei.", "Wird ziemlich eng.")} Kommen.",
                   $"Hier {c2}, danke dir {sw} – bin gleich hinter dir, weiß ich Bescheid. Ende.", true)
                : ($"{open} {Pick($"Haltebucht {stop} ist zugeparkt", $"Kurz vor {stop} steht ein Paketdienst in zweiter Reihe", $"Auf der Busspur vor {stop} steht ein Transporter", $"An {stop} steht ein Falschparker direkt am Bordstein")}. {Pick("Komme kaum vorbei.", "Leute müssen ein Stück weiter vorne einsteigen.")} {close}",
                   Pick($"Alles klar {sw}, ich geb's ans Ordnungsamt weiter. Ende.", lsAck), false),

            // 3: Ampelstörung / Schaltzeiten
            3 => ($"{open} {Pick($"Ampel an {stop} schaltet extrem kurz auf Grün", $"Bus-Vorrangschaltung bei {stop} reagiert nicht", $"An {stop} blinkt die Ampel nur noch gelb", $"Vor {stop} hängen wir schon die zweite Phase fest", $"Linksabbieger-Ampel bei {stop} hat eine Störung")}, kostet etwa {mins} Minuten. {close}",
                  Pick($"Danke {sw}, ich meld die Ampel bei {stop} der Verkehrsleitzentrale. Ende.", lsAck), false),

            // 4: Baustelle / Engstelle (50% Kollege hinterher antwortet direkt!)
            4 => Random.Shared.Next(2) == 0
                ? ($"Kurze Info an die Kollegen auf der {line}, hier {sw}. {Pick($"Vor {stop} ist eine enge Tagesbaustelle mit Gegenverkehr", $"Bei {stop} steht eine Baustellen-Ampel mit langer Rotphase", $"An {stop} sind Kanalarbeiten auf der rechten Spur")}. Kostet etwa zwo Minuten. Kommen.",
                   $"Danke {sw}, hier {c2} – hab's auf dem Schirm, bin gleich da. Ende.", true)
                : ($"{open} {Pick($"Vor {stop} ist eine enge Tagesbaustelle mit Gegenverkehr", $"Bei {stop} steht eine Baustellen-Ampel mit langer Rotphase", $"Kurz vor {stop} rangiert ein Baustellen-LKW über die Spur", $"Bei {stop} ist die Fahrbahn wegen Asphaltarbeiten verengt")}. {Pick("Kostet etwa zwo Minuten.", "Geht nur einspurig durch.")} {close}",
                   Pick($"Danke {sw}, ich geb's an die anderen Kurse auf der {line} raus. Ende.", lsAck), false),

            // 5: Anschluss-Sicherung -> DIREKT Kollege antwortet!
            5 => ($"An den Kollegen an {stop}, hier Wagen {sw} auf der {line}. Habe noch {Pick("mehrere Umsteiger", "einen Fahrgast mit Koffer", "zwo Umsteiger", "ein paar Leute")} für dich – kannst du kurz eine Minute warten? Kommen.",
                  Pick($"Hier Wagen {c2}, alles klar Kollege – ich steh noch an {stop} und warte die Minute auf deine Leute. Ende.",
                       $"Jo {sw}, hier {c2} – kein Problem, ich lass die Tür an {stop} noch kurz auf. Bis gleich, Ende.",
                       $"Verstanden {sw}, Wagen {c2} hält an {stop} noch kurz an. Ende."), true),

            // 6: Wendezeit / Pause / Endhaltestelle
            6 => ($"{open} Bin an {stop} angekommen und {Pick("geh kurz in die Wendezeit", "mach kurz Pause", "lüfte eben durch vor der Rückfahrt", "steh auf dem Pausenplatz")}. {close}",
                  Pick($"Alles klar {sw}, bis zur nächsten Abfahrt. Ende.",
                       $"Verstanden {sw}, erhol dich kurz. Ende."), false),

            // 7: Rollstuhl / Kinderwagen / Barrierefreiheit
            7 => ($"{open} {Pick($"An {stop} kurz Rampe für einen Rollstuhlfahrer ausgefahren", $"An {stop} sind drei Kinderwagen gleichzeitig eingestiegen", $"Bei {stop} kurz beim Einstieg mit Rollator geholfen", $"An {stop} gab's größeres Gepäck beim Einsteigen")}, {Pick("kostet eine Minute, rollt jetzt wieder", "wir fahren jetzt weiter", "alles drin")}. {close}",
                  Pick($"Alles klar {sw}, ist notiert. Ende.", lsAck), false),

            // 8: Kleine realistische Fahrzeug-Technik
            8 => ($"{open} {Pick($"Hintere Tür hat an {stop} kurz wegen Lichtschranke gezickt, nach Reset wieder okay", $"Haltewunsch-Taster an Tür zwo hakt leicht", $"Innenanzeige hat bei {stop} kurz gehangen, läuft aber wieder", $"Scheibenwischer rechts schmiert etwas")}. {Pick("Bus ist aber voll fahrbereit.", "Kein Tausch nötig, nur für die Werkstatt.", "Läuft wieder normal.")} {close}",
                  Pick($"Danke {sw}, ich trag's direkt für die Werkstatt ein. Ende.", lsAck), false),

            // 9: Kasse / Fahrscheinverkauf
            9 => ($"{open} {Pick($"An {stop} haben mehrere mit großen Scheinen gezahlt, Wechselgeld wird knapp", $"Automat nimmt bei {stop} gerade keine Münzen, verkaufe von Hand", $"An {stop} hat eine Gruppe Gruppentickets gelöst", $"Kartenleser hat bei {stop} kurz neu gebootet, geht aber wieder")}. {close}",
                  Pick($"Okay {sw}, am Depot einfach kurz Kasse nachfüllen. Ende.", lsAck), false),

            // 10: Müllabfuhr / Kehrmaschine / Langsamverkehr (tageszeitabhängig)
            10 => ($"{open} {Pick(isMorningWork ? $"Vor {stop} hängt ein Müllwagen vor mir" : $"Vor {stop} hängt ein schwerer LKW vor mir", isMorningWork ? $"Bei {stop} blockiert eine Kehrmaschine die rechte Spur" : $"Bei {stop} rangiert ein großer Transporter vor mir", $"Kurz vor {stop} fährt ein langsames Sonderfahrzeug", $"Vor {stop} zieht ein Schwertransport durch die Kurve")}, {Pick("kein Vorbeikommen hier", "nur Schritttempo", "kostet zwo Minuten")}. {close}",
                   Pick($"Alles klar {sw}, ist vermerkt. Ende.", lsAck), false),

            // 11: Gruppen / Schulverkehr (tageszeitabhängig)
            11 => ($"{open} {(isSchoolHours
                ? Pick($"An {stop} ist eine ganze Schulklasse zugestiegen", $"Nach Schulschluss an {stop} ist der Bus jetzt voll", $"Bei {stop} ist eine Wandergruppe eingestiegen", $"An {stop} ist eine Kita-Gruppe eingestiegen")
                : Pick($"An {stop} ist eine größere Gruppe nach einer Veranstaltung zugestiegen", $"Bei {stop} steigen gerade viele Abend-Besucher ein", $"An {stop} ist eine Reisegruppe mit Koffern eingestiegen"))}. {Pick("Auslastung ist hoch.", "Dauerte beim Einstieg kurz länger.", "Rollen jetzt weiter.")} {close}",
                   Pick($"Verstanden {sw}, danke für die Info. Ende.", lsAck), false),

            // 12: Realistisches Fundstück
            12 => ($"{open} Hab bei {stop} {Pick("einen vergessenen Rucksack", "einen Regenschirm", "eine Sporttasche", "eine vergessene Jacke", "ein Brillenetui", "einen Schlüsselbund")} im Bus gefunden. Geb ich später im Fundbüro ab. {close}",
                   Pick($"Top, {sw}, einfach nach der Schicht am Schalter abgeben. Ende.", lsAck), false),

            // 13: Sicht / Fahrbahn / Wetter-Detail -> oft direkt an Kollegen!
            13 => ($"Kurze Info an die Kollegen auf der {line}, hier {sw}. {(isDark
                ? Pick($"Straßenbeleuchtung bei {stop} ist teilweise ausgefallen, ziemlich dunkel da", $"Gegenverkehr blendet bei {stop} stark", $"Bei {stop} zieht leichter Nebel auf", $"An der Einmündung {stop} ist die Sicht im Dunkeln durch Transporter schlecht")
                : Pick($"Die tiefstehende Sonne blendet an der Kreuzung {stop} stark", $"In der Kurve bei {stop} liegt viel nasses Laub", $"Auf der Brücke vor {stop} ist ordentlicher Seitenwind", $"An der Einmündung {stop} versperren Transporter die Sicht"))}. Ende.",
                   $"Danke {sw}, hier {c2} – gut zu wissen! Ende.", true),

            // 14: Fahrgast-Alltag
            14 => ($"{open} {Pick($"An {stop} hat hinten noch jemand geschlafen, musste kurz wecken", $"Bei {stop} kurz einem Fahrgast beim Umstieg weitergeholfen", $"An {stop} hat jemand aus Versehen den Tür-Nothahn gedrückt, ist wieder zurückgesetzt")}. Geht jetzt weiter. {close}",
                   Pick($"Alles klar {sw}, danke. Ende.", lsAck), false),

            // 15: Freie Strecke / Takt ausgleichen
            15 => ($"{open} {Pick($"Strecke vor {stop} ist komplett frei", $"Kaum Aussteiger bis {stop}")}, ich steh an {stop} kurz {Pick("eine Minute", "zwo Minuten")} ab. {close}",
                   Pick($"Alles klar {sw}, Takt halten. Ende.", lsAck), false),

            // 16: Bahnübergang / Schranke
            16 => ($"{open} {Pick($"Bahnübergang bei {stop} ist wegen Güterzug zu", $"An der Schranke vor {stop} kommt nach der Regionalbahn noch der Gegenzug", $"Bahnschranke bei {stop} öffnet ewig nicht")}. Stehe seit {Pick("drei", "vier")} Minuten. {close}",
                   Pick($"Verstanden {sw}, Schranke ist im System vermerkt. Ende.", lsAck), false),

            // 17: Fahrerwechsel / Ablösung (Frage bekommt immer echte Antwort!)
            17 => Random.Shared.Next(2) == 0
                ? ($"{open} Kurze Frage: Ist mein Ablöser für {stop} schon auf dem Weg? Kommen.",
                   Pick($"Jo {sw}, dein Ablöser ist schon da und wartet an {stop}. Ende.",
                        $"Alles klar {sw}, Kollege ist auf dem Weg und rechtzeitig an {stop}. Ende."), false)
                : ($"{open} {Pick($"Fahrerwechsel an {stop} erledigt, {line} rollt weiter.", $"Übernahme an {stop} ohne Mängel erledigt, ich übernehme die {line}.")} {close}",
                   Pick($"Alles klar {sw}, ruhige Schicht. Ende.", lsAck), false),

            // 18: Einsatzfahrzeuge durchgelassen
            18 => ($"{open} {Pick($"Vor {stop} kurz Rettungswagen mit Blaulicht durchgelassen", $"An {stop} hatte ein Löschzug Vorrang", $"Bei {stop} hat uns ein Polizeiwagen mit Blaulicht gekreuzt")}, musste kurz ranfahren, jetzt geht's weiter. {close}",
                   Pick($"Alles klar {sw}, notiert. Ende.", lsAck), false),

            // 19: Display / Ansage / Funk-Check
            19 => ($"{open} {Pick($"Haltestellenansage hat vor {stop} kurz gehangen, nach Neustart wieder okay", $"Innen-Display hat bei {stop} kurz neu synchronisiert, läuft wieder", $"Funk war vor {stop} kurz weg, jetzt wieder da")}. {close}",
                   Pick($"Verstanden {sw}, du kommst sauber rein. Ende.", lsAck), false),

            // 20: Radfahrer / Fußgänger
            20 => ($"{open} {Pick($"Vor {stop} fährt ein Radfahrer mitten auf der engen Spur, verliere kurz Zeit", $"Am Zebrastreifen bei {stop} war gerade viel Betrieb")}. Rollt gleich wieder. {close}",
                   Pick($"Verstanden {sw}, ist notiert. Ende.", lsAck), false),

            // 21: Haltestellen-Zustand melden
            21 => ($"{open} Kurz für den Haltestellen-Service: {Pick($"Am Wartehäuschen {stop} ist eine Scheibe kaputt", $"Beleuchtung an {stop} ist ausgefallen", $"Abfalleimer an {stop} läuft über", $"Fahrplanaushang an {stop} ist beschädigt")}. {close}",
                   Pick($"Danke {sw}, ich schick's an den Haltestellen-Service. Ende.", lsAck), false),

            // 22: Auslastungs-Info
            22 => ($"{open} {Pick($"Ab {stop} sind alle Sitzplätze und fast alle Stehplätze voll", $"Die {line} ist Richtung {stop} heute deutlich voller als normal", $"An {stop} gerade noch alle reinbekommen, Bus ist voll")}. {close}",
                   Pick($"Verstanden {sw}, wir behalten die {line} für Verstärker im Blick. Ende.", lsAck), false),

            // 23: Betriebshof / Einrücken / Ladeplatz (Frage bekommt immer echte Antwort!)
            _ => Random.Shared.Next(2) == 0
                ? ($"{open} Kurze Frage: Ist nach meiner Runde ab {stop} der Ladeplatz auf dem Betriebshof frei? Kommen.",
                   Pick($"Jo {sw}, Ladeplatz am Hof ist frei – kannst direkt ranfahren. Ende.",
                        $"Alles klar {sw}, Säule zwei auf dem Hof ist frei für dich. Bis gleich, Ende."), false)
                : ($"{open} {Pick($"Bus läuft sauber auf der {line}, rücke nach {stop} planmäßig ein.", $"Bin auf der letzten Runde Richtung {stop}, alles ruhig.")} {close}",
                   Pick($"Verstanden {sw}, bis gleich am Hof. Ende.", lsAck), false)
        };
    }

    // =========================================================================
    // 20. SELTENE EASTER-EGG-FUNKSPRÜCHE (8 Überraschungen, exakt passend zur Uhrzeit!)
    // =========================================================================
    public static (string speaker1, string text1, FunkVoiceRole role1, string speaker2, string text2) RareEasterEgg(string map, string aiWagon, string stop, int hour = 12)
    {
        string sw = aiWagon.Length == 4
            ? string.Join(" ", aiWagon.ToCharArray()).Replace("2", "zwo")
            : aiWagon;
        string lsName = $"LEITSTELLE {map.ToUpperInvariant()}";

        string shiftFood = hour switch
        {
            >= 4 and < 11 => "frische belegte Brötchen für die Frühschicht",
            >= 11 and < 16 => "Mittagessen für die Tagesschicht",
            >= 16 and < 22 => "Pizza für die Spätschicht",
            _ => "Snacks und heißen Kaffee für die Nachtschicht"
        };

        return NextFromDeck(_eeDeck, 8) switch
        {
            0 => ($"WAGEN {aiWagon}",
                  $"Wagen {sw} an Leitstelle. Stehe kurz vor {stop}, hier watschelt gerade eine komplette Entenfamilie über den Zebrastreifen. Etwa zwo Minuten Verzögerung, kommen.",
                  FunkVoiceRole.FahrerMann, lsName,
                  $"Verstanden Wagen {sw}, Enten haben selbstverständlich Vorrang! Danke fürs Aufpassen, Ende."),
            1 => ($"WAGEN {aiWagon}",
                  $"Hier Wagen {sw} an Zentrale. Bei mir hinten hat gerade jemand {Pick("eine komplette Posaune", "einen Klappstuhl", "einen einzelnen linken Gummistiefel", "ein riesiges Plüsch-Einhorn", "eine Zimmerpalme")} im Bus vergessen. Ich geb das im Fundbüro ab, kommen.",
                  FunkVoiceRole.FahrerFrau, lsName,
                  $"Alles klar Wagen {sw}, was die Leute heute wieder liegen lassen! Danke dir, Leitstelle Ende."),
            2 => (lsName,
                  $"Allgemeine Durchsage der Leitstelle {map} an alle Wagen: Im Aufenthaltsraum auf dem Betriebshof steht heute frischer Kuchen vom Werkstatt-Team. Lasst es euch schmecken, Ende.",
                  FunkVoiceRole.Leitstelle, null, null),
            3 => ($"WAGEN {aiWagon}",
                  $"Wagen {sw} an Leitstelle. An {stop} ist gerade eine Taube durch die hintere Tür reingespaziert und fährt jetzt ganz entspannt schwarz mit Richtung Stadtmitte. Kommen.",
                  FunkVoiceRole.FahrerMann, lsName,
                  $"Haha, verstanden Wagen {sw}! Solange sie niemanden anpickt, darf sie bis zur Endhaltestelle mitfliegen. Ende."),
            4 => (lsName,
                  $"Kurze Info aus der Leitstelle {map} an alle Kollegen: Wir bestellen gleich {shiftFood} – wer noch was will, nach der Runde kurz reinschauen! Ende.",
                  FunkVoiceRole.Leitstelle, null, null),
            5 => ($"WAGEN {aiWagon}",
                  $"Schatz, vergiss bitte den Einkauf nicht… äh, hoppla! Falsche Taste, sorry Leitstelle, Wagen {sw} war aus Versehen auf dem Betriebsfunk! Kommen.",
                  FunkVoiceRole.FahrerMann, lsName,
                  $"Haha, kein Problem Wagen {sw} – und vergiss den Einkauf nach Feierabend nicht! Leitstelle Ende."),
            6 => ($"WAGEN {aiWagon}",
                  $"Hier Wagen {sw}. An {stop} hat jemand versucht, mit einem riesigen Rasenmäher einzusteigen. Ich hab ihm freundlich erklärt, dass der nicht als Handgepäck zählt! Kommen.",
                  FunkVoiceRole.FahrerFrau, lsName,
                  $"Richtig entschieden, Wagen {sw}! Sachen gibt's… gute Weiterfahrt dir, Ende."),
            _ => (lsName,
                  $"Durchsage der Leitstelle {map} an alle Wagen: Die neue Kaffeemaschine im Aufenthaltsraum macht jetzt auch Cappuccino! Nur als kleine Motivation für die nächste Runde, Ende.",
                  FunkVoiceRole.Leitstelle, null, null)
        };
    }
}
