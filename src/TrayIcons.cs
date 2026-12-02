using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Pauselune
{
    public static class TrayIcons
    {
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
        public static bool LightTaskbar()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key != null && Convert.ToInt32(key.GetValue("SystemUsesLightTheme", 0)) == 1;
        }
        public static Icon Create(IconStyle style, double remaining, int minutes, bool rest, bool paused, bool light)
        {
            using (var bitmap = Render(style, remaining, minutes, rest, paused, light, 64))
            {
                IntPtr handle = bitmap.GetHicon();
                try { using (var borrowed = Icon.FromHandle(handle)) return (Icon)borrowed.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }
        public static Bitmap Render(IconStyle style, double remaining, int minutes, bool rest, bool paused, bool light, int size)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / 64f, size / 64f);
                Color foreground = light ? (rest ? Color.FromArgb(155, 85, 27) : Color.FromArgb(20, 100, 82))
                                         : (rest ? Color.FromArgb(255, 206, 145) : Color.FromArgb(178, 245, 218));
                if (paused && style != IconStyle.Minutes) foreground = light ? Color.FromArgb(80, 95, 100) : Color.FromArgb(193, 205, 211);
                Color track = light ? Color.FromArgb(65, 24, 44, 45) : Color.FromArgb(100, 218, 237, 233);
                using (var ink = new SolidBrush(foreground))
                using (var trackBrush = new SolidBrush(track))
                using (var pen = new Pen(foreground, 8))
                using (var trackPen = new Pen(track, 8))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    remaining = Math.Max(0, Math.Min(1, remaining));
                    switch (style)
                    {
                        case IconStyle.Orbit:
                            g.DrawEllipse(trackPen, 7, 7, 50, 50);
                            if (remaining > .002) g.DrawArc(pen, 7, 7, 50, 50, -90, (float)(359.9 * remaining));
                            g.FillEllipse(ink, 27, 27, 10, 10);
                            break;
                        case IconStyle.Capsule:
                            using (var outline = new Pen(foreground, 4))
                            using (var capsule = Rounded(new RectangleF(16, 3, 32, 58), 15))
                            {
                                g.FillPath(trackBrush, capsule); g.DrawPath(outline, capsule);
                                if (remaining > .01)
                                {
                                    var old = g.Save(); g.SetClip(capsule);
                                    g.FillRectangle(ink, 16, (float)(61 - remaining * 58), 32, (float)(remaining * 58)); g.Restore(old);
                                }
                            }
                            break;
                        case IconStyle.Minutes:
                            string text = minutes.ToString();
                            using (var path = new GraphicsPath())
                            using (var font = new FontFamily("Segoe UI"))
                            using (var edge = new Pen(light ? Color.FromArgb(90, 255, 255, 255) : Color.FromArgb(120, 7, 22, 20), 2))
                            using (var digits = new SolidBrush(light ? Color.FromArgb(25, 51, 45) : Color.FromArgb(228, 255, 243)))
                            {
                                path.AddString(text, font, (int)FontStyle.Bold, 64, new PointF(0, 0), StringFormat.GenericTypographic);
                                RectangleF bounds = path.GetBounds();
                                float scale = Math.Min(60 / bounds.Width, 52 / bounds.Height);
                                using (var transform = new Matrix())
                                {
                                    transform.Translate(32, 32); transform.Scale(scale, scale);
                                    transform.Translate(-bounds.X - bounds.Width / 2, -bounds.Y - bounds.Height / 2);
                                    path.Transform(transform);
                                }
                                g.DrawPath(edge, path); g.FillPath(digits, path);
                            }
                            break;
                        case IconStyle.Segments:
                            for (int i = 0; i < 12; i++)
                                g.DrawArc(i < Math.Ceiling(remaining * 12) ? pen : trackPen, 7, 7, 50, 50, -88 + i * 30, 15);
                            break;
                        case IconStyle.Steps:
                            for (int i = 0; i < 4; i++)
                            {
                                float height = 22 + i * 11;
                                using (var bar = Rounded(new RectangleF(3 + i * 15, 59 - height, 10, height), 4))
                                    g.FillPath(i < Math.Ceiling(remaining * 4) ? ink : trackBrush, bar);
                            }
                            break;
                        case IconStyle.Line:
                            g.DrawLine(trackPen, 8, 34, 56, 34);
                            if (remaining > .002) g.DrawLine(pen, 8, 34, 8 + 48 * (float)remaining, 34);
                            break;
                        case IconStyle.Gauge:
                            g.DrawArc(trackPen, 8, 14, 48, 48, 180, 180);
                            if (remaining > .002) g.DrawArc(pen, 8, 14, 48, 48, 180, (float)(180 * remaining));
                            g.FillEllipse(ink, 29, 47, 6, 6);
                            break;
                        case IconStyle.Dots:
                            using (var off = new SolidBrush(Color.FromArgb(150, track)))
                            for (int i = 0; i < 4; i++)
                            {
                                float x = 1 + i * 16;
                                g.FillEllipse(off, x, 25, 14, 14);
                                float fill = (float)Math.Max(0, Math.Min(1, remaining * 4 - i));
                                if (fill > 0)
                                {
                                    var saved = g.Save();
                                    g.SetClip(new RectangleF(x, 25, 14 * fill, 14));
                                    g.FillEllipse(ink, x, 25, 14, 14);
                                    g.Restore(saved);
                                }
                            }
                            break;
                        case IconStyle.Battery:
                            using (var outline = new Pen(foreground, 3))
                            using (var body = Rounded(new RectangleF(4, 19, 49, 26), 5))
                            {
                                g.DrawPath(outline, body);
                                g.FillRectangle(ink, 55, 28, 5, 8);
                                g.FillRectangle(trackBrush, 8, 23, 41, 18);
                                g.FillRectangle(ink, 8, 23, 41 * (float)remaining, 18);
                            }
                            break;
                    }
                }
            }
            return bitmap;
        }
        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2; var p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }
    }
}
