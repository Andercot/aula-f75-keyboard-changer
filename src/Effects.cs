// Ready-made lighting: static colour presets and live animations.
using System;
using System.Collections.Generic;
using System.Drawing;

namespace AulaF75
{
    class FxInfo
    {
        public string Id, Name;
        public bool UsesColors;
        public FxInfo(string id, string name, bool usesColors) { Id = id; Name = name; UsesColors = usesColors; }
    }

    static class Fx
    {
        public static readonly List<FxInfo> Statics = new List<FxInfo>
        {
            new FxInfo("rainbow_h", "Радуга", false),
            new FxInfo("rainbow_v", "Радуга ↕", false),
            new FxInfo("sunset", "Закат", false),
            new FxInfo("ocean", "Океан", false),
            new FxInfo("forest", "Лес", false),
            new FxInfo("fire_s", "Пламя", false),
            new FxInfo("ice", "Лёд", false),
            new FxInfo("synthwave", "Синтвейв", false),
            new FxInfo("cyber", "Киберпанк", false),
            new FxInfo("gaming", "Игровая", false),
            new FxInfo("police", "Полиция", false),
            new FxInfo("pastel", "Пастель", false),
            new FxInfo("matrix_s", "Матрица", false),
            new FxInfo("candy", "Конфета", false),
            new FxInfo("white", "Белый", false),
            new FxInfo("warm", "Тёплый", false),
            new FxInfo("letters", "Только буквы", false),
            new FxInfo("gradient", "Свой градиент", true),
            new FxInfo("twotone", "Два цвета", true),
        };

        public static readonly List<FxInfo> Anims = new List<FxInfo>
        {
            new FxInfo("wave", "Радужная волна", false),
            new FxInfo("spiral", "Спираль", false),
            new FxInfo("cycle", "Смена цветов", false),
            new FxInfo("aurora", "Сияние", false),
            new FxInfo("fire", "Огонь", false),
            new FxInfo("matrix", "Матрица", false),
            new FxInfo("breath", "Дыхание", true),
            new FxInfo("colorwave", "Волна цвета", true),
            new FxInfo("stars", "Звёзды", true),
            new FxInfo("reactive", "Отклик на нажатия", true),
            new FxInfo("ripple", "Круги от нажатий", true),
        };

        public static FxInfo Find(string id)
        {
            foreach (FxInfo f in Statics) if (f.Id == id) return f;
            foreach (FxInfo f in Anims) if (f.Id == id) return f;
            return null;
        }

        public static bool IsAnim(string id)
        {
            foreach (FxInfo f in Anims) if (f.Id == id) return true;
            return false;
        }

        // ---- colour helpers
        public static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static Color Lerp(Color a, Color b, float t)
        {
            t = Clamp(t);
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        public static Color Scale(Color c, float v) { v = Clamp(v); return Color.FromArgb((int)(c.R * v), (int)(c.G * v), (int)(c.B * v)); }
        public static Color Hue(float h) { return Hsv.ToRgb(h, 1, 1); }
        public static Color Grad3(float t, Color a, Color b, Color c) { t = Clamp(t); return t < 0.5f ? Lerp(a, b, t * 2) : Lerp(b, c, (t - 0.5f) * 2); }
        public static float Cx(KeyDef k) { return (k.X + k.W / 2f) / 16f; }
        public static float Cy(KeyDef k) { return (k.Y + 0.5f) / 6.25f; }

        static bool Letter(KeyDef k) { return k.Vk >= 0x41 && k.Vk <= 0x5A; }
        static bool Digit(KeyDef k) { return k.Vk >= 0x30 && k.Vk <= 0x39; }

        // Writes a static preset into the per-LED colour array.
        public static void ApplyStatic(string id, Color[] leds, Color c1, Color c2)
        {
            Random rnd = new Random(7);
            foreach (KeyDef k in F75Layout.Keys)
            {
                float x = Cx(k), y = Cy(k);
                Color c = Color.White;
                switch (id)
                {
                    case "rainbow_h": c = Hue(x * 300); break;
                    case "rainbow_v": c = Hue(y * 300); break;
                    case "sunset": c = Grad3(x, Color.FromArgb(255, 110, 0), Color.FromArgb(255, 30, 100), Color.FromArgb(130, 20, 220)); break;
                    case "ocean": c = Grad3(x, Color.FromArgb(0, 30, 255), Color.FromArgb(0, 150, 255), Color.FromArgb(0, 255, 200)); break;
                    case "forest": c = Grad3(y, Color.FromArgb(190, 255, 40), Color.FromArgb(30, 210, 40), Color.FromArgb(0, 110, 40)); break;
                    case "fire_s": c = Grad3(y, Color.FromArgb(255, 220, 0), Color.FromArgb(255, 90, 0), Color.FromArgb(255, 0, 0)); break;
                    case "ice": c = Grad3(y, Color.White, Color.FromArgb(120, 210, 255), Color.FromArgb(30, 80, 255)); break;
                    case "synthwave": c = Grad3(y, Color.FromArgb(90, 0, 255), Color.FromArgb(255, 0, 170), Color.FromArgb(255, 140, 0)); break;
                    case "cyber": c = Letter(k) || Digit(k) ? Color.FromArgb(255, 0, 180) : Color.FromArgb(0, 230, 255); break;
                    case "gaming":
                        c = Color.FromArgb(25, 25, 90);
                        if (k.Vk == 0x57 || k.Vk == 0x41 || k.Vk == 0x53 || k.Vk == 0x44 || k.Vk == 0x1B || (k.Vk >= 0x25 && k.Vk <= 0x28)) c = Color.FromArgb(255, 0, 0);
                        else if (k.Vk >= 0x31 && k.Vk <= 0x35) c = Color.FromArgb(255, 200, 0);
                        else if (k.Vk == 0xA0 || k.Vk == 0xA2 || k.Vk == 0x20 || k.Vk == 0x09 || k.Vk == 0x14 || k.Vk == 0xA4 || k.Vk == 0x51 || k.Vk == 0x45 || k.Vk == 0x52 || k.Vk == 0x46) c = Color.FromArgb(255, 110, 0);
                        else if (k.Vk >= 0x70 && k.Vk <= 0x7B) c = Color.FromArgb(120, 0, 255);
                        break;
                    case "police": c = x < 0.5f ? Color.FromArgb(255, 0, 0) : Color.FromArgb(0, 40, 255); break;
                    case "pastel": c = Hsv.ToRgb(x * 360 + y * 60, 0.35f, 1); break;
                    case "matrix_s": c = Scale(Color.FromArgb(0, 255, 70), 0.25f + (float)rnd.NextDouble() * 0.75f); break;
                    case "candy": c = Hsv.ToRgb(rnd.Next(360), 0.55f, 1); break;
                    case "white": c = Color.White; break;
                    case "warm": c = Color.FromArgb(255, 160, 70); break;
                    case "letters": c = Letter(k) ? Color.White : Color.Black; break;
                    case "gradient": c = Lerp(c1, c2, x); break;
                    case "twotone": c = Letter(k) || Digit(k) ? c1 : c2; break;
                }
                leds[k.Led] = c;
            }
        }
    }

    // State for the live animations.
    class FxEngine
    {
        readonly Random rnd = new Random();
        readonly Dictionary<KeyDef, float> heat = new Dictionary<KeyDef, float>();
        readonly List<float[]> ripples = new List<float[]>(); // x, y (key units), age
        readonly float[] drops = new float[16], dropSpeed = new float[16];
        readonly Dictionary<int, KeyDef> byVk = new Dictionary<int, KeyDef>();

        public FxEngine()
        {
            foreach (KeyDef k in F75Layout.Keys) if (k.Vk != 0 && !byVk.ContainsKey(k.Vk)) byVk[k.Vk] = k;
            for (int i = 0; i < 16; i++) { drops[i] = -(float)rnd.NextDouble() * 8; dropSpeed[i] = 2 + (float)rnd.NextDouble() * 3; }
        }

        float Heat(KeyDef k) { float h; return heat.TryGetValue(k, out h) ? h : 0; }

        public void Render(string id, double t, float dt, float speed, Color c1, Color c2, Color[] frame)
        {
            for (int i = 0; i < frame.Length; i++) frame[i] = Color.Black;

            // presses for the reactive effects
            int vk;
            while (KeyRemapper.Presses.TryDequeue(out vk))
            {
                KeyDef k;
                if (!byVk.TryGetValue(vk, out k)) continue;
                heat[k] = 1;
                ripples.Add(new float[] { k.X + k.W / 2, k.Y + 0.5f, 0 });
            }

            if (id == "stars")
            {
                float spawn = 7f * speed * dt;
                while (spawn > 0)
                {
                    if (rnd.NextDouble() < spawn) heat[F75Layout.Keys[rnd.Next(F75Layout.Keys.Count)]] = 1;
                    spawn -= 1;
                }
            }
            float decay = (id == "stars" ? 0.7f : 1.4f) * speed * dt;
            List<KeyDef> keys = new List<KeyDef>(heat.Keys);
            foreach (KeyDef k in keys) { float h = heat[k] - decay; if (h <= 0) heat.Remove(k); else heat[k] = h; }
            for (int i = ripples.Count - 1; i >= 0; i--) { ripples[i][2] += dt * speed; if (ripples[i][2] > 1.8f) ripples.RemoveAt(i); }
            if (id == "matrix")
                for (int i = 0; i < 16; i++)
                {
                    drops[i] += dropSpeed[i] * speed * dt;
                    if (drops[i] > 10) { drops[i] = -(float)rnd.NextDouble() * 4; dropSpeed[i] = 2 + (float)rnd.NextDouble() * 3; }
                }

            float tt = (float)t;
            foreach (KeyDef k in F75Layout.Keys)
            {
                float x = Fx.Cx(k), y = Fx.Cy(k);
                Color c = Color.Black;
                switch (id)
                {
                    case "wave": c = Fx.Hue(x * 360 - tt * 90 * speed); break;
                    case "spiral":
                        {
                            double a = Math.Atan2((y - 0.5) * 6.25, (x - 0.5) * 16) * 180 / Math.PI;
                            c = Fx.Hue((float)a + tt * 120 * speed);
                        }
                        break;
                    case "cycle": c = Fx.Hue(tt * 40 * speed); break;
                    case "aurora":
                        {
                            float h = 140 + 70 * (float)Math.Sin(x * 4 + tt * 0.6f * speed) + 30 * (float)Math.Sin(y * 3 - tt * 0.4f * speed);
                            float v = 0.55f + 0.45f * (float)Math.Sin(x * 6 - tt * 0.8f * speed + y * 2);
                            c = Hsv.ToRgb(h, 0.9f, Fx.Clamp(v));
                        }
                        break;
                    case "fire":
                        {
                            float fl = 0.7f + 0.3f * (float)(Math.Sin(tt * 7 * speed + k.X * 2.3 + k.Y * 1.1) * Math.Sin(tt * 3.1 * speed + k.X));
                            float h = Fx.Clamp(y * 1.15f * fl - 0.05f);
                            c = h < 0.5f ? Fx.Lerp(Color.FromArgb(40, 0, 0), Color.FromArgb(255, 0, 0), h * 2) : Fx.Lerp(Color.FromArgb(255, 0, 0), Color.FromArgb(255, 190, 0), (h - 0.5f) * 2);
                        }
                        break;
                    case "matrix":
                        {
                            int col = Math.Max(0, Math.Min(15, (int)(k.X + k.W / 2)));
                            float d = drops[col] - (k.Y + 0.5f);
                            if (d >= 0 && d < 0.6f) c = Color.FromArgb(190, 255, 190);
                            else if (d >= 0 && d < 3.5f) c = Fx.Lerp(Color.FromArgb(0, 20, 0), Color.FromArgb(0, 255, 70), 1 - d / 3.5f);
                            else c = Color.FromArgb(0, 20, 0);
                        }
                        break;
                    case "breath":
                        c = Fx.Scale(c1, 0.5f - 0.5f * (float)Math.Cos(tt * Math.PI * 2 * 0.35 * speed));
                        break;
                    case "colorwave":
                        {
                            float p = (float)((tt * 0.3 * speed) % 1.0) * 1.4f - 0.2f;
                            c = Fx.Lerp(c2, c1, 1 - Math.Abs(x - p) * 5);
                        }
                        break;
                    case "stars":
                    case "reactive":
                        c = Fx.Lerp(Fx.Scale(c2, 0.35f), c1, Heat(k));
                        break;
                    case "ripple":
                        {
                            float best = 0;
                            float kx = k.X + k.W / 2, ky = k.Y + 0.5f;
                            foreach (float[] r in ripples)
                            {
                                float rad = r[2] * 9;
                                float d = (float)Math.Sqrt((kx - r[0]) * (kx - r[0]) + (ky - r[1]) * (ky - r[1]));
                                float v = (1 - Math.Abs(d - rad) / 1.3f) * (1 - r[2] / 1.8f);
                                if (v > best) best = v;
                            }
                            c = Fx.Lerp(Fx.Scale(c2, 0.35f), c1, best);
                        }
                        break;
                }
                frame[k.Led] = c;
            }
        }
    }
}
