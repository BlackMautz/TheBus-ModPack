using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace TheBusFunkApp;

public sealed class HandsetForm : Form
{
    private readonly Image _bgImg;
    private readonly bool _lcdInFront;
    private readonly ToolTip _tip = new() { InitialDelay = 120, AutoPopDelay = 6000 };
    private readonly Label _lblHover;
    private readonly Label _lblSub;
    private OverlaySnapshot _snap = new();
    private int _blinkPhase;
    private readonly System.Windows.Forms.Timer _animTimer = new() { Interval = 250 };

    public Action OnZ1Funkprobe;
    public Action OnZ2AiFunk;
    public Action OnZ3Stau;
    public Action OnZ4Pause;
    public Action OnRI_Briefing;
    public Action OnRII_Help;
    public Action OnKey1_Ready;
    public Action OnKey2_Weather;
    public Action OnKey3_Schedule;
    public Action OnKey4_Colleagues;
    public Action OnKey5_Systemtest;
    public Action OnKey6_Pause;
    public Action OnKey7_TechCheck;
    public Action OnKey8_ToggleStrict;
    public Action OnKey9_Ack;
    public Action OnKey0_Notruf;
    public Action OnKeyStar_Mute;
    public Action<int> OnVolumeDelta;
    public Action OnPttDown;
    public Action OnPttUp;

    public HandsetForm(string menuDir)
    {
        Text = "Bosch Betriebsfunk";
        Size = new Size(256, 760);
        BackColor = Color.FromArgb(14, 16, 22);
        ForeColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        MaximizeBox = false;
        DoubleBuffered = true;

        string imgPath = Path.Combine(menuDir, "funkgeraet.png");
        if (File.Exists(imgPath))
        {
            try
            {
                using var bmp = new Bitmap(imgPath);
                _bgImg = new Bitmap(bmp);
                Color px = bmp.GetPixel((int)(bmp.Width * 0.45), (int)(bmp.Height * 0.16));
                _lcdInFront = px.A >= 180;
            }
            catch { }
        }

        _lblHover = new Label
        {
            Location = new Point(8, 618),
            Size = new Size(224, 22),
            BackColor = Color.FromArgb(26, 32, 46),
            ForeColor = Color.FromArgb(56, 189, 248),
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Maus über Taste = Info"
        };
        Controls.Add(_lblHover);

        _lblSub = new Label
        {
            Location = new Point(8, 643),
            Size = new Size(224, 70),
            BackColor = Color.FromArgb(20, 24, 34),
            ForeColor = Color.FromArgb(230, 238, 248),
            Font = new Font("Segoe UI", 8.2f),
            Padding = new Padding(5),
            Text = "S1 BEREIT - Klicke Tasten auf dem Hörer!"
        };
        Controls.Add(_lblSub);

        var pnlCanvas = new Panel
        {
            Location = new Point(18, 6),
            Size = new Size(202, 610),
            BackColor = Color.Transparent
        };
        typeof(Panel).InvokeMember("DoubleBuffered",
            System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, pnlCanvas, new object[] { true });

        pnlCanvas.Paint += (_, e) => PaintHandset(e.Graphics, pnlCanvas.Width, pnlCanvas.Height);
        Controls.Add(pnlCanvas);

        void AddHotButton(string hoverLabel, string tipText, int rx, int ry, int rw, int rh, Action onClick, Action onDown = null, Action onUp = null)
        {
            var btn = new Label
            {
                Location = new Point(rx, ry),
                Size = new Size(rw, rh),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            _tip.SetToolTip(btn, tipText);
            btn.MouseEnter += (_, _) => { _lblHover.Text = hoverLabel; _lblHover.ForeColor = Color.FromArgb(245, 158, 11); };
            btn.MouseLeave += (_, _) => { _lblHover.Text = "Maus über Taste = Info"; _lblHover.ForeColor = Color.FromArgb(56, 189, 248); };
            if (onClick != null) btn.Click += (_, _) => onClick();
            if (onDown != null) btn.MouseDown += (_, _) => onDown();
            if (onUp != null) btn.MouseUp += (_, _) => onUp();
            pnlCanvas.Controls.Add(btn);
        }

        // Oberer Block (Z1..RII, SPV, Lautstaerke)
        AddHotButton("[Z1] Funkprobe", "Z1: Funkprobe an Leitstelle", 26, 152, 42, 26, () => OnZ1Funkprobe?.Invoke());
        AddHotButton("[Z2] KI-Funk sofort", "Z2: KI-Bus-Funk sofort ausloesen", 76, 152, 42, 26, () => OnZ2AiFunk?.Invoke());
        AddHotButton("[R I] Lagebericht", "R I: Komplettes Lage-Briefing abfragen", 126, 152, 42, 26, () => OnRI_Briefing?.Invoke());

        AddHotButton("[Z3] Stau melden", "Z3: Stau an Leitstelle melden", 26, 184, 42, 26, () => OnZ3Stau?.Invoke());
        AddHotButton("[Z4] Pause / Wende", "Z4: Pause / Wendezeit melden", 76, 184, 42, 26, () => OnZ4Pause?.Invoke());
        AddHotButton("[R II] Anleitung (?)", "R II: Komplette Anleitung oeffnen", 126, 184, 42, 26, () => OnRII_Help?.Invoke());

        AddHotButton("[SPV] Halten = Sprechen", "SPV: Gedrueckt halten zum Sprechen (PTT)", 26, 217, 42, 26, null, () => OnPttDown?.Invoke(), () => OnPttUp?.Invoke());
        AddHotButton("[<] Leiser (-10%)", "Lautstaerke leiser (-10%)", 76, 217, 42, 26, () => OnVolumeDelta?.Invoke(-10));
        AddHotButton("[>] Lauter (+10%)", "Lautstaerke lauter (+10%)", 126, 217, 42, 26, () => OnVolumeDelta?.Invoke(10));

        // Ziffernblock 1..9, *, 0, #
        AddHotButton("[1] S1 Einsatzbereit", "1 (S1): Einsatzbereit / Pause beenden", 26, 268, 42, 26, () => OnKey1_Ready?.Invoke());
        AddHotButton("[2] Wetter & Verkehr", "2: Aktuelles Wetter & Verkehr abfragen", 76, 268, 42, 26, () => OnKey2_Weather?.Invoke());
        AddHotButton("[3] Fahrplan & Zeit", "3: Fahrplan-Abweichung & Zeit abfragen", 126, 268, 42, 26, () => OnKey3_Schedule?.Invoke());

        AddHotButton("[4] Kollegen in Naehe", "4: Nach KI-Kollegen in der Naehe fragen", 26, 304, 42, 26, () => OnKey4_Colleagues?.Invoke());
        AddHotButton("[5] S5 Systemtest", "5 (S5): Sprechwunsch / Systemtest starten", 76, 304, 42, 26, () => OnKey5_Systemtest?.Invoke());
        AddHotButton("[6] S6 Pause (10 Min)", "6 (S6): Pause / Ausser Dienst melden", 126, 304, 42, 26, () => OnKey6_Pause?.Invoke());

        AddHotButton("[7] Bus-Technik-Check", "7: Bus-Technik pruefen (Bremse, Tuer, Druckluft)", 26, 340, 42, 26, () => OnKey7_TechCheck?.Invoke());
        AddHotButton("[8] Strenge wechseln", "8: Leitstellen-Strenge wechseln (Easy/Mittel/Hard)", 76, 340, 42, 26, () => OnKey8_ToggleStrict?.Invoke());
        AddHotButton("[9] S9 Quittieren", "9 (S9): Funkspruch quittieren / Verstanden", 126, 340, 42, 26, () => OnKey9_Ack?.Invoke());

        AddHotButton("[*] Stumm ein/aus", "*: Ton komplett stummschalten / einschalten", 26, 376, 42, 26, () => OnKeyStar_Mute?.Invoke());
        AddHotButton("[0] S0 NOTRUF / Hilfe", "0 (S0): NOTRUF / Stoerung / Werkstattwagen", 76, 376, 42, 26, () => OnKey0_Notruf?.Invoke());
        AddHotButton("[#] Textbox ein/aus", "#: Untertitel-Box unten ein-/ausblenden", 126, 376, 42, 26, () =>
        {
            _lblSub.Visible = !_lblSub.Visible;
            Height = _lblSub.Visible ? 760 : 685;
        });

        _animTimer.Tick += (_, _) => { _blinkPhase = (_blinkPhase + 1) % 2; pnlCanvas.Invalidate(); };
        _animTimer.Start();
        FormClosing += (_, _) => { _animTimer.Stop(); _bgImg?.Dispose(); };
    }

    public void UpdateSnapshot(OverlaySnapshot snap)
    {
        if (IsDisposed) return;
        _snap = snap ?? new OverlaySnapshot();
        string sub = string.IsNullOrWhiteSpace(_snap.Text)
            ? $"{_snap.StatusCode} | Kanal {_snap.Line}"
            : $"{_snap.Speaker}: {_snap.Text}";
        if (_lblSub.Text != sub) _lblSub.Text = sub;
    }

    private void PaintHandset(Graphics g, int w, int h)
    {
        void DrawLcd(Rectangle r)
        {
            bool lit = _snap.LedMode is "rx" or "tx";
            using var lcdBr = new SolidBrush(lit ? Color.FromArgb(148, 224, 92) : Color.FromArgb(118, 184, 70));
            g.FillRectangle(lcdBr, r);
            using var borderPen = new Pen(Color.FromArgb(30, 50, 20), 1);
            g.DrawRectangle(borderPen, r);
            using var f1 = new Font("Consolas", 8.4f, FontStyle.Bold);
            using var f2 = new Font("Consolas", 7.6f, FontStyle.Bold);
            using var txtBr = new SolidBrush(Color.FromArgb(16, 36, 8));
            g.DrawString(_snap.LcdLine1 ?? "", f1, txtBr, r.X + 4, r.Y + 12);
            g.DrawString(_snap.LcdLine2 ?? "", f2, txtBr, r.X + 4, r.Y + 35);
        }

        // Kalibriert auf funkgeraet.png (18%..81%, oben 10.6%..22.0%)
        Rectangle lcdRect = new((int)(w * 0.165), (int)(h * 0.084), (int)(w * 0.665), (int)(h * 0.138));

        if (_bgImg != null)
        {
            if (!_lcdInFront) DrawLcd(lcdRect);
            g.DrawImage(_bgImg, 0, 0, w, h);
            if (_lcdInFront) DrawLcd(lcdRect);
        }
        else
        {
            using var bodyBr = new SolidBrush(Color.FromArgb(34, 38, 46));
            using var rimPen = new Pen(Color.FromArgb(62, 68, 82), 2);
            g.FillRectangle(bodyBr, 8, 8, w - 16, h - 16);
            g.DrawRectangle(rimPen, 8, 8, w - 16, h - 16);
            DrawLcd(lcdRect);
            string[] keys = { "Z1", "Z2", "RI", "Z3", "Z4", "RII", "SPV", "<", ">", "1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#" };
            using var keyBr = new SolidBrush(Color.FromArgb(190, 198, 208));
            using var kf = new Font("Segoe UI", 8f, FontStyle.Bold);
            for (int i = 0; i < keys.Length; i++)
            {
                int row = i / 3;
                int col = i % 3;
                int ky = (row < 3) ? (152 + row * 32) : (268 + (row - 3) * 36);
                int kx = 26 + col * 50;
                g.FillRectangle(keyBr, kx, ky, 42, 26);
                g.DrawString(keys[i], kf, Brushes.Black, kx + 10, ky + 6);
            }
        }

        // Volle Breite der roten LED-Leiste oben (21.5%..58.5%)
        Color ledCol = _snap.LedMode switch
        {
            "rx" => Color.FromArgb(52, 211, 153),
            "tx" => Color.FromArgb(255, 55, 55),
            "think" => _blinkPhase == 0 ? Color.FromArgb(251, 191, 36) : Color.FromArgb(110, 75, 10),
            "alarm" => _blinkPhase == 0 ? Color.FromArgb(255, 35, 35) : Color.FromArgb(90, 10, 10),
            _ => Color.FromArgb(24, 28, 36)
        };
        using var ledBr = new SolidBrush(ledCol);
        g.FillRectangle(ledBr, (int)(w * 0.215), (int)(h * 0.052), (int)(w * 0.370), (int)(h * 0.022));
    }
}