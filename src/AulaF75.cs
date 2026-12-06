// AULA F75: per-key RGB + key binds. Built with the .NET Framework csc (C# 5).
// RGB protocol (wired, VID 258A PID 010C, usage page FF00, feature report 6, 520 bytes)
// is taken from OpenRGB MR !3062 (SinowealthKeyboard10cController). It is a live
// "direct" stream: nothing is flashed; the keyboard returns to its own effect when
// the stream stops or the cable is replugged.
// This file: keyboard layout, HID access, RGB streaming, binds and the key hook.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace AulaF75
{
    class KeyDef
    {
        public string Label;
        public int Vk;      // Windows virtual-key code, 0 = invisible to Windows (Fn)
        public int Led;     // LED index in the colour frame (may be changed by calibration)
        public int DefaultLed;
        public float X, Y, W;
    }

    static class F75Layout
    {
        public const int LedCount = 122;
        // The knob sends the media volume keys.
        public const int KnobLeft = 0xAE, KnobRight = 0xAF, KnobPress = 0xAD;
        public static readonly List<KeyDef> Keys = Build();

        static void Add(List<KeyDef> l, string label, int vk, int led, float x, float y, float w)
        {
            KeyDef k = new KeyDef();
            k.Label = label; k.Vk = vk; k.Led = led; k.DefaultLed = led; k.X = x; k.Y = y; k.W = w;
            l.Add(k);
        }

        static List<KeyDef> Build()
        {
            List<KeyDef> l = new List<KeyDef>();
            // Row 0: Esc F1..F12 (LED = col*6 + row)
            Add(l, "Esc", 0x1B, 0, 0, 0, 1);
            float[] fx = { 1.5f, 2.5f, 3.5f, 4.5f, 5.75f, 6.75f, 7.75f, 8.75f, 10f, 11f, 12f, 13f };
            for (int i = 0; i < 12; i++) Add(l, "F" + (i + 1), 0x70 + i, 6 * (i + 1), fx[i], 0, 1);

            float y = 1.25f;
            string[] r1 = { "`", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
            int[] r1v = { 0xC0, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30, 0xBD, 0xBB };
            for (int i = 0; i < 13; i++) Add(l, r1[i], r1v[i], 6 * i + 1, i, y, 1);
            Add(l, "Bksp", 0x08, 79, 13, y, 2);
            Add(l, "Del", 0x2E, 85, 15, y, 1);

            y = 2.25f;
            Add(l, "Tab", 0x09, 2, 0, y, 1.5f);
            string r2 = "QWERTYUIOP";
            for (int i = 0; i < 10; i++) Add(l, r2[i].ToString(), r2[i], 6 * (i + 1) + 2, 1.5f + i, y, 1);
            Add(l, "[", 0xDB, 68, 11.5f, y, 1);
            Add(l, "]", 0xDD, 74, 12.5f, y, 1);
            Add(l, "\\", 0xDC, 80, 13.5f, y, 1.5f);
            Add(l, "PgUp", 0x21, 86, 15, y, 1);

            y = 3.25f;
            Add(l, "Caps", 0x14, 3, 0, y, 1.75f);
            string r3 = "ASDFGHJKL";
            for (int i = 0; i < 9; i++) Add(l, r3[i].ToString(), r3[i], 6 * (i + 1) + 3, 1.75f + i, y, 1);
            Add(l, ";", 0xBA, 63, 10.75f, y, 1);
            Add(l, "'", 0xDE, 69, 11.75f, y, 1);
            Add(l, "Enter", 0x0D, 81, 12.75f, y, 2.25f);
            Add(l, "PgDn", 0x22, 87, 15, y, 1);

            y = 4.25f;
            Add(l, "Shift", 0xA0, 4, 0, y, 2.25f);
            string r4 = "ZXCVBNM";
            for (int i = 0; i < 7; i++) Add(l, r4[i].ToString(), r4[i], 6 * (i + 1) + 4, 2.25f + i, y, 1);
            Add(l, ",", 0xBC, 52, 9.25f, y, 1);
            Add(l, ".", 0xBE, 58, 10.25f, y, 1);
            Add(l, "/", 0xBF, 64, 11.25f, y, 1);
            Add(l, "Shift", 0xA1, 70, 12.25f, y, 1.75f);
            Add(l, "↑", 0x26, 82, 14, y, 1);
            Add(l, "End", 0x23, 88, 15, y, 1);

            y = 5.25f;
            Add(l, "Ctrl", 0xA2, 5, 0, y, 1.25f);
            Add(l, "Win", 0x5B, 11, 1.25f, y, 1.25f);
            Add(l, "Alt", 0xA4, 17, 2.5f, y, 1.25f);
            Add(l, "", 0x20, 35, 3.75f, y, 6.25f);
            Add(l, "Alt", 0xA5, 47, 10, y, 1);
            Add(l, "Fn", 0, 53, 11, y, 1);
            Add(l, "Ctrl", 0xA3, 59, 12, y, 1);
            Add(l, "←", 0x25, 77, 13, y, 1);
            Add(l, "↓", 0x28, 83, 14, y, 1);
            Add(l, "→", 0x27, 89, 15, y, 1);
            return l;
        }

        static Dictionary<int, string> names;
        public static string VkName(int vk)
        {
            if (names == null)
            {
                names = new Dictionary<int, string>();
                foreach (KeyDef k in Keys) if (k.Vk != 0) names[k.Vk] = k.Label;
                int[] v = { 0x1B, 0x08, 0x2E, 0x09, 0x14, 0x0D, 0x21, 0x22, 0x23, 0x24, 0x2D, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C, 0x5D, 0x20,
                            0x25, 0x26, 0x27, 0x28, 0xAF, 0xAE, 0xAD, 0xB3, 0xB0, 0xB1, 0xB2, 0x2C, 0xB7, 0x13, 0x91, 0x90,
                            0xA6, 0xA7, 0xAC, 0xB4, 0x7C, 0x7D, 0x7E };
                string[] n = { "Esc", "Backspace", "Delete", "Tab", "Caps Lock", "Enter", "Page Up", "Page Down", "End", "Home", "Insert",
                               "Shift левый", "Shift правый", "Ctrl левый", "Ctrl правый", "Alt левый", "Alt правый", "Win", "Win правый", "Меню", "Пробел",
                               "Стрелка ←", "Стрелка ↑", "Стрелка →", "Стрелка ↓",
                               "Громкость +", "Громкость −", "Без звука", "Плей / пауза", "След. трек", "Пред. трек", "Стоп",
                               "Print Screen", "Калькулятор", "Pause", "Scroll Lock", "Num Lock",
                               "Назад", "Вперёд", "Браузер", "Почта", "F13", "F14", "F15" };
                for (int i = 0; i < v.Length; i++) names[v[i]] = n[i];
            }
            string s;
            return names.TryGetValue(vk, out s) ? s : ("клавиша №" + vk);
        }

        // Short names for shortcuts: "Ctrl+Shift+T".
        public static string ShortName(int vk)
        {
            switch (vk)
            {
                case 0xA0: case 0xA1: case 0x10: return "Shift";
                case 0xA2: case 0xA3: case 0x11: return "Ctrl";
                case 0xA4: case 0xA5: case 0x12: return "Alt";
                case 0x5B: case 0x5C: return "Win";
                case 0x20: return "Пробел";
                case 0x08: return "Bksp";
                case 0x2E: return "Del";
            }
            if (vk >= 0x25 && vk <= 0x28) return VkName(vk).Replace("Стрелка ", "");
            return VkName(vk);
        }

        public static bool IsModifier(int vk)
        {
            return (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C || (vk >= 0x10 && vk <= 0x12);
        }

        public static string SourceName(int vk)
        {
            if (vk == KnobRight) return "Ручка: поворот вправо";
            if (vk == KnobLeft) return "Ручка: поворот влево";
            if (vk == KnobPress) return "Ручка: нажатие";
            return VkName(vk);
        }
    }

    // ---------------------------------------------------------------- binds
    class Bind
    {
        public string Type;   // key, combo, off, run, lock
        public int[] Vks = new int[0];
        public string Arg = "";

        public static Bind Key(int vk) { Bind b = new Bind(); b.Type = "key"; b.Vks = new int[] { vk }; return b; }
        public static Bind Combo(params int[] vks) { Bind b = new Bind(); b.Type = "combo"; b.Vks = vks; return b; }
        public static Bind Off() { Bind b = new Bind(); b.Type = "off"; return b; }
        public static Bind Lock() { Bind b = new Bind(); b.Type = "lock"; return b; }
        public static Bind Run(string what) { Bind b = new Bind(); b.Type = "run"; b.Arg = what; return b; }

        public bool SameAs(Bind o)
        {
            if (o == null || o.Type != Type || o.Arg != Arg || o.Vks.Length != Vks.Length) return false;
            for (int i = 0; i < Vks.Length; i++) if (Vks[i] != o.Vks[i]) return false;
            return true;
        }

        public string Shortcut()
        {
            if (Type != "combo") return "";
            List<string> p = new List<string>();
            foreach (int v in Vks) p.Add(F75Layout.ShortName(v));
            return string.Join("+", p.ToArray());
        }

        public string Describe()
        {
            foreach (CatalogItem c in Catalog.Items) if (c.B.SameAs(this)) return c.Name;
            switch (Type)
            {
                case "key": return Vks.Length > 0 ? F75Layout.VkName(Vks[0]) : "?";
                case "combo": return Shortcut();
                case "off": return "отключена";
                case "lock": return "Блокировка ПК";
                case "run":
                    string n = Arg;
                    try { if (!Arg.Contains("://")) n = Path.GetFileNameWithoutExtension(Arg); } catch { }
                    return "Запуск: " + n;
            }
            return "?";
        }

        public string Serialize()
        {
            List<string> p = new List<string>();
            foreach (int v in Vks) p.Add(v.ToString());
            return Type + " " + (p.Count == 0 ? "-" : string.Join(",", p.ToArray())) + " " + Arg;
        }

        public static Bind Parse(string type, string vks, string arg)
        {
            Bind b = new Bind();
            b.Type = type;
            if (vks != "-")
            {
                string[] s = vks.Split(',');
                b.Vks = new int[s.Length];
                for (int i = 0; i < s.Length; i++) b.Vks[i] = int.Parse(s[i]);
            }
            b.Arg = arg ?? "";
            return b;
        }
    }

    class CatalogItem
    {
        public string Cat, Name;
        public Bind B;
        public CatalogItem(string cat, string name, Bind b) { Cat = cat; Name = name; B = b; }
    }

    static class Catalog
    {
        const int Ctrl = 0xA2, Shift = 0xA0, Alt = 0xA4, Win = 0x5B;
        public static readonly List<CatalogItem> Items = new List<CatalogItem>
        {
            new CatalogItem("Музыка и звук", "Громкость +", Bind.Key(0xAF)),
            new CatalogItem("Музыка и звук", "Громкость −", Bind.Key(0xAE)),
            new CatalogItem("Музыка и звук", "Без звука", Bind.Key(0xAD)),
            new CatalogItem("Музыка и звук", "Плей / пауза", Bind.Key(0xB3)),
            new CatalogItem("Музыка и звук", "Следующий трек", Bind.Key(0xB0)),
            new CatalogItem("Музыка и звук", "Предыдущий трек", Bind.Key(0xB1)),

            new CatalogItem("Windows", "Голосовой ввод", Bind.Combo(Win, 0x48)),
            new CatalogItem("Windows", "Скриншот области", Bind.Combo(Win, Shift, 0x53)),
            new CatalogItem("Windows", "Показать рабочий стол", Bind.Combo(Win, 0x44)),
            new CatalogItem("Windows", "Открыть проводник", Bind.Combo(Win, 0x45)),
            new CatalogItem("Windows", "Переключить окно", Bind.Combo(Alt, 0x09)),
            new CatalogItem("Windows", "Закрыть окно", Bind.Combo(Alt, 0x73)),
            new CatalogItem("Windows", "Диспетчер задач", Bind.Combo(Ctrl, Shift, 0x1B)),
            new CatalogItem("Windows", "Журнал буфера обмена", Bind.Combo(Win, 0x56)),
            new CatalogItem("Windows", "Эмодзи", Bind.Combo(Win, 0xBE)),
            new CatalogItem("Windows", "Сменить язык", Bind.Combo(Win, 0x20)),
            new CatalogItem("Windows", "Поиск", Bind.Combo(Win, 0x53)),
            new CatalogItem("Windows", "Заблокировать ПК", Bind.Lock()),

            new CatalogItem("Текст", "Копировать", Bind.Combo(Ctrl, 0x43)),
            new CatalogItem("Текст", "Вставить", Bind.Combo(Ctrl, 0x56)),
            new CatalogItem("Текст", "Вырезать", Bind.Combo(Ctrl, 0x58)),
            new CatalogItem("Текст", "Отменить", Bind.Combo(Ctrl, 0x5A)),
            new CatalogItem("Текст", "Повторить", Bind.Combo(Ctrl, 0x59)),
            new CatalogItem("Текст", "Выделить всё", Bind.Combo(Ctrl, 0x41)),
            new CatalogItem("Текст", "Сохранить", Bind.Combo(Ctrl, 0x53)),
            new CatalogItem("Текст", "Найти", Bind.Combo(Ctrl, 0x46)),

            new CatalogItem("Браузер", "Назад", Bind.Key(0xA6)),
            new CatalogItem("Браузер", "Вперёд", Bind.Key(0xA7)),
            new CatalogItem("Браузер", "Обновить страницу", Bind.Key(0x74)),
            new CatalogItem("Браузер", "Новая вкладка", Bind.Combo(Ctrl, 0x54)),
            new CatalogItem("Браузер", "Закрыть вкладку", Bind.Combo(Ctrl, 0x57)),
            new CatalogItem("Браузер", "Вернуть закрытую вкладку", Bind.Combo(Ctrl, Shift, 0x54)),
            new CatalogItem("Браузер", "Следующая вкладка", Bind.Combo(Ctrl, 0x09)),

            new CatalogItem("Запуск", "Калькулятор", Bind.Key(0xB7)),
            new CatalogItem("Запуск", "Браузер", Bind.Key(0xAC)),
            new CatalogItem("Запуск", "Почта", Bind.Key(0xB4)),

            new CatalogItem("Другие клавиши", "Home", Bind.Key(0x24)),
            new CatalogItem("Другие клавиши", "Insert", Bind.Key(0x2D)),
            new CatalogItem("Другие клавиши", "Print Screen", Bind.Key(0x2C)),
            new CatalogItem("Другие клавиши", "Контекстное меню", Bind.Key(0x5D)),
            new CatalogItem("Другие клавиши", "F13 (для OBS, Discord)", Bind.Key(0x7C)),
            new CatalogItem("Другие клавиши", "F14 (для OBS, Discord)", Bind.Key(0x7D)),
            new CatalogItem("Другие клавиши", "F15 (для OBS, Discord)", Bind.Key(0x7E)),
            new CatalogItem("Другие клавиши", "Pause", Bind.Key(0x13)),
            new CatalogItem("Другие клавиши", "Num Lock", Bind.Key(0x90)),
        };
    }

    // ---------------------------------------------------------------- HID
    static class Hid
    {
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, int f);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid g; public int flags; public IntPtr r; }
        [DllImport("setupapi.dll", CharSet = CharSet.Auto)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA did);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SP_DEVICE_INTERFACE_DATA did, IntPtr buf, int size, out int req, IntPtr di);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] static extern IntPtr CreateFile(string n, uint a, uint sh, IntPtr sa, uint cd, uint fl, IntPtr t);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(IntPtr h, byte[] buf, int len);
        [StructLayout(LayoutKind.Sequential)]
        struct CAPS
        {
            public ushort Usage, UsagePage, In, Out, Feat;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] r;
            public ushort a, b, c, d, e, f, g, h, i, j;
        }
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out CAPS c);

        static readonly IntPtr Invalid = new IntPtr(-1);

        // Finds the vendor collection with the 520-byte feature report.
        public static string FindPath()
        {
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == Invalid) return null;
            try
            {
                for (int i = 0; ; i++)
                {
                    SP_DEVICE_INTERFACE_DATA did = new SP_DEVICE_INTERFACE_DATA();
                    did.cbSize = Marshal.SizeOf(did);
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref did)) break;
                    int req;
                    SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    string path;
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref did, buf, req, out req, IntPtr.Zero)) continue;
                        path = Marshal.PtrToStringAuto(new IntPtr(buf.ToInt64() + 4));
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                    if (path == null || path.ToLowerInvariant().IndexOf("vid_258a&pid_010c") < 0) continue;
                    IntPtr h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (h == Invalid) continue;
                    try
                    {
                        IntPtr p;
                        if (!HidD_GetPreparsedData(h, out p)) continue;
                        CAPS c; HidP_GetCaps(p, out c);
                        HidD_FreePreparsedData(p);
                        if (c.UsagePage == 0xFF00 && c.Feat == 520) return path;
                    }
                    finally { CloseHandle(h); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return null;
        }

        public static IntPtr Open(string path)
        {
            IntPtr h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            return h == Invalid ? IntPtr.Zero : h;
        }

        public static bool SetFeature(IntPtr h, byte[] frame)
        {
            return HidD_SetFeature(h, frame, frame.Length);
        }
    }

    // Background thread that streams the colour frame to the keyboard.
    class RgbSender
    {
        readonly object lk = new object();
        byte[] frame;
        bool dirty;
        public volatile bool Enabled;
        public volatile bool Connected;
        IntPtr h = IntPtr.Zero;
        DateTime lastSend = DateTime.MinValue, lastFind = DateTime.MinValue;
        volatile bool stop;
        Thread t;

        public static byte[] BuildFrame(Color[] leds, int brightness)
        {
            byte[] b = new byte[520];
            b[0] = 0x06; b[1] = 0x08; b[4] = 0x01; b[6] = 0x7A; b[7] = 0x01;
            for (int i = 0; i < leds.Length && i < F75Layout.LedCount; i++)
            {
                b[8 + i * 3] = (byte)(leds[i].R * brightness / 100);
                b[8 + i * 3 + 1] = (byte)(leds[i].G * brightness / 100);
                b[8 + i * 3 + 2] = (byte)(leds[i].B * brightness / 100);
            }
            return b;
        }

        public void SetFrame(byte[] f)
        {
            lock (lk) { frame = f; dirty = true; }
        }

        public void Start()
        {
            t = new Thread(Loop);
            t.IsBackground = true;
            t.Start();
        }

        public void Stop()
        {
            stop = true;
            if (t != null) t.Join(500);
            if (h != IntPtr.Zero) { Hid.CloseHandle(h); h = IntPtr.Zero; }
        }

        void Loop()
        {
            while (!stop)
            {
                try
                {
                    if (Enabled)
                    {
                        byte[] f; bool need;
                        lock (lk) { f = frame; need = dirty || (DateTime.Now - lastSend).TotalMilliseconds > 700; }
                        if (need && f != null)
                        {
                            if (h == IntPtr.Zero && (DateTime.Now - lastFind).TotalSeconds > 3)
                            {
                                lastFind = DateTime.Now;
                                string p = Hid.FindPath();
                                if (p != null) h = Hid.Open(p);
                            }
                            if (h != IntPtr.Zero && Hid.SetFeature(h, f))
                            {
                                Connected = true;
                                lastSend = DateTime.Now;
                                lock (lk) { if (frame == f) dirty = false; }
                            }
                            else
                            {
                                if (h != IntPtr.Zero) { Hid.CloseHandle(h); h = IntPtr.Zero; }
                                Connected = false;
                            }
                        }
                    }
                    else
                    {
                        lastSend = DateTime.MinValue;
                        lock (lk) { dirty = true; }
                    }
                }
                catch { Connected = false; }
                Thread.Sleep(30);
            }
        }
    }

    // ------------------------------------------------------------- key hook
    static class KeyRemapper
    {
        public static Dictionary<int, Bind> Map = new Dictionary<int, Bind>();
        public static volatile bool Enabled = true;
        // When set, physical keys go here first (learn / record / calibration).
        // Return true to keep the key from reaching Windows.
        public static Func<int, bool, bool> Capture;
        // Called (on the UI thread) for binds that run something.
        public static Action<Bind> RunAction;

        delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        static LowLevelKeyboardProc proc = HookCallback;
        static IntPtr hook = IntPtr.Zero;
        static readonly HashSet<int> held = new HashSet<int>();
        static readonly IntPtr OwnTag = new IntPtr(0x41554C41); // marks key presses sent by this app

        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, LowLevelKeyboardProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);

        static readonly HashSet<int> Extended = new HashSet<int>(new int[] {
            0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E, 0x5B, 0x5C, 0x5D, 0x90, 0xA3, 0xA5,
            0xA6, 0xA7, 0xAC, 0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3, 0xB4, 0xB7 });

        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        static Thread hookThread;
        static uint hookThreadId;

        // Last physical key seen (for the on-screen "last signal" hint).
        public static volatile int LastVk = -1;
        // Environment.TickCount of the last physical key-down per virtual key.
        public static readonly int[] LastSeenTick = new int[256];
        // Physical key presses for the reactive lighting effects.
        public static readonly System.Collections.Concurrent.ConcurrentQueue<int> Presses = new System.Collections.Concurrent.ConcurrentQueue<int>();
        public static volatile bool CollectPresses;

        // Runs a bind directly (used when the knob is read straight from the device).
        public static void Perform(Bind b)
        {
            switch (b.Type)
            {
                case "key":
                case "combo":
                    if (b.Vks.Length > 0) Send(b.Vks, true, true);
                    break;
                case "run":
                case "lock":
                    if (RunAction != null) RunAction(b);
                    break;
            }
        }

        public static void Tap(int vk) { Send(new int[] { vk }, true, true); }
        public static bool Installed { get { return hook != IntPtr.Zero; } }

        // The hook lives on its own thread with its own message loop, so a busy UI
        // can never make Windows drop it for being too slow.
        public static void Install()
        {
            if (hookThread != null) return;
            ManualResetEvent ready = new ManualResetEvent(false);
            hookThread = new Thread(delegate()
            {
                hookThreadId = GetCurrentThreadId();
                hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
                ready.Set();
                System.Windows.Forms.Application.Run();
                if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            });
            hookThread.IsBackground = true;
            hookThread.Start();
            ready.WaitOne(3000);
        }

        public static void Uninstall()
        {
            if (hookThread == null) return;
            PostThreadMessage(hookThreadId, 0x12, IntPtr.Zero, IntPtr.Zero); // WM_QUIT
            hookThread.Join(1000);
            hookThread = null;
        }

        static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                int vkc = (int)k.vkCode;
                bool injected = (k.flags & 0x10) != 0;
                // Our own output is tagged and always passes. Other injected keys pass too, except the
                // volume keys: Windows delivers the knob's volume signals as injected key presses.
                bool own = k.dwExtraInfo == OwnTag;
                if (!own && (!injected || (vkc >= 0xAD && vkc <= 0xAF)))
                {
                    int vk = vkc;
                    bool up = (k.flags & 0x80) != 0;
                    if (!up)
                    {
                        LastVk = vk;
                        if (vk >= 0 && vk < 256) LastSeenTick[vk] = Environment.TickCount;
                        if (CollectPresses && Presses.Count < 64) Presses.Enqueue(vk);
                    }
                    Func<int, bool, bool> cap = Capture;
                    if (cap != null && cap(vk, up)) return new IntPtr(1);
                    Bind b;
                    if (Enabled && Map.TryGetValue(vk, out b))
                    {
                        switch (b.Type)
                        {
                            case "key":
                                if (b.Vks.Length > 0) Send(new int[] { b.Vks[0] }, !up, up);
                                break;
                            case "combo":
                                if (!up) { if (held.Add(vk)) Send(b.Vks, true, true); }
                                else held.Remove(vk);
                                break;
                            case "run":
                            case "lock":
                                if (!up) { if (held.Add(vk) && RunAction != null) RunAction(b); }
                                else held.Remove(vk);
                                break;
                        }
                        return new IntPtr(1);
                    }
                }
            }
            return CallNextHookEx(hook, nCode, wParam, lParam);
        }

        // Presses (down) and/or releases (up) the keys; releases go in reverse order.
        static void Send(int[] vks, bool down, bool up)
        {
            List<INPUT> list = new List<INPUT>();
            if (down) foreach (int vk in vks) list.Add(Make(vk, false));
            if (up) for (int i = vks.Length - 1; i >= 0; i--) list.Add(Make(vks[i], true));
            if (list.Count > 0) SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        static INPUT Make(int vk, bool up)
        {
            INPUT i = new INPUT();
            i.type = 1;
            i.u.ki.wVk = (ushort)vk;
            i.u.ki.wScan = (ushort)MapVirtualKey((uint)vk, 0);
            uint fl = 0;
            if (Extended.Contains(vk)) fl |= 1;
            if (up) fl |= 2;
            i.u.ki.dwFlags = fl;
            i.u.ki.dwExtraInfo = OwnTag;
            return i;
        }
    }
}
