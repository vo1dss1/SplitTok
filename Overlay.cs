using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SplitTok {
    // QR version 5-L, byte mode, mask 0. Supports up to 106 UTF-8 bytes.
    public static class Qr {
        const int N = 37;
        static int Mul(int x, int y) {
            int z = 0;
            for (int i = 7; i >= 0; i--) {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return z;
        }
        static byte[] Ecc(byte[] data) {
            int[] g = new int[26]; g[25] = 1; int root = 1;
            for (int i = 0; i < 26; i++) {
                for (int j = 0; j < 26; j++) {
                    g[j] = Mul(g[j], root);
                    if (j + 1 < 26) g[j] ^= g[j + 1];
                }
                root = Mul(root, 2);
            }
            byte[] r = new byte[26];
            foreach (byte b in data) {
                int factor = b ^ r[0];
                for (int j = 0; j < 26; j++) r[j] = (byte)((j + 1 < 26 ? r[j + 1] : 0) ^ Mul(g[j], factor));
            }
            return r;
        }
        public static bool[,] Encode(string text) {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            if (bytes.Length > 106) throw new InvalidOperationException("Для QR ссылка должна занимать не более 106 байт UTF-8.");
            var bits = new System.Collections.Generic.List<int>();
            Action<int, int> add = (v, n) => { for (int i = n - 1; i >= 0; i--) bits.Add((v >> i) & 1); };
            add(4, 4); add(bytes.Length, 8); foreach (byte b in bytes) add(b, 8);
            add(0, Math.Min(4, 864 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(0);
            var data = new System.Collections.Generic.List<byte>();
            for (int i = 0; i < bits.Count; i += 8) { int b = 0; for (int j = 0; j < 8; j++) b = (b << 1) | bits[i + j]; data.Add((byte)b); }
            for (int i = 0; data.Count < 108; i++) data.Add((byte)(i % 2 == 0 ? 0xEC : 0x11));
            byte[] code = new byte[134]; data.CopyTo(code, 0); Ecc(data.ToArray()).CopyTo(code, 108);
            bool[,] m = new bool[N, N], fixedCell = new bool[N, N];
            Action<int, int, bool> put = (x, y, v) => { if (x >= 0 && y >= 0 && x < N && y < N) { m[x, y] = v; fixedCell[x, y] = true; } };
            for (int i = 0; i < N; i++) { put(6, i, i % 2 == 0); put(i, 6, i % 2 == 0); }
            foreach (int[] center in new[] { new[] { 3, 3 }, new[] { N - 4, 3 }, new[] { 3, N - 4 } }) {
                for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++) {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy)); put(center[0] + dx, center[1] + dy, dist != 2 && dist != 4);
                }
            }
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                put(30 + dx, 30 + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            int format = 0x77C4;
            Func<int, bool> bit = i => ((format >> i) & 1) != 0;
            for (int i = 0; i <= 5; i++) put(8, i, bit(i));
            put(8, 7, bit(6)); put(8, 8, bit(7)); put(7, 8, bit(8));
            for (int i = 9; i < 15; i++) put(14 - i, 8, bit(i));
            for (int i = 0; i < 8; i++) put(N - 1 - i, 8, bit(i));
            for (int i = 8; i < 15; i++) put(8, N - 15 + i, bit(i));
            put(8, N - 8, true);
            int k = 0;
            for (int right = N - 1; right >= 1; right -= 2) {
                if (right == 6) right = 5;
                for (int vert = 0; vert < N; vert++) {
                    int y = ((right + 1) & 2) == 0 ? N - 1 - vert : vert;
                    for (int j = 0; j < 2; j++) {
                        int x = right - j; if (fixedCell[x, y]) continue;
                        bool b = k < code.Length * 8 && ((code[k >> 3] >> (7 - (k & 7))) & 1) != 0;
                        m[x, y] = b ^ ((x + y) % 2 == 0); k++;
                    }
                }
            }
            return m;
        }
    }
    public static class Overlay {
        static Brush BrushOf(string value, string fallback) {
            try { return (Brush)new BrushConverter().ConvertFromString(value); }
            catch { return (Brush)new BrushConverter().ConvertFromString(fallback); }
        }
        static void Box(DrawingContext dc, Brush brush, double x, double y, double w, double h, double r) {
            dc.DrawRoundedRectangle(brush, null, new Rect(x, y, w, h), r, r);
        }
        static void Text(DrawingContext dc, string s, string font, double size, Brush brush, double x, double y, double width) {
            if (String.IsNullOrWhiteSpace(s)) return;
            var t = new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(font), size, brush, 1.0);
            t.MaxTextWidth = width; t.TextAlignment = TextAlignment.Center; t.MaxLineCount = 5; t.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(t, new Point(x - width / 2, y - t.Height / 2));
        }
        static void DrawQr(DrawingContext dc, string url, double x, double y, double size) {
            bool[,] matrix = Qr.Encode(url); double unit = size / 45;
            Box(dc, Brushes.White, x, y, size, size, 0);
            for (int i = 0; i < 37; i++) for (int j = 0; j < 37; j++)
                if (matrix[i, j]) dc.DrawRectangle(Brushes.Black, null, new Rect(x + (i + 4) * unit, y + (j + 4) * unit, unit + 0.1, unit + 0.1));
        }
        static void Logo(DrawingContext dc, string path, double x, double y, double size) {
            if (String.IsNullOrEmpty(path) || !File.Exists(path)) return;
            var img = new BitmapImage(); img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad;
            img.UriSource = new Uri(path); img.DecodePixelWidth = 256; img.EndInit();
            dc.DrawImage(img, new Rect(x, y, size, size));
        }
        public static BitmapSource Render(Project p, Link link, bool end) {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen()) {
                if (end) {
                    Box(dc, BrushOf("#211A34", "#211A34"), 0, 0, 1080, 1920, 0);
                    Logo(dc, link.Logo, 410, 350, 260);
                    Text(dc, "РЕКЛАМА", "Segoe UI", 36, Brushes.White, 540, 620, 900);
                    Text(dc, link.Name, "Segoe UI", 82, Brushes.White, 540, 770, 930);
                    Text(dc, String.IsNullOrWhiteSpace(p.Ad.Text) ? link.Offer : p.Ad.Text, "Segoe UI", 52, Brushes.White, 540, 940, 900);
                    if (p.Ad.Mode == "Финальный экран" || p.Ad.Mode == "QR-код") DrawQr(dc, link.Url, 365, 1080, 350);
                    Text(dc, p.Ad.CTA, "Segoe UI", 44, Brushes.White, 540, 1550, 900);
                } else {
                    var c = p.Caption;
                    Text(dc, c.Text, c.Font, c.Size, Brushes.Black, c.X * 1080 + 3, c.Y * 1920 + 4, 960);
                    Text(dc, c.Text, c.Font, c.Size, BrushOf(c.Color, "#FFFFFF"), c.X * 1080, c.Y * 1920, 960);
                    if (link != null && p.Ad.Mode != "Финальный экран" && p.Ad.Mode != "Видео") {
                        double x = p.Ad.X * 1080, y = p.Ad.Y * 1920;
                        if (p.Ad.Mode == "QR-код") {
                            x = Math.Max(135, Math.Min(945, x)); y = Math.Max(180, Math.Min(1710, y));
                            DrawQr(dc, link.Url, x - 120, y - 150, 240);
                            Text(dc, "Реклама · " + p.Ad.CTA, "Segoe UI", 34, Brushes.White, x, y + 120, 500);
                        } else {
                            Box(dc, BrushOf("#DD211A34", "#211A34"), Math.Max(0, Math.Min(260, x - 410)), y - 88, 820, 176, 32);
                            Text(dc, "Реклама · " + (String.IsNullOrWhiteSpace(p.Ad.Text) ? link.Offer : p.Ad.Text), "Segoe UI", 38, Brushes.White, Math.Max(410, Math.Min(670, x)), y - 28, 760);
                            Text(dc, p.Ad.CTA, "Segoe UI", 30, Brushes.White, Math.Max(410, Math.Min(670, x)), y + 40, 760);
                        }
                    }
                }
            }
            var bitmap = new RenderTargetBitmap(1080, 1920, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual); bitmap.Freeze(); return bitmap;
        }
        public static BitmapSource RenderVideoLabel(Project p, Link link) {
            var visual=new DrawingVisual();
            using (var dc=visual.RenderOpen()) {
                int x=AdLayout.Left(p.Ad), y=AdLayout.Top(p.Ad)+AdLayout.Height;
                Box(dc,BrushOf("#F0211A34","#211A34"),x,y,AdLayout.Width,AdLayout.LabelHeight,20);
                string offer=String.IsNullOrWhiteSpace(p.Ad.Text) ? (link == null ? "" : link.Offer) : p.Ad.Text;
                Text(dc,"Реклама"+(String.IsNullOrWhiteSpace(offer) ? "" : " · "+offer),"Segoe UI",34,Brushes.White,x+450,y+30,850);
                Text(dc,p.Ad.CTA,"Segoe UI",26,Brushes.White,x+450,y+77,850);
            }
            var bitmap=new RenderTargetBitmap(1080,1920,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual); bitmap.Freeze(); return bitmap;
        }
        public static void Save(BitmapSource bitmap, string path) {
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path)) encoder.Save(stream);
        }
    }
}
