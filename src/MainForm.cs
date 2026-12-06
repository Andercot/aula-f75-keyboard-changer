// Main window: lighting editor + binds editor.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AulaF75
{
    class MainForm : Form
    {
        // ---- state shared with KeyboardView
        public Color[] Leds = new Color[F75Layout.LedCount];
        public HashSet<KeyDef> Selected = new HashSet<KeyDef>();
        public Dictionary<int, Bind> Binds = new Dictionary<int, Bind>();
        public bool BindMode, BrushMode, FxMode;
        public Color[] ShownLeds { get { return activeEffect != null && Fx.IsAnim(activeEffect) ? fxFrame : Leds; } }

        // ---- effects
        string activeEffect;            // animation id, or null for the user's own colours
        readonly FxEngine fx = new FxEngine();
        Color[] fxFrame = new Color[F75Layout.LedCount];
        Color fxC1 = Color.FromArgb(0, 210, 255), fxC2 = Color.FromArgb(80, 0, 200);
        int fxSpeed = 100;
        bool fxEditC2;
        DateTime fxStart = DateTime.Now, fxLast = DateTime.Now;
        System.Windows.Forms.Timer fxTimer;
        FlatButton tabFx, btnFxC1, btnFxC2, btnFxOff;
        Panel pFxSide, pFxTools;
        Label lblFxName, lblFxHint, lblFxSpeed;
        Slider slFxSpeed, slBright2;
        readonly Dictionary<string, FlatButton> fxChips = new Dictionary<string, FlatButton>();

        // ---- knob read straight from the device (Raw Input)
        readonly Dictionary<IntPtr, bool> f75Handles = new Dictionary<IntPtr, bool>();
        readonly List<int[]> knobPending = new List<int[]>(); // vk, tick
        string knobInfo = "";
        System.Windows.Forms.Timer knobTimer;
        public int BindSource = -1;
        public static bool Preview; // /snapshot: draw the window to PNGs, never touch the keyboard

        Color current = Color.FromArgb(255, 40, 60);
        readonly List<Color> recent = new List<Color>();
        readonly List<Color[]> undo = new List<Color[]>();
        int brightness = 100;
        bool rgbOn = true, bindsOn = true;
        bool exiting, loading, balloonShown, saveDirty;
        DateTime lastChange = DateTime.MinValue;
        int capture; // 0 none, 1 learn source key, 2 record shortcut
        DateTime captureStart;
        readonly List<int> recKeys = new List<int>();
        readonly HashSet<int> recHeld = new HashSet<int>();
        int tick;

        readonly RgbSender sender = new RgbSender();
        readonly string settingsPath;

        // ---- controls
        KeyboardView kb;
        FlatButton tabRgb, tabBind;
        Label lblStatus;
        Panel pRgbSide, pRgbTools, pBindSide, pBindTools;
        ColorPicker picker;
        FlatButton swCurrent, btnBrush;
        TextBox tbHex;
        FlatButton[] recentBtns = new FlatButton[8];
        Label lblBright, lblSelCount, lblRecent;
        Slider slBright;
        ToggleSwitch swRgbOn, swBindsOn, swAutostart;
        Panel pCalTools;
        Label lblCal;
        FlatButton btnCalGuess;
        Label lblSource, lblStep2Hint, lblInfo, lblBindCount, lblLastKey;
        FlatButton btnLearn, btnRecord, btnRun, btnOff, btnReset;
        DarkList examples, bindList;
        NotifyIcon tray;
        System.Windows.Forms.Timer uiTimer;
        ToolTip tips = new ToolTip();

        [DllImport("user32.dll")] static extern bool LockWorkStation();

        public MainForm(bool startHidden)
        {
            settingsPath = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "settings.txt");
            for (int i = 0; i < Leds.Length; i++) Leds[i] = Color.White;

            Text = "AULA F75";
            BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.F9;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Icon = Theme.AppIcon(new Size(32, 32));
            ClientSize = new Size(1200, 680);

            BuildHeader();
            Card kbCard = new Card(); kbCard.Location = new Point(16, 70);
            kb = new KeyboardView(); kb.Main = this; kb.Location = new Point(12, 12);
            kbCard.Size = new Size(kb.Width + 24, kb.Height + 24);
            kbCard.Controls.Add(kb);
            Controls.Add(kbCard);

            Card toolsCard = new Card(); toolsCard.Location = new Point(16, kbCard.Bottom + 12); toolsCard.Size = new Size(kbCard.Width, 160);
            Controls.Add(toolsCard);
            Card sideCard = new Card(); sideCard.Location = new Point(kbCard.Right + 12, 70); sideCard.Size = new Size(1200 - 16 - kbCard.Right - 12, toolsCard.Bottom - 70);
            Controls.Add(sideCard);

            pRgbSide = Inner(sideCard); pBindSide = Inner(sideCard);
            pRgbTools = Inner(toolsCard); pBindTools = Inner(toolsCard);
            pCalTools = Inner(toolsCard); pCalTools.Visible = false;
            pFxSide = Inner(sideCard); pFxTools = Inner(toolsCard);
            BuildRgbSide(); BuildRgbTools(); BuildBindSide(); BuildBindTools(); BuildCalTools(); BuildFxSide(); BuildFxTools();

            swAutostart = new ToggleSwitch(); swAutostart.Text = "Запускать вместе с Windows"; swAutostart.Location = new Point(22, toolsCard.Bottom + 14); swAutostart.Size = new Size(260, 24);
            swAutostart.Checked = IsAutostart();
            swAutostart.CheckedChanged += delegate { SetAutostart(swAutostart.Checked); };
            Controls.Add(swAutostart);
            Label hint = MakeLabel(this, "Крестик прячет окно в трей: подсветка и бинды продолжают работать. Полный выход: правый клик по значку у часов → «Выход».",
                300, toolsCard.Bottom + 17, 880, 20, Theme.Dim, Theme.F8);

            tray = new NotifyIcon(); tray.Icon = Theme.AppIcon(SystemInformation.SmallIconSize); tray.Text = "AULA F75"; tray.Visible = !Preview;
            ContextMenu cm = new ContextMenu();
            cm.MenuItems.Add("Открыть", delegate { ShowFromTray(); });
            cm.MenuItems.Add("Выход", delegate { ExitApp(); });
            tray.ContextMenu = cm;
            tray.DoubleClick += delegate { ShowFromTray(); };

            KeyRemapper.RunAction = delegate(Bind b) { BeginInvoke(new Action(delegate { Execute(b); })); };

            LoadSettings();
            if (!Preview) { KeyRemapper.Install(); sender.Start(); }
            picker.Value = current;
            UpdateCurrentUi(); RebuildRecent(); RefreshBindList(); UpdateBindUi();
            SetMode(0);
            UpdateFxUi();
            if (loadedEffect != null) OnFxChip(loadedEffect);
            Changed();

            fxTimer = new System.Windows.Forms.Timer(); fxTimer.Interval = 33;
            fxTimer.Tick += delegate { OnFxTick(); };
            fxTimer.Start();
            knobTimer = new System.Windows.Forms.Timer(); knobTimer.Interval = 40;
            knobTimer.Tick += delegate { OnKnobTick(); };
            knobTimer.Start();

            uiTimer = new System.Windows.Forms.Timer(); uiTimer.Interval = 250;
            uiTimer.Tick += delegate { OnTick(); };
            uiTimer.Start();
            UpdateStatus();

            keepHidden = startHidden;
        }

        bool keepHidden;

        // Started with /tray: create the window (needed for hooks and raw input) but never show it
        // until the user opens it from the tray, so no taskbar button appears.
        protected override void SetVisibleCore(bool value)
        {
            if (keepHidden && value)
            {
                if (!IsHandleCreated) CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && Visible && !Preview) Hide();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitle(Handle);
            if (!Preview) RegisterRaw();
        }

        // ------------------------------------------------------------ knob via Raw Input
        [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public IntPtr hwndTarget; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint headerSize);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr h, uint cmd, StringBuilder data, ref uint size);
        int knobPath; // 0 unknown, 1 seen by the key hook, 2 only via HID (handled here)

        // Listens (read-only) to the keyboard's media and vendor collections, even in the tray.
        void RegisterRaw()
        {
            // media keys, vendor channel, system buttons, mouse (the keyboard has all four)
            ushort[,] list = { { 0x0C, 0x01 } };
            string[] names = { "медиа" };
            List<string> ok = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    RAWINPUTDEVICE[] d = new RAWINPUTDEVICE[1];
                    d[0].usUsagePage = list[i, 0]; d[0].usUsage = list[i, 1]; d[0].dwFlags = 0x100; d[0].hwndTarget = Handle;
                    ok.Add(names[i] + (RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))) ? " ✓" : " ✗"));
                }
                catch { ok.Add(names[i] + " ✗"); }
            }
            rawStatus = string.Join(", ", ok.ToArray());
            Diag("start; raw: " + rawStatus + "; hook: " + (KeyRemapper.Installed ? "ok" : "НЕТ"));
        }

        // Knob diagnostics: only media/volume signals are written, never ordinary typing.
        const bool DiagOn = false; // set true to log knob/media signals to knob-log.txt
        int diagLines;
        readonly int[] prevSeen = new int[256];
        void Diag(string s)
        {
            if (!DiagOn || Preview || diagLines > 600) return;
            try
            {
                File.AppendAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "knob-log.txt"),
                    DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n");
                diagLines++;
            }
            catch { }
        }

        string DevName(IntPtr dev)
        {
            uint n = 0;
            GetRawInputDeviceInfo(dev, 0x20000007, null, ref n);
            StringBuilder sb = new StringBuilder((int)n + 2);
            GetRawInputDeviceInfo(dev, 0x20000007, sb, ref n);
            string s = sb.ToString();
            int i = s.IndexOf("#{");
            return i > 0 ? s.Substring(0, i) : s;
        }

        string rawStatus = "", rawError = "";
        int rawCount, rawLogged;
        DateTime rawLogTime = DateTime.MinValue;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x00FF) { rawCount++; try { OnRawInput(m.LParam); } catch (Exception ex) { rawError = ex.Message; } }
            base.WndProc(ref m);
        }

        void OnRawInput(IntPtr h)
        {
            uint hdr = (uint)(IntPtr.Size == 8 ? 24 : 16), size = 0;
            GetRawInputData(h, 0x10000003, IntPtr.Zero, ref size, hdr);
            if (size == 0 || size > 8192) return;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (GetRawInputData(h, 0x10000003, buf, ref size, hdr) == unchecked((uint)-1)) return;
                int type = Marshal.ReadInt32(buf, 0);
                IntPtr dev = Marshal.ReadIntPtr(buf, 8);
                int off = (int)hdr;
                if (type == 2 && dev != IntPtr.Zero && !IsF75(dev))
                {
                    // other devices' media/vendor signals, logged to see where the knob really comes from
                    int sz0 = Marshal.ReadInt32(buf, off);
                    if (sz0 > 0 && sz0 < 64)
                    {
                        byte[] b0 = new byte[sz0];
                        Marshal.Copy(new IntPtr(buf.ToInt64() + off + 8), b0, 0, sz0);
                        Diag("other HID " + DevName(dev) + " : " + BitConverter.ToString(b0).Replace("-", " "));
                    }
                    return;
                }
                if (type == 1 || dev == IntPtr.Zero || !IsF75(dev)) return;
                if (type == 2)
                {
                    int sz1 = Marshal.ReadInt32(buf, off);
                    if (sz1 > 0 && sz1 < 64)
                    {
                        byte[] b1 = new byte[sz1];
                        Marshal.Copy(new IntPtr(buf.ToInt64() + off + 8), b1, 0, sz1);
                        Diag("F75 HID " + DevName(dev) + " : " + BitConverter.ToString(b1).Replace("-", " "));
                    }
                }
                else if (type == 0)
                    Diag("F75 mouse flags=0x" + ((ushort)Marshal.ReadInt16(buf, off + 4)).ToString("X") + " data=" + Marshal.ReadInt16(buf, off + 6));
                if (type == 0) // the keyboard's built-in "mouse" (some knobs scroll)
                {
                    ushort flags = (ushort)Marshal.ReadInt16(buf, off + 4);
                    short wheel = Marshal.ReadInt16(buf, off + 6);
                    if ((flags & 0x0400) != 0) knobInfo = "колесо мыши " + (wheel > 0 ? "вверх" : "вниз") + " (" + wheel + ")";
                    else if ((flags & 0x0800) != 0) knobInfo = "гориз. колесо (" + wheel + ")";
                    else knobInfo = "сигнал мыши (флаги 0x" + flags.ToString("X") + ")";
                    return;
                }
                if (type != 2) return;
                int sz = Marshal.ReadInt32(buf, off), cnt = Marshal.ReadInt32(buf, off + 4);
                if (sz <= 0 || cnt <= 0 || off + 8 + sz > size) return;
                byte[] data = new byte[sz];
                Marshal.Copy(new IntPtr(buf.ToInt64() + off + 8), data, 0, sz);
                HandleF75Report(data);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        bool IsF75(IntPtr dev)
        {
            bool r;
            if (f75Handles.TryGetValue(dev, out r)) return r;
            uint n = 0;
            GetRawInputDeviceInfo(dev, 0x20000007, null, ref n);
            StringBuilder sb = new StringBuilder((int)n + 2);
            GetRawInputDeviceInfo(dev, 0x20000007, sb, ref n);
            r = sb.ToString().ToLowerInvariant().Contains("vid_258a&pid_010c");
            f75Handles[dev] = r;
            return r;
        }

        void HandleF75Report(byte[] d)
        {
            if (d.Length >= 3 && d[0] == 0x02)
            {
                int usage = d[1] | (d[2] << 8);
                if (usage == 0) return; // release
                int vk = usage == 0xE9 ? F75Layout.KnobRight : usage == 0xEA ? F75Layout.KnobLeft : usage == 0xE2 ? F75Layout.KnobPress : 0;
                knobInfo = (vk != 0 ? F75Layout.SourceName(vk) : "медиа-кнопка") + " (HID 0x" + usage.ToString("X2") + ")";
                if (vk != 0) knobPending.Add(new int[] { vk, Environment.TickCount });
            }
            else if (d.Length >= 1 && d[0] == 0x01) knobInfo = "системная кнопка " + BitConverter.ToString(d, 0, Math.Min(d.Length, 4)).Replace("-", " ");
            else knobInfo = "доп. сигнал " + BitConverter.ToString(d, 0, Math.Min(d.Length, 6)).Replace("-", " ");
        }

        // If the key hook did not see a knob event, run its bind here and undo the default volume change.
        void OnKnobTick()
        {
            if (knobPending.Count == 0) return;
            List<int[]> ready = new List<int[]>();
            for (int i = 0; i < knobPending.Count; i++)
                if (Environment.TickCount - knobPending[i][1] >= 120) ready.Add(knobPending[i]);
            foreach (int[] p in ready)
            {
                knobPending.Remove(p);
                int vk = p[0], t0 = p[1];
                int seen = KeyRemapper.LastSeenTick[vk];
                bool hookSaw = seen != 0 && Math.Abs(seen - t0) < 600;
                knobPath = hookSaw ? 1 : 2;
                if (hookSaw) continue;
                Bind b;
                if (bindsOn && Binds.TryGetValue(vk, out b))
                {
                    KeyRemapper.Tap(vk == F75Layout.KnobRight ? F75Layout.KnobLeft : vk == F75Layout.KnobLeft ? F75Layout.KnobRight : F75Layout.KnobPress);
                    KeyRemapper.Perform(b);
                }
            }
        }

        // ------------------------------------------------------------ UI build helpers
        static Panel Inner(Control card)
        {
            Panel p = new Panel(); p.BackColor = Theme.Card; p.ForeColor = Theme.Text;
            p.Location = new Point(2, 2); p.Size = new Size(card.Width - 4, card.Height - 4);
            card.Controls.Add(p);
            return p;
        }

        static Label MakeLabel(Control parent, string text, int x, int y, int w, int h, Color color, Font f)
        {
            Label l = new Label(); l.Text = text; l.Location = new Point(x, y); l.Size = new Size(w, h);
            l.ForeColor = color; l.Font = f; l.BackColor = Color.Transparent;
            parent.Controls.Add(l);
            return l;
        }

        static FlatButton MakeButton(Control parent, string text, int x, int y, int w, int h, EventHandler click)
        {
            FlatButton b = new FlatButton(); b.Text = text; b.Location = new Point(x, y); b.Size = new Size(w, h);
            if (click != null) b.Click += click;
            parent.Controls.Add(b);
            return b;
        }

        void BuildHeader()
        {
            MakeLabel(this, "AULA F75", 22, 16, 140, 32, Theme.Text, Theme.Title);
            MakeLabel(this, "подсветка и бинды", 140, 25, 160, 20, Theme.Dim, Theme.F9);
            tabRgb = MakeButton(this, "Подсветка", 330, 18, 130, 34, delegate { SetMode(0); });
            tabFx = MakeButton(this, "Эффекты", 466, 18, 130, 34, delegate { SetMode(1); });
            tabBind = MakeButton(this, "Бинды", 602, 18, 130, 34, delegate { SetMode(2); });
            tabRgb.Font = Theme.F9B; tabFx.Font = Theme.F9B; tabBind.Font = Theme.F9B;
            lblStatus = MakeLabel(this, "", 790, 24, 394, 22, Theme.Dim, Theme.F9B);
            lblStatus.TextAlign = ContentAlignment.MiddleRight;
        }

        void BuildRgbSide()
        {
            Panel p = pRgbSide;
            MakeLabel(p, "Цвет", 14, 14, 200, 22, Theme.Text, Theme.F10B);
            picker = new ColorPicker(); picker.Location = new Point(14, 42); picker.Size = new Size(p.Width - 28, 190);
            picker.BeginChange += delegate { if (!BrushMode && Selected.Count > 0) PushUndo(); };
            picker.ColorChanged += delegate
            {
                current = picker.Value; UpdateCurrentUi();
                if (!BrushMode && Selected.Count > 0) { foreach (KeyDef k in Selected) Leds[k.Led] = current; Changed(); }
            };
            picker.EndChange += delegate { AddRecent(current); };
            p.Controls.Add(picker);

            int y = 242;
            swCurrent = MakeButton(p, "", 14, y, 34, 30, delegate { ApplyCurrent(); });
            tips.SetToolTip(swCurrent, "Текущий цвет");
            Panel hexBox = new Panel(); hexBox.BackColor = Theme.Raised; hexBox.Location = new Point(54, y); hexBox.Size = new Size(84, 30);
            tbHex = new TextBox(); tbHex.BorderStyle = BorderStyle.None; tbHex.BackColor = Theme.Raised; tbHex.ForeColor = Theme.Text;
            tbHex.Font = Theme.F9; tbHex.Location = new Point(8, 7); tbHex.Width = 70; tbHex.MaxLength = 7;
            tbHex.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ApplyHex(); } };
            tbHex.Leave += delegate { UpdateCurrentUi(); };
            hexBox.Controls.Add(tbHex); p.Controls.Add(hexBox);
            FlatButton apply = MakeButton(p, "Применить", 144, y, p.Width - 158, 30, delegate { ApplyHex(); });
            apply.Primary = true;

            MakeLabel(p, "ПАЛИТРА", 14, 284, 200, 16, Theme.Dim, Theme.F8);
            Color[] pal = {
                Color.FromArgb(255, 30, 40), Color.FromArgb(255, 110, 0), Color.FromArgb(255, 210, 0), Color.FromArgb(60, 255, 60),
                Color.FromArgb(0, 255, 170), Color.FromArgb(0, 210, 255), Color.FromArgb(0, 90, 255), Color.FromArgb(120, 60, 255),
                Color.FromArgb(200, 0, 255), Color.FromArgb(255, 0, 200), Color.FromArgb(255, 70, 130), Color.FromArgb(255, 160, 120),
                Color.FromArgb(255, 190, 90), Color.FromArgb(180, 255, 230), Color.White, Color.Black };
            for (int i = 0; i < pal.Length; i++)
            {
                Color c = pal[i];
                FlatButton b = MakeButton(p, "", 14 + (i % 8) * 30, 302 + (i / 8) * 30, 26, 26, delegate { SetCurrent(c, true); });
                b.Swatch = c; b.Radius = 7;
                if (c.ToArgb() == Color.Black.ToArgb()) { b.Text = "×"; tips.SetToolTip(b, "Погасить"); }
            }
            lblRecent = MakeLabel(p, "НЕДАВНИЕ", 14, 368, 200, 16, Theme.Dim, Theme.F8);
            for (int i = 0; i < recentBtns.Length; i++)
            {
                int idx = i;
                FlatButton b = MakeButton(p, "", 14 + i * 30, 386, 26, 26, delegate { if (idx < recent.Count) SetCurrent(recent[idx], true); });
                b.Radius = 7; b.Visible = false;
                recentBtns[i] = b;
            }

            MakeLabel(p, "ЯРКОСТЬ", 14, 426, 120, 16, Theme.Dim, Theme.F8);
            lblBright = MakeLabel(p, "100%", p.Width - 74, 424, 60, 18, Theme.Text, Theme.F9B);
            lblBright.TextAlign = ContentAlignment.MiddleRight;
            slBright = new Slider(); slBright.Location = new Point(8, 444); slBright.Size = new Size(p.Width - 16, 24);
            slBright.ValueChanged += delegate
            {
                brightness = slBright.Value; lblBright.Text = brightness + "%";
                if (slBright2 != null) slBright2.Value = brightness;
                Changed();
            };
            p.Controls.Add(slBright);

            swRgbOn = new ToggleSwitch(); swRgbOn.Text = "Управлять подсветкой"; swRgbOn.Location = new Point(14, 482); swRgbOn.Size = new Size(p.Width - 28, 24);
            swRgbOn.CheckedChanged += delegate { rgbOn = swRgbOn.Checked; Changed(); };
            p.Controls.Add(swRgbOn);
            tips.SetToolTip(swRgbOn, "Выключите, чтобы вернуть обычную подсветку клавиатуры.");

            FlatButton cal = MakeButton(p, "Цвет не на той клавише? Настроить", 14, 514, p.Width - 28, 30, delegate { StartCalibration(); });
            tips.SetToolTip(cal, "Мастер: клавиатура зажигает по одной клавише, вы нажимаете её на схеме.");
        }

        void BuildCalTools()
        {
            Panel p = pCalTools;
            MakeLabel(p, "НАСТРОЙКА СХЕМЫ ПОДСВЕТКИ", 16, 12, 400, 16, Theme.Dim, Theme.F8);
            lblCal = MakeLabel(p, "", 16, 30, p.Width - 32, 48, Theme.Text, Theme.F10B);
            MakeButton(p, "Ничего не горит", 16, 82, 150, 32, delegate { CalSkip(); });
            MakeButton(p, "Назад", 172, 82, 90, 32, delegate { CalBack(); });
            FlatButton save = MakeButton(p, "Сохранить", 268, 82, 120, 32, delegate { ApplyCalibration(null); });
            save.Primary = true;
            MakeButton(p, "Отмена", 394, 82, 100, 32, delegate { EndCalibration(); });
            MakeButton(p, "Вернуть исходную схему", 500, 82, 200, 32, delegate
            {
                if (MessageBox.Show(this, "Вернуть схему подсветки как было изначально?", "AULA F75", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    ResetLedMap();
            });
            btnCalGuess = MakeButton(p, "", 16, 120, 560, 30, delegate { ApplyCalibration(calShift); });
            btnCalGuess.Primary = true; btnCalGuess.Visible = false;
        }

        // ------------------------------------------------------------ calibration
        struct CalStep { public int Led; public KeyDef Key; }
        public bool Calibrating;
        public Dictionary<KeyDef, int> CalMap = new Dictionary<KeyDef, int>();
        readonly List<CalStep> calHistory = new List<CalStep>();
        int calLed;
        int? calShift;

        void StartCalibration()
        {
            Calibrating = true;
            CalMap.Clear(); calHistory.Clear(); calLed = 0; calShift = null;
            SetBrush(false); Selected.Clear();
            swRgbOn.Checked = true;
            pRgbTools.Visible = false; pCalTools.Visible = true;
            // The lit key can simply be pressed on the real keyboard (only while this window is active).
            if (!Preview)
                KeyRemapper.Capture = delegate(int vk, bool up)
                {
                    if (!formActive) return false;
                    if (!up) BeginInvoke(new Action(delegate { OnCalibrateKey(vk); }));
                    return true;
                };
            UpdateCal();
            Changed();
        }

        volatile bool formActive;
        protected override void OnActivated(EventArgs e) { formActive = true; base.OnActivated(e); }
        protected override void OnDeactivate(EventArgs e) { formActive = false; base.OnDeactivate(e); }

        void OnCalibrateKey(int vk)
        {
            if (!Calibrating) return;
            foreach (KeyDef k in F75Layout.Keys)
                if (k.Vk == vk) { OnCalibrateClick(k); return; }
            lblCal.Text = "Этой клавиши нет на схеме. Нажмите ту, что горит, или «Ничего не горит».";
        }

        void EndCalibration()
        {
            if (!Calibrating) return;
            Calibrating = false;
            KeyRemapper.Capture = null;
            pCalTools.Visible = false; pRgbTools.Visible = !BindMode;
            UpdateSelCount();
            Changed();
        }

        public void OnCalibrateClick(KeyDef k)
        {
            if (calLed >= F75Layout.LedCount) return;
            CalStep s = new CalStep(); s.Led = calLed; s.Key = k;
            calHistory.Add(s);
            CalMap[k] = calLed;
            calLed++;
            UpdateCal(); Changed();
        }

        void CalSkip()
        {
            if (calLed >= F75Layout.LedCount) return;
            CalStep s = new CalStep(); s.Led = calLed; s.Key = null;
            calHistory.Add(s);
            calLed++;
            UpdateCal(); Changed();
        }

        void CalBack()
        {
            if (calHistory.Count == 0) return;
            CalStep s = calHistory[calHistory.Count - 1];
            calHistory.RemoveAt(calHistory.Count - 1);
            int v;
            if (s.Key != null && CalMap.TryGetValue(s.Key, out v) && v == s.Led) CalMap.Remove(s.Key);
            calLed = s.Led;
            UpdateCal(); Changed();
        }

        void UpdateCal()
        {
            int total = 0;
            foreach (KeyDef k in F75Layout.Keys) total++;
            if (calLed >= F75Layout.LedCount)
                lblCal.Text = "Все светодиоды пройдены (отмечено клавиш: " + CalMap.Count + " из " + total + "). Нажмите «Сохранить».";
            else
                lblCal.Text = "На клавиатуре горит одна клавиша (№" + calLed + "). Нажмите её прямо на клавиатуре или кликните на схеме.\n" +
                              "Fn нажимайте на схеме. Ничего не горит: кнопка ниже. Отмечено: " + CalMap.Count + " из " + total + ".";
            // If every answer so far is the same shift from the built-in map, offer to fix all keys at once.
            calShift = null;
            if (CalMap.Count >= 3)
            {
                int? d = null; bool same = true;
                foreach (KeyValuePair<KeyDef, int> kv in CalMap)
                {
                    int dd = kv.Value - kv.Key.DefaultLed;
                    if (d == null) d = dd; else if (d.Value != dd) { same = false; break; }
                }
                if (same) calShift = d;
            }
            btnCalGuess.Visible = calShift.HasValue;
            if (calShift.HasValue)
                btnCalGuess.Text = calShift.Value == 0
                    ? "Похоже, схема верная. Сохранить и закончить"
                    : "Похоже, все клавиши сдвинуты одинаково: исправить все сразу и закончить";
            kb.Invalidate();
        }

        // Moves keys to their new LED numbers and keeps each key's colour.
        void ApplyCalibration(int? shift)
        {
            Dictionary<KeyDef, Color> col = new Dictionary<KeyDef, Color>();
            foreach (KeyDef k in F75Layout.Keys) col[k] = Leds[k.Led];
            foreach (KeyDef k in F75Layout.Keys)
            {
                int n;
                if (CalMap.TryGetValue(k, out n)) k.Led = n;
                else if (shift.HasValue) k.Led = Math.Max(0, Math.Min(F75Layout.LedCount - 1, k.DefaultLed + shift.Value));
            }
            RemapColors(col);
            EndCalibration();
            SaveSettings(); saveDirty = false;
            lblSelCount.ForeColor = Theme.Good;
            lblSelCount.Text = "СХЕМА ПОДСВЕТКИ ОБНОВЛЕНА. Проверьте: выделите клавишу и выберите цвет.";
        }

        void ResetLedMap()
        {
            Dictionary<KeyDef, Color> col = new Dictionary<KeyDef, Color>();
            foreach (KeyDef k in F75Layout.Keys) col[k] = Leds[k.Led];
            foreach (KeyDef k in F75Layout.Keys) k.Led = k.DefaultLed;
            RemapColors(col);
            EndCalibration();
            SaveSettings(); saveDirty = false;
        }

        void RemapColors(Dictionary<KeyDef, Color> col)
        {
            PushUndoClear();
            Color[] nl = new Color[F75Layout.LedCount];
            for (int i = 0; i < nl.Length; i++) nl[i] = Color.Black;
            foreach (KeyDef k in F75Layout.Keys) nl[k.Led] = col[k];
            Leds = nl;
            Changed();
        }

        void PushUndoClear() { undo.Clear(); } // undo snapshots are per-LED, invalid after remapping

        void BuildRgbTools()
        {
            Panel p = pRgbTools;
            lblSelCount = MakeLabel(p, "ВЫДЕЛИТЬ", 16, 12, 500, 16, Theme.Dim, Theme.F8);
            string[] names = { "Все", "Буквы", "Цифры", "F1–F12", "WASD", "Стрелки", "Служебные", "Снять выделение" };
            string[] ids = { "all", "letters", "digits", "f", "wasd", "arrows", "service", "none" };
            int x = 16;
            for (int i = 0; i < names.Length; i++)
            {
                string id = ids[i];
                int w = TextRenderer.MeasureText(names[i], Theme.F9).Width + 26;
                MakeButton(p, names[i], x, 32, w, 30, delegate { SelectGroup(id); });
                x += w + 6;
            }

            MakeLabel(p, "ИНСТРУМЕНТЫ", 16, 76, 200, 16, Theme.Dim, Theme.F8);
            btnBrush = MakeButton(p, "Кисть", 16, 96, 90, 32, delegate { SetBrush(!BrushMode); });
            tips.SetToolTip(btnBrush, "Выберите цвет и проводите мышью по клавишам.");
            MakeButton(p, "Радуга", 112, 96, 90, 32, delegate { Rainbow(); });
            MakeButton(p, "Случайные", 208, 96, 100, 32, delegate { RandomColors(); });
            MakeButton(p, "Отменить", 314, 96, 100, 32, delegate { Undo(); });

            MakeLabel(p, "Тяните мышью по схеме, чтобы выделить сразу несколько клавиш.\n" +
                         "Ctrl или Shift: добавить к выделению.\n" +
                         "Правый клик по клавише: взять её цвет.\n" +
                         "Цвет применяется сразу, пока двигаете его в палитре.",
                         440, 72, p.Width - 452, 76, Theme.Dim, Theme.F8);
        }

        void BuildBindSide()
        {
            Panel p = pBindSide;
            int w = p.Width - 28;
            MakeLabel(p, "Переназначение", 14, 14, 220, 22, Theme.Text, Theme.F10B);
            MakeLabel(p, "1   ЧТО ПЕРЕНАЗНАЧИТЬ", 14, 46, w, 16, Theme.Dim, Theme.F8);
            lblSource = MakeLabel(p, "", 14, 64, w, 38, Theme.Text, Theme.F9B);
            btnLearn = MakeButton(p, "", 14, 104, w, 30, delegate { OnLearnClicked(); });

            MakeLabel(p, "2   ЧЕМ ОНА СТАНЕТ", 14, 146, w, 16, Theme.Dim, Theme.F8);
            lblStep2Hint = MakeLabel(p, "", 14, 164, w, 32, Theme.Dim, Theme.F8);
            examples = new DarkList(); examples.Location = new Point(8, 198); examples.Size = new Size(p.Width - 16, 214);
            foreach (CatalogItem ci in Catalog.Items)
            {
                bool newCat = examples.Items.Count == 0;
                if (!newCat)
                {
                    object last = examples.Items[examples.Items.Count - 1];
                    ListEntry le = last as ListEntry;
                    newCat = le == null || ((CatalogItem)le.Tag).Cat != ci.Cat;
                }
                if (newCat) examples.Items.Add(new ListHeader(ci.Cat));
                examples.Items.Add(new ListEntry(ci.Name, ci.B.Shortcut(), ci));
            }
            examples.EntryClicked += delegate(ListEntry le)
            {
                if (BindSource < 0) { Info("Сначала выберите клавишу на схеме (шаг 1)."); examples.ClearSelected(); return; }
                CatalogItem ci = (CatalogItem)le.Tag;
                AssignBind(Bind.Parse(ci.B.Type, ci.B.Vks.Length == 0 ? "-" : string.Join(",", Array.ConvertAll(ci.B.Vks, v => v.ToString())), ci.B.Arg));
                examples.ClearSelected();
            };
            p.Controls.Add(examples);

            int half = (w - 8) / 2;
            btnRecord = MakeButton(p, "Сочетание…", 14, 418, half, 30, delegate { OnRecordClicked(); });
            tips.SetToolTip(btnRecord, "Нажмите любое сочетание на клавиатуре, например Ctrl+Shift+Esc.");
            btnRun = MakeButton(p, "Программа…", 22 + half, 418, half, 30, delegate { OnRunClicked(); });
            tips.SetToolTip(btnRun, "Запуск программы, файла или сайта.");
            btnOff = MakeButton(p, "Отключить", 14, 454, half, 30, delegate { AssignBind(Bind.Off()); });
            btnReset = MakeButton(p, "Удалить бинд", 22 + half, 454, half, 30, delegate
            {
                if (BindSource >= 0) DeleteBind(BindSource);
            });
            lblInfo = MakeLabel(p, "", 14, 492, w, 60, Theme.Dim, Theme.F8);
        }

        void BuildBindTools()
        {
            Panel p = pBindTools;
            lblBindCount = MakeLabel(p, "ВСЕ БИНДЫ", 16, 12, 400, 16, Theme.Dim, Theme.F8);
            bindList = new DarkList(); bindList.Location = new Point(10, 32); bindList.Size = new Size(570, 118);
            bindList.EntryClicked += delegate(ListEntry le) { SelectSource((int)le.Tag); };
            p.Controls.Add(bindList);
            swBindsOn = new ToggleSwitch(); swBindsOn.Text = "Бинды включены"; swBindsOn.Location = new Point(600, 32); swBindsOn.Size = new Size(260, 24);
            swBindsOn.CheckedChanged += delegate { bindsOn = swBindsOn.Checked; Changed(); };
            p.Controls.Add(swBindsOn);
            bindList.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) DeleteSelectedBind(); };
            MakeButton(p, "Удалить", 600, 66, 120, 32, delegate { DeleteSelectedBind(); });
            MakeButton(p, "Сбросить все", 728, 66, 140, 32, delegate
            {
                if (Binds.Count == 0) return;
                if (MessageBox.Show(this, "Убрать все бинды?", "AULA F75", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                { Binds.Clear(); SelectSource(-1); Changed(); RefreshBindList(); }
            });
            lblLastKey = MakeLabel(p, "", 600, 104, 284, 50, Theme.Dim, Theme.F8);
        }

        void DeleteSelectedBind()
        {
            ListEntry le = bindList.SelectedItem as ListEntry;
            int src = le != null ? (int)le.Tag : (BindSource >= 0 && Binds.ContainsKey(BindSource) ? BindSource : -1);
            if (src < 0) { Info("Выберите бинд в списке или правой кнопкой мыши нажмите на оранжевую клавишу на схеме."); return; }
            DeleteBind(src);
        }

        public void DeleteBind(int src)
        {
            if (!Binds.Remove(src)) { Info("У «" + F75Layout.SourceName(src) + "» нет бинда."); return; }
            if (BindSource == src) BindSource = -1;
            Info("Бинд удалён: " + F75Layout.SourceName(src) + " снова работает как обычно.");
            Changed(); RefreshBindList(); UpdateBindUi(); kb.Invalidate();
        }

        // ------------------------------------------------------------ modes
        void SetMode(int m)
        {
            StopCapture();
            EndCalibration();
            BindMode = m == 2; FxMode = m == 1;
            tabRgb.Toggled = m == 0; tabFx.Toggled = m == 1; tabBind.Toggled = m == 2;
            pRgbSide.Visible = pRgbTools.Visible = m == 0;
            pFxSide.Visible = pFxTools.Visible = m == 1;
            pBindSide.Visible = pBindTools.Visible = m == 2;
            BindSource = -1;
            UpdateBindUi(); UpdateSelCount();
            kb.Invalidate();
        }

        // ------------------------------------------------------------ effects
        void BuildFxSide()
        {
            Panel p = pFxSide;
            MakeLabel(p, "Готовые варианты", 14, 14, 220, 22, Theme.Text, Theme.F10B);
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Location = new Point(8, 42); flow.Size = new Size(p.Width - 12, p.Height - 48);
            flow.AutoScroll = true; flow.BackColor = Theme.Card;
            flow.HandleCreated += delegate { Theme.DarkScroll(flow.Handle); };
            p.Controls.Add(flow);
            int cw = (flow.Width - 30) / 2;
            AddFlowHeader(flow, "РАСКРАСКИ (можно потом доработать)");
            foreach (FxInfo f in Fx.Statics) AddFxChip(flow, f, cw);
            AddFlowHeader(flow, "АНИМАЦИИ");
            foreach (FxInfo f in Fx.Anims) AddFxChip(flow, f, cw);
        }

        void AddFlowHeader(FlowLayoutPanel flow, string text)
        {
            Label l = new Label(); l.Text = text; l.ForeColor = Theme.Dim; l.Font = Theme.F8;
            l.Size = new Size(flow.Width - 30, 26); l.TextAlign = ContentAlignment.BottomLeft;
            l.Margin = new Padding(4, 6, 4, 2);
            flow.Controls.Add(l);
            flow.SetFlowBreak(l, true);
        }

        void AddFxChip(FlowLayoutPanel flow, FxInfo f, int w)
        {
            FlatButton b = new FlatButton(); b.Text = f.Name; b.Size = new Size(w, 32); b.Margin = new Padding(3);
            string id = f.Id;
            b.Click += delegate { OnFxChip(id); };
            flow.Controls.Add(b);
            fxChips[id] = b;
        }

        void BuildFxTools()
        {
            Panel p = pFxTools;
            MakeLabel(p, "СЕЙЧАС", 16, 12, 200, 16, Theme.Dim, Theme.F8);
            lblFxName = MakeLabel(p, "", 16, 30, 300, 24, Theme.Text, Theme.F10B);
            lblFxHint = MakeLabel(p, "", 16, 56, 300, 48, Theme.Dim, Theme.F8);
            btnFxOff = MakeButton(p, "Остановить анимацию", 16, 110, 180, 32, delegate { StopEffect(); });

            MakeLabel(p, "СКОРОСТЬ", 340, 12, 120, 16, Theme.Dim, Theme.F8);
            lblFxSpeed = MakeLabel(p, "", 500, 10, 60, 18, Theme.Text, Theme.F9B); lblFxSpeed.TextAlign = ContentAlignment.MiddleRight;
            slFxSpeed = new Slider(); slFxSpeed.Minimum = 10; slFxSpeed.Maximum = 300; slFxSpeed.Location = new Point(334, 32); slFxSpeed.Size = new Size(230, 24);
            slFxSpeed.ValueChanged += delegate { fxSpeed = slFxSpeed.Value; lblFxSpeed.Text = fxSpeed + "%"; MarkDirty(); };
            p.Controls.Add(slFxSpeed);
            MakeLabel(p, "ЯРКОСТЬ", 340, 72, 120, 16, Theme.Dim, Theme.F8);
            slBright2 = new Slider(); slBright2.Location = new Point(334, 92); slBright2.Size = new Size(230, 24);
            slBright2.ValueChanged += delegate { slBright.Value = slBright2.Value; };
            p.Controls.Add(slBright2);

            MakeLabel(p, "ЦВЕТА ЭФФЕКТА", 596, 12, 200, 16, Theme.Dim, Theme.F8);
            btnFxC1 = MakeButton(p, "Цвет 1", 596, 30, 100, 30, delegate { fxEditC2 = false; UpdateFxUi(); });
            btnFxC2 = MakeButton(p, "Цвет 2", 702, 30, 100, 30, delegate { fxEditC2 = true; UpdateFxUi(); });
            Color[] pal = {
                Color.FromArgb(255, 30, 40), Color.FromArgb(255, 110, 0), Color.FromArgb(255, 210, 0), Color.FromArgb(60, 255, 60),
                Color.FromArgb(0, 255, 170), Color.FromArgb(0, 210, 255), Color.FromArgb(0, 60, 255), Color.FromArgb(120, 60, 255),
                Color.FromArgb(200, 0, 255), Color.FromArgb(255, 0, 200), Color.White, Color.FromArgb(20, 0, 50) };
            for (int i = 0; i < pal.Length; i++)
            {
                Color c = pal[i];
                FlatButton b = MakeButton(p, "", 596 + (i % 8) * 30, 70 + (i / 8) * 30, 26, 26, delegate { SetFxColor(c); });
                b.Swatch = c; b.Radius = 7;
            }
            MakeButton(p, "Другой…", 716, 100, 86, 26, delegate
            {
                ColorDialog d = new ColorDialog(); d.FullOpen = true; d.Color = fxEditC2 ? fxC2 : fxC1;
                if (d.ShowDialog(this) == DialogResult.OK) SetFxColor(d.Color);
            });
        }

        void SetFxColor(Color c)
        {
            c = Color.FromArgb(c.R, c.G, c.B);
            if (fxEditC2) fxC2 = c; else fxC1 = c;
            // A colour-based static preset is re-applied with the new colour.
            string ls = lastStatic;
            if (activeEffect == null && ls != null && Fx.Find(ls) != null && Fx.Find(ls).UsesColors)
            {
                PushUndo(); Fx.ApplyStatic(ls, Leds, fxC1, fxC2); lastStatic = ls; Changed();
            }
            UpdateFxUi(); MarkDirty();
        }

        string lastStatic, loadedEffect;

        void OnFxChip(string id)
        {
            if (Fx.IsAnim(id))
            {
                activeEffect = id;
                lastStatic = null;
                fxStart = DateTime.Now; fxLast = DateTime.Now;
                KeyRemapper.CollectPresses = id == "reactive" || id == "ripple";
                int dummy; while (KeyRemapper.Presses.TryDequeue(out dummy)) { }
                if (!rgbOn) swRgbOn.Checked = true;
            }
            else
            {
                PushUndo(); // also stops a running animation
                Fx.ApplyStatic(id, Leds, fxC1, fxC2);
                lastStatic = id;
                if (!rgbOn) swRgbOn.Checked = true;
            }
            UpdateFxUi();
            Changed();
        }

        void StopEffect()
        {
            if (activeEffect == null) return;
            activeEffect = null;
            KeyRemapper.CollectPresses = false;
            UpdateFxUi();
            Changed();
        }

        void UpdateFxUi()
        {
            if (lblFxName == null) return;
            foreach (KeyValuePair<string, FlatButton> kv in fxChips) kv.Value.Toggled = kv.Key == activeEffect || (activeEffect == null && kv.Key == lastStatic);
            FxInfo cur = Fx.Find(activeEffect ?? lastStatic ?? "");
            if (activeEffect != null)
            {
                lblFxName.Text = "Анимация: " + cur.Name;
                lblFxHint.Text = "Играет, пока приложение запущено (можно свернуть в трей)." +
                    (activeEffect == "reactive" || activeEffect == "ripple" ? " Нажимайте клавиши!" : "");
            }
            else if (cur != null)
            {
                lblFxName.Text = "Раскраска: " + cur.Name;
                lblFxHint.Text = "Цвета клавиш можно доработать во вкладке «Подсветка».";
            }
            else
            {
                lblFxName.Text = "Свои цвета";
                lblFxHint.Text = "Выберите раскраску или анимацию справа.";
            }
            btnFxOff.Visible = activeEffect != null;
            btnFxC1.Swatch = fxC1; btnFxC2.Swatch = fxC2;
            btnFxC1.Toggled = !fxEditC2; btnFxC2.Toggled = fxEditC2;
            slFxSpeed.Value = fxSpeed; lblFxSpeed.Text = fxSpeed + "%";
            slBright2.Value = brightness;
            UpdateSelCount();
        }

        void OnFxTick()
        {
            if (activeEffect == null || Calibrating) return;
            DateTime now = DateTime.Now;
            float dt = (float)Math.Min(0.2, (now - fxLast).TotalSeconds);
            fxLast = now;
            fx.Render(activeEffect, (now - fxStart).TotalSeconds, dt, fxSpeed / 100f, fxC1, fxC2, fxFrame);
            if (rgbOn) sender.SetFrame(RgbSender.BuildFrame(fxFrame, brightness));
            if (Visible && WindowState != FormWindowState.Minimized && !BindMode) kb.Invalidate();
        }

        // ------------------------------------------------------------ lighting
        public void OnRgbKeyClicked(KeyDef k, bool additive)
        {
            if (k == null) { if (!additive) Selected.Clear(); }
            else if (additive) { if (!Selected.Remove(k)) Selected.Add(k); }
            else { Selected.Clear(); Selected.Add(k); }
            UpdateSelCount(); kb.Invalidate();
        }

        public void SelectKeys(List<KeyDef> keys, bool additive)
        {
            if (!additive) Selected.Clear();
            foreach (KeyDef k in keys) Selected.Add(k);
            UpdateSelCount(); kb.Invalidate();
        }

        void SelectGroup(string id)
        {
            SetBrush(false);
            bool add = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0;
            if (id == "none") { Selected.Clear(); UpdateSelCount(); kb.Invalidate(); return; }
            int[] service = { 0x1B, 0x08, 0x09, 0x14, 0x0D, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0, 0x2E, 0x21, 0x22, 0x23 };
            List<KeyDef> l = new List<KeyDef>();
            foreach (KeyDef k in F75Layout.Keys)
            {
                int v = k.Vk;
                bool m = id == "all"
                    || (id == "letters" && v >= 0x41 && v <= 0x5A)
                    || (id == "digits" && v >= 0x30 && v <= 0x39)
                    || (id == "f" && v >= 0x70 && v <= 0x7B)
                    || (id == "wasd" && (v == 0x57 || v == 0x41 || v == 0x53 || v == 0x44))
                    || (id == "arrows" && v >= 0x25 && v <= 0x28)
                    || (id == "service" && Array.IndexOf(service, v) >= 0);
                if (m) l.Add(k);
            }
            SelectKeys(l, add);
        }

        void UpdateSelCount()
        {
            if (lblSelCount == null) return;
            if (activeEffect != null)
            {
                lblSelCount.ForeColor = Theme.Bound;
                lblSelCount.Text = "СЕЙЧАС ИГРАЕТ АНИМАЦИЯ. Любое изменение цвета здесь её выключит.";
                return;
            }
            lblSelCount.ForeColor = Theme.Dim;
            lblSelCount.Text = Selected.Count == 0 ? "ВЫДЕЛИТЬ" : "ВЫДЕЛИТЬ   ·   выбрано клавиш: " + Selected.Count;
        }

        void SetBrush(bool on)
        {
            BrushMode = on;
            btnBrush.Toggled = on;
            if (on) { Selected.Clear(); UpdateSelCount(); kb.Invalidate(); }
        }

        public void BeginStroke() { PushUndo(); }
        public void PaintKey(KeyDef k)
        {
            if (Leds[k.Led].ToArgb() == current.ToArgb()) return;
            Leds[k.Led] = current; Changed();
        }
        public void EndStroke() { AddRecent(current); }

        public void EyeDrop(KeyDef k) { SetCurrent(Leds[k.Led], false); }

        void SetCurrent(Color c, bool apply)
        {
            current = Color.FromArgb(c.R, c.G, c.B);
            picker.Value = current;
            UpdateCurrentUi();
            if (apply) ApplyCurrent();
            AddRecent(current);
        }

        void ApplyCurrent()
        {
            if (BrushMode) return;
            if (Selected.Count == 0)
            {
                lblSelCount.ForeColor = Theme.Bound;
                lblSelCount.Text = "СНАЧАЛА ВЫДЕЛИТЕ КЛАВИШИ НА СХЕМЕ (или включите кисть)";
                return;
            }
            PushUndo();
            foreach (KeyDef k in Selected) Leds[k.Led] = current;
            Changed();
        }

        void ApplyHex()
        {
            string s = tbHex.Text.Trim().TrimStart('#');
            int v;
            if (s.Length == 6 && int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v))
                SetCurrent(Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255), true);
            else { UpdateCurrentUi(); ApplyCurrent(); }
        }

        void UpdateCurrentUi()
        {
            swCurrent.Swatch = current; swCurrent.Invalidate();
            if (!tbHex.Focused) tbHex.Text = string.Format("#{0:X2}{1:X2}{2:X2}", current.R, current.G, current.B);
        }

        void AddRecent(Color c)
        {
            recent.RemoveAll(x => x.ToArgb() == c.ToArgb());
            recent.Insert(0, c);
            if (recent.Count > recentBtns.Length) recent.RemoveRange(recentBtns.Length, recent.Count - recentBtns.Length);
            RebuildRecent();
            if (!loading) MarkDirty();
        }

        void RebuildRecent()
        {
            for (int i = 0; i < recentBtns.Length; i++)
            {
                recentBtns[i].Visible = i < recent.Count;
                if (i < recent.Count) { recentBtns[i].Swatch = recent[i]; recentBtns[i].Invalidate(); }
            }
            lblRecent.Visible = recent.Count > 0;
        }

        void PushUndo()
        {
            lastStatic = null;
            StopEffect(); // editing colours switches an animation off
            undo.Add((Color[])Leds.Clone());
            if (undo.Count > 60) undo.RemoveAt(0);
        }

        void Undo()
        {
            if (undo.Count == 0) return;
            Leds = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            Changed();
        }

        List<KeyDef> Targets()
        {
            List<KeyDef> t = new List<KeyDef>(Selected.Count > 0 ? (IEnumerable<KeyDef>)Selected : F75Layout.Keys);
            return t;
        }

        void Rainbow()
        {
            List<KeyDef> t = Targets();
            float min = float.MaxValue, max = float.MinValue;
            foreach (KeyDef k in t) { float cx = k.X + k.W / 2; min = Math.Min(min, cx); max = Math.Max(max, cx); }
            PushUndo();
            foreach (KeyDef k in t)
            {
                float cx = k.X + k.W / 2;
                float pos = max > min ? (cx - min) / (max - min) : 0;
                Leds[k.Led] = Hsv.ToRgb(pos * 300f, 1, 1);
            }
            Changed();
        }

        void RandomColors()
        {
            Random r = new Random();
            PushUndo();
            foreach (KeyDef k in Targets()) Leds[k.Led] = Hsv.ToRgb(r.Next(360), 0.85f + (float)r.NextDouble() * 0.15f, 1);
            Changed();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Z && !BindMode && !tbHex.Focused) { Undo(); e.Handled = true; }
            if (e.KeyCode == Keys.Escape && BindMode && BindSource >= 0 && capture == 0) { SelectSource(-1); e.Handled = true; }
            base.OnKeyDown(e);
        }

        // ------------------------------------------------------------ binds
        public void OnBindTargetClicked(int vk, KeyDef k)
        {
            if (capture != 0) return;
            if (k == null && (vk == F75Layout.KnobLeft || vk == F75Layout.KnobRight || vk == F75Layout.KnobPress))
            {
                Info("Ручку компьютер не видит: она работает внутри клавиатуры (меняет яркость подсветки). Переназначить её программой нельзя.");
                return;
            }
            if (BindSource < 0)
            {
                if (vk == 0) { Info("Fn нельзя переназначить: Windows её не видит."); return; }
                SelectSource(vk);
                return;
            }
            if (vk == BindSource) { SelectSource(-1); return; }
            if (vk == 0) { Info("Fn не подходит: Windows её не видит. Выберите другую клавишу."); return; }
            AssignBind(Bind.Key(vk));
        }

        void SelectSource(int vk)
        {
            BindSource = vk;
            if (vk >= 0) Info(vk == F75Layout.KnobLeft || vk == F75Layout.KnobRight || vk == F75Layout.KnobPress
                ? "Ручка шлёт клавиши громкости, поэтому бинд сработает и на кнопках громкости других устройств (например, гарнитуры)."
                : "");
            UpdateBindUi();
            kb.Invalidate();
        }

        void AssignBind(Bind b)
        {
            if (BindSource < 0) return;
            int src = BindSource;
            if (b.Type == "key" && b.Vks.Length > 0 && b.Vks[0] == src) Binds.Remove(src);
            else Binds[src] = b;
            SelectSource(-1);
            Info("Готово: " + F75Layout.SourceName(src) + " → " + b.Describe() + ".");
            Changed();
            RefreshBindList();
        }

        void UpdateBindUi()
        {
            if (lblSource == null) return;
            bool has = BindSource >= 0;
            if (capture == 1)
            {
                lblSource.Text = "Нажмите клавишу на клавиатуре или покрутите ручку…";
                btnLearn.Text = "Отмена";
            }
            else if (!has)
            {
                lblSource.Text = "Нажмите на схеме клавишу";
                btnLearn.Text = "Или нажмите её на клавиатуре…";
            }
            else
            {
                Bind b;
                bool bound = Binds.TryGetValue(BindSource, out b);
                lblSource.Text = F75Layout.SourceName(BindSource) + "\nсейчас: " + (bound ? b.Describe() : "обычная");
                btnLearn.Text = "Выбрать другую";
            }
            btnLearn.Toggled = capture == 1;
            lblStep2Hint.Text = has ? "Нажмите на схеме клавишу-замену или выберите действие:" : "Сначала выберите клавишу в шаге 1.";
            lblStep2Hint.ForeColor = has ? Theme.Text : Theme.Dim;
            btnRecord.Enabled = btnRun.Enabled = btnOff.Enabled = has;
            btnReset.Enabled = has && Binds.ContainsKey(BindSource);
            btnRecord.Text = capture == 2 ? "Нажмите…" : "Сочетание…";
            btnRecord.Toggled = capture == 2;
        }

        void RefreshBindList()
        {
            bindList.Items.Clear();
            foreach (KeyValuePair<int, Bind> kv in Binds)
                bindList.Items.Add(new ListEntry(F75Layout.SourceName(kv.Key) + "   →   " + kv.Value.Describe(), kv.Value.Shortcut(), kv.Key));
            lblBindCount.Text = Binds.Count == 0 ? "ВСЕ БИНДЫ   ·   пока нет" : "ВСЕ БИНДЫ   ·   " + Binds.Count;
        }

        void Info(string s) { if (lblInfo != null) lblInfo.Text = s; }

        void OnLearnClicked()
        {
            if (capture == 1) { StopCapture(); return; }
            if (BindSource >= 0) { SelectSource(-1); return; }
            StartCapture(1);
        }

        void OnRecordClicked()
        {
            if (capture == 2) { StopCapture(); return; }
            if (BindSource < 0) return;
            StartCapture(2);
            Info("Нажмите сочетание целиком и отпустите. Например Ctrl + Shift + Esc.");
        }

        void OnRunClicked()
        {
            if (BindSource < 0) return;
            using (RunDialog d = new RunDialog())
                if (d.ShowDialog(this) == DialogResult.OK) AssignBind(Bind.Run(d.Value));
        }

        void StartCapture(int mode)
        {
            if (Preview) return;
            capture = mode; captureStart = DateTime.Now;
            recKeys.Clear(); recHeld.Clear();
            KeyRemapper.Capture = delegate(int vk, bool up) { BeginInvoke(new Action(delegate { OnCaptured(vk, up); })); return true; };
            UpdateBindUi();
        }

        void StopCapture()
        {
            KeyRemapper.Capture = null;
            if (capture != 0) { capture = 0; UpdateBindUi(); }
        }

        void OnCaptured(int vk, bool up)
        {
            if (capture == 1)
            {
                if (up) return;
                StopCapture();
                SelectSource(vk);
            }
            else if (capture == 2)
            {
                if (!up)
                {
                    recHeld.Add(vk);
                    if (!recKeys.Contains(vk)) recKeys.Add(vk);
                    List<string> n = new List<string>();
                    foreach (int k in recKeys) n.Add(F75Layout.ShortName(k));
                    Info("Сочетание: " + string.Join(" + ", n.ToArray()));
                }
                else
                {
                    recHeld.Remove(vk);
                    if (recHeld.Count == 0 && recKeys.Count > 0)
                    {
                        List<int> keys = new List<int>();
                        foreach (int k in recKeys) if (F75Layout.IsModifier(k)) keys.Add(k);
                        foreach (int k in recKeys) if (!F75Layout.IsModifier(k)) keys.Add(k);
                        StopCapture();
                        AssignBind(keys.Count == 1 ? Bind.Key(keys[0]) : Bind.Combo(keys.ToArray()));
                    }
                }
            }
        }

        void Execute(Bind b)
        {
            try
            {
                if (b.Type == "lock") LockWorkStation();
                else if (b.Type == "run" && b.Arg != "")
                {
                    ProcessStartInfo psi = new ProcessStartInfo(b.Arg);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
            }
            catch (Exception ex)
            {
                tray.ShowBalloonTip(3000, "AULA F75", "Не удалось запустить: " + b.Arg + "\n" + ex.Message, ToolTipIcon.Warning);
            }
        }

        // ------------------------------------------------------------ common
        void MarkDirty() { if (!loading && !Preview) { saveDirty = true; lastChange = DateTime.Now; } }

        // Called after any change: push state to the hook and the keyboard.
        void Changed()
        {
            KeyRemapper.Map = new Dictionary<int, Bind>(Binds);
            KeyRemapper.Enabled = bindsOn;
            sender.Enabled = rgbOn;
            if (Calibrating)
            {
                Color[] f = new Color[F75Layout.LedCount];
                for (int i = 0; i < f.Length; i++) f[i] = Color.Black;
                if (calLed < f.Length) f[calLed] = Color.White;
                sender.SetFrame(RgbSender.BuildFrame(f, 100));
            }
            else if (activeEffect == null) sender.SetFrame(RgbSender.BuildFrame(Leds, brightness));
            kb.Invalidate();
            MarkDirty();
        }

        void OnTick()
        {
            tick++;
            if (capture != 0 && (DateTime.Now - captureStart).TotalSeconds > 10)
            {
                StopCapture();
                Info("Время вышло. Нажмите кнопку ещё раз.");
            }
            if (saveDirty && (DateTime.Now - lastChange).TotalMilliseconds > 400) { saveDirty = false; SaveSettings(); }
            if (rawCount != rawLogged && (DateTime.Now - rawLogTime).TotalSeconds > 2)
            {
                rawLogged = rawCount; rawLogTime = DateTime.Now;
                Diag("raw messages total " + rawCount + (rawError != "" ? " error: " + rawError : ""));
            }
            for (int v = 0xA6; v <= 0xB7; v++)
                if (KeyRemapper.LastSeenTick[v] != prevSeen[v])
                {
                    prevSeen[v] = KeyRemapper.LastSeenTick[v];
                    Diag("hook key " + F75Layout.VkName(v) + " (0x" + v.ToString("X2") + ")");
                }
            if (lblLastKey != null)
            {
                int lv = KeyRemapper.LastVk;
                string txt;
                if (!Preview && !KeyRemapper.Installed) txt = "Ошибка: бинды не смогли запуститься. Перезапустите приложение.";
                else
                    txt = "Последняя нажатая клавиша:\n" + (lv < 0 ? "—" : F75Layout.VkName(lv));
                if (lblLastKey.Text != txt) lblLastKey.Text = txt;
            }
            if (tick % 4 == 0) UpdateStatus();
        }

        bool lastFound;
        DateTime lastProbe = DateTime.MinValue;
        void UpdateStatus()
        {
            bool found;
            if (rgbOn && !Preview) found = sender.Connected;
            else
            {
                if ((DateTime.Now - lastProbe).TotalSeconds > 3) { lastProbe = DateTime.Now; lastFound = Hid.FindPath() != null; }
                found = lastFound;
            }
            if (!found)
            {
                lblStatus.Text = "●  Клавиатура не найдена: подключите кабелем";
                lblStatus.ForeColor = Theme.Bad;
            }
            else
            {
                lblStatus.Text = rgbOn ? "●  Клавиатура подключена" : "●  Подключена · своя подсветка";
                lblStatus.ForeColor = rgbOn ? Theme.Good : Theme.Dim;
            }
        }

        void ShowFromTray() { keepHidden = false; Show();WindowState = FormWindowState.Normal; Activate(); }

        public void ForceExit() { ExitApp(); }

        void ExitApp()
        {
            exiting = true;
            uiTimer.Stop();
            StopCapture();
            if (saveDirty) SaveSettings();
            KeyRemapper.Uninstall();
            sender.Enabled = false;
            sender.Stop();
            tray.Visible = false;
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                StopCapture();
                EndCalibration();
                Hide();
                if (!balloonShown)
                {
                    balloonShown = true;
                    tray.ShowBalloonTip(3000, "AULA F75", "Приложение работает в трее. Выход: правый клик по значку.", ToolTipIcon.Info);
                }
                return;
            }
            if (!exiting)
            {
                if (saveDirty) SaveSettings();
                KeyRemapper.Uninstall(); sender.Enabled = false; sender.Stop(); tray.Visible = false;
            }
            base.OnFormClosing(e);
        }

        // ------------------------------------------------------------ settings
        static string Hex(Color c) { return string.Format("{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }
        static Color FromHex(string s) { int v = Convert.ToInt32(s, 16); return Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255); }

        void SaveSettings()
        {
            if (Preview) return;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# AULA F75 settings");
                sb.AppendLine("rgb " + (rgbOn ? "on" : "off"));
                sb.AppendLine("remap " + (bindsOn ? "on" : "off"));
                sb.AppendLine("brightness " + brightness);
                sb.AppendLine("color " + Hex(current));
                sb.AppendLine("fxspeed " + fxSpeed);
                sb.AppendLine("fxc1 " + Hex(fxC1));
                sb.AppendLine("fxc2 " + Hex(fxC2));
                if (activeEffect != null) sb.AppendLine("effect " + activeEffect);
                if (lastStatic != null) sb.AppendLine("static " + lastStatic);
                if (recent.Count > 0) sb.AppendLine("recent " + string.Join(",", recent.ConvertAll(Hex).ToArray()));
                for (int i = 0; i < F75Layout.Keys.Count; i++)
                    if (F75Layout.Keys[i].Led != F75Layout.Keys[i].DefaultLed) sb.AppendLine("ledmap " + i + " " + F75Layout.Keys[i].Led);
                for (int i = 0; i < Leds.Length; i++) sb.AppendLine("led " + i + " " + Hex(Leds[i]));
                foreach (KeyValuePair<int, Bind> kv in Binds) sb.AppendLine("bind " + kv.Key + " " + kv.Value.Serialize());
                string tmp = settingsPath + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
                if (File.Exists(settingsPath)) File.Delete(settingsPath);
                File.Move(tmp, settingsPath);
            }
            catch (Exception ex) { lblStatus.Text = "Не удалось сохранить настройки: " + ex.Message; lblStatus.ForeColor = Theme.Bad; }
        }

        void LoadSettings()
        {
            loading = true;
            try
            {
                if (!File.Exists(settingsPath)) return;
                foreach (string raw in File.ReadAllLines(settingsPath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] p = line.Split(new char[] { ' ' }, 5);
                    if (p.Length < 2) continue;
                    try
                    {
                        switch (p[0])
                        {
                            case "rgb": rgbOn = p[1] == "on"; break;
                            case "remap": bindsOn = p[1] == "on"; break;
                            case "brightness": brightness = Math.Max(0, Math.Min(100, int.Parse(p[1]))); break;
                            case "color": current = FromHex(p[1]); break;
                            case "fxspeed": fxSpeed = Math.Max(10, Math.Min(300, int.Parse(p[1]))); break;
                            case "fxc1": fxC1 = FromHex(p[1]); break;
                            case "fxc2": fxC2 = FromHex(p[1]); break;
                            case "effect": if (Fx.IsAnim(p[1])) loadedEffect = p[1]; break;
                            case "static": if (Fx.Find(p[1]) != null) lastStatic = p[1]; break;
                            case "recent":
                                foreach (string h in p[1].Split(',')) if (recent.Count < recentBtns.Length) recent.Add(FromHex(h));
                                break;
                            case "led":
                                if (p.Length >= 3) { int i = int.Parse(p[1]); if (i >= 0 && i < Leds.Length) Leds[i] = FromHex(p[2]); }
                                break;
                            case "ledmap":
                                if (p.Length >= 3)
                                {
                                    int ki = int.Parse(p[1]), led = int.Parse(p[2]);
                                    if (ki >= 0 && ki < F75Layout.Keys.Count && led >= 0 && led < F75Layout.LedCount) F75Layout.Keys[ki].Led = led;
                                }
                                break;
                            case "map": // settings from the first version
                                if (p.Length >= 3) { int to = int.Parse(p[2]); Binds[int.Parse(p[1])] = to == 0 ? Bind.Off() : Bind.Key(to); }
                                break;
                            case "bind":
                                if (p.Length >= 4)
                                {
                                    int src = int.Parse(p[1]);
                                    // knob binds are dropped: the knob is not visible to Windows on this keyboard
                                    if (src >= 0xAD && src <= 0xAF) { saveDirty = true; break; }
                                    Binds[src] = Bind.Parse(p[2], p[3], p.Length >= 5 ? p[4] : "");
                                }
                                break;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                swRgbOn.Checked = rgbOn; swBindsOn.Checked = bindsOn;
                slBright.Value = brightness; lblBright.Text = brightness + "%";
                loading = false;
            }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static bool IsAutostart()
        {
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("AulaF75") != null; }
            catch { return false; }
        }
        void SetAutostart(bool on)
        {
            if (Preview) return;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue("AulaF75", "\"" + Application.ExecutablePath + "\" /tray");
                    else k.DeleteValue("AulaF75", false);
                }
            }
            catch (Exception ex) { MessageBox.Show(this, "Не получилось: " + ex.Message, "AULA F75"); }
        }

        // ------------------------------------------------------------ preview
        public void SnapshotDemo(string basePath)
        {
            Rainbow();
            SelectGroup("wasd");
            SetCurrent(Color.White, true);
            Bitmap b = new Bitmap(Width, Height);
            DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
            b.Save(basePath + "-rgb.png");

            StartCalibration();
            foreach (KeyDef k in F75Layout.Keys) if (k.Led == 10 || k.Led == 11 || k.Led == 12) OnCalibrateClick(k);
            Application.DoEvents();
            DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
            b.Save(basePath + "-cal.png");
            EndCalibration();

            SetMode(1);
            OnFxChip("aurora");
            fxStart = DateTime.Now.AddSeconds(-3);
            OnFxTick();
            Application.DoEvents();
            DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
            b.Save(basePath + "-fx.png");
            StopEffect();

            SetMode(2);
            Binds[0x14] = Bind.Key(0xA2);
            Binds[0x7B] = Bind.Combo(0x5B, 0x48);
            Binds[F75Layout.KnobPress] = Bind.Key(0xB3);
            Binds[0x2D] = Bind.Run("https://youtube.com");
            RefreshBindList();
            SelectSource(0x2E);
            Changed();
            Application.DoEvents();
            DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
            b.Save(basePath + "-bind.png");
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 1 && args[0] == "/snapshot")
            {
                MainForm.Preview = true;
                MainForm f = new MainForm(false);
                f.Shown += delegate
                {
                    Application.DoEvents();
                    f.SnapshotDemo(args[1]);
                    f.ForceExit();
                };
                Application.Run(f);
                return;
            }
            bool created;
            using (Mutex m = new Mutex(true, "AulaF75_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Приложение AULA F75 уже запущено: ищите значок в трее у часов.", "AULA F75");
                    return;
                }
                bool hidden = args.Length > 0 && args[0] == "/tray";
                Application.Run(new MainForm(hidden));
            }
        }
    }
}
