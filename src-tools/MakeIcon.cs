// Generates icon.ico (16..256 px) and a 256 px preview PNG for the AULA F75 app.
// Build & run: see make-icon.cmd
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class MakeIcon
{
    static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static Color Hue(float h)
    {
        h = ((h % 360) + 360) % 360;
        float x = 1 - Math.Abs((h / 60f) % 2 - 1);
        float r, g, b;
        if (h < 60) { r = 1; g = x; b = 0; } else if (h < 120) { r = x; g = 1; b = 0; }
        else if (h < 180) { r = 0; g = 1; b = x; } else if (h < 240) { r = 0; g = x; b = 1; }
        else if (h < 300) { r = x; g = 0; b = 1; } else { r = 1; g = 0; b = x; }
        return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
    }

    static Bitmap Draw(int s)
    {
        Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float m = s * 0.03f;
            RectangleF bg = new RectangleF(m, m, s - 2 * m, s - 2 * m);
            using (GraphicsPath p = Round(bg, s * 0.22f))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(bg, Color.FromArgb(28, 24, 48), Color.FromArgb(12, 12, 20), 90f))
                    g.FillPath(b, p);
                // soft rainbow glow under the keys
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(s * 0.05f, s * 0.30f, s * 0.90f, s * 0.62f);
                    using (PathGradientBrush pb = new PathGradientBrush(gp))
                    {
                        pb.CenterColor = Color.FromArgb(150, 124, 92, 255);
                        pb.SurroundColors = new Color[] { Color.FromArgb(0, 124, 92, 255) };
                        g.SetClip(p);
                        g.FillPath(pb, gp);
                        g.ResetClip();
                    }
                }
                if (s >= 32)
                    using (Pen pen = new Pen(Color.FromArgb(120, 150, 120, 255), Math.Max(1f, s / 64f)))
                        g.DrawPath(pen, p);
            }

            // keys: 3 rows x 4 + spacebar (fewer at 16 px)
            int cols = s >= 32 ? 4 : 3, rows = s >= 32 ? 3 : 2;
            float x0 = s * 0.17f, x1 = s * 0.83f, y0 = s * 0.22f, y1 = s * 0.78f;
            float gap = Math.Max(1f, s * 0.035f);
            int totalRows = rows + 1;
            float kh = (y1 - y0 - gap * (totalRows - 1)) / totalRows;
            float kw = (x1 - x0 - gap * (cols - 1)) / cols;
            float rad = Math.Max(0.6f, s * 0.035f);
            for (int r = 0; r < totalRows; r++)
            {
                bool space = r == rows;
                int n = space ? 1 : cols;
                for (int c = 0; c < n; c++)
                {
                    float kx = space ? x0 + kw * 0.5f + gap * 0.5f : x0 + c * (kw + gap);
                    float w = space ? (x1 - x0) - kw - gap : kw;
                    float ky = y0 + r * (kh + gap);
                    RectangleF kr = new RectangleF(kx, ky, w, kh);
                    float t = ((kx + w / 2) - x0) / (x1 - x0);
                    Color col = Hue(270 - t * 230 + r * 18);
                    using (GraphicsPath kp = Round(kr, rad))
                    {
                        using (SolidBrush b = new SolidBrush(col)) g.FillPath(b, kp);
                        if (s >= 48)
                        {
                            RectangleF top = new RectangleF(kr.X, kr.Y, kr.Width, kr.Height * 0.5f);
                            g.SetClip(kp);
                            using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(top.X, top.Y - 1, top.Width, top.Height + 2),
                                Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                                g.FillRectangle(lb, top);
                            g.ResetClip();
                        }
                    }
                }
            }
        }
        return bmp;
    }

    static byte[] Png(Bitmap b) { using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); return ms.ToArray(); } }

    // 32-bit DIB entry (BITMAPINFOHEADER + bottom-up BGRA + AND mask), for small sizes.
    static byte[] Dib(Bitmap b)
    {
        int s = b.Width;
        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(ms))
        {
            w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int y = s - 1; y >= 0; y--)
                for (int x = 0; x < s; x++)
                {
                    Color c = b.GetPixel(x, y);
                    w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A);
                }
            int stride = ((s + 31) / 32) * 4;
            for (int y = 0; y < s; y++) w.Write(new byte[stride]);
            return ms.ToArray();
        }
    }

    static void Main(string[] args)
    {
        string outIco = args[0], outPng = args[1];
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        byte[][] data = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
            using (Bitmap b = Draw(sizes[i]))
            {
                data[i] = sizes[i] >= 128 ? Png(b) : Dib(b);
                if (sizes[i] == 256) b.Save(outPng, ImageFormat.Png);
            }
        using (FileStream fs = File.Create(outIco))
        using (BinaryWriter w = new BinaryWriter(fs))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(data[i].Length); w.Write(offset);
                offset += data[i].Length;
            }
            foreach (byte[] d in data) w.Write(d);
        }
    }
}
