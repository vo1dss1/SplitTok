using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Linq;

namespace SplitTok {
    public static class Tests {
        static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        public static void Run() {
            TestThemes();
            var p = new Project();
            p.Top.Media = new Media { Duration = 20 };
            p.Bottom.Media = new Media { Duration = 12 };
            p.Top.Start = 4; p.Top.Speed = 2;
            Check(Math.Abs(MediaEngine.Length(p) - 8) < 0.001,"Speed and trim duration");
            p.Bottom.End = 6;
            Check(Math.Abs(MediaEngine.Length(p) - 6) < 0.001,"End trim");
            Check(Store.Clone(p).Top.Speed == 2,"Project serialization");
            var qr = Qr.Encode("https://example.com");
            Check(qr.GetLength(0) == 37 && qr[3,3] && !qr[5,5] && qr[0,0],"QR finder");
            bool rejected = false; try { Qr.Encode(new string('a',107)); } catch (InvalidOperationException) { rejected = true; }
            Check(rejected,"QR length validation");
            Check(InternetMedia.Validate("https://youtu.be/example").Host == "youtu.be","Video URL");
            rejected = false; try { InternetMedia.Validate("file:///video.mp4"); } catch (InvalidOperationException) { rejected = true; }
            Check(rejected,"URL scheme validation");
            string dir = Environment.GetEnvironmentVariable("SPLITTOK_TEST_MEDIA");
            if (!String.IsNullOrEmpty(dir)) {
                string tools = Environment.GetEnvironmentVariable("SPLITTOK_TEST_FFMPEG");
                Store.Init();
                var media = MediaEngine.Import(Path.Combine(dir,"sample.mp4"),"Other",tools,CancellationToken.None);
                p = new Project { Duration = 1, Fps = 30 };
                p.Top.Media = media; p.Bottom.Media = media;
                string ov = Path.Combine(dir,"overlay.png");
                p.Caption.Text = "SplitTok";
                Overlay.Save(Overlay.Render(p,null,false),ov);
                MediaEngine.Export(p,Path.Combine(dir,"result.mp4"),ov,null,tools,CancellationToken.None,v => {});
                Check(new FileInfo(Path.Combine(dir,"result.mp4")).Length > 1000,"FFmpeg output");
                string url = Environment.GetEnvironmentVariable("SPLITTOK_TEST_URL");
                if (!String.IsNullOrEmpty(url)) {
                    var online = InternetMedia.Import(url,"Other",tools,CancellationToken.None,v => {});
                    Check(online.Video && !online.Audio && File.Exists(online.Proxy),"Online video import");
                    p.Ad.Mode = "Видео"; p.Ad.Video = online; p.Ad.VideoSeconds = 1;
                    string label = Path.Combine(dir,"ad-label.png");
                    Overlay.Save(Overlay.RenderVideoLabel(p,null),label);
                    MediaEngine.Export(p,Path.Combine(dir,"ad-result.mp4"),ov,null,tools,CancellationToken.None,v => {},label);
                    Check(new FileInfo(Path.Combine(dir,"ad-result.mp4")).Length > 1000,"Video advertisement export");
                }
            }
        }
        static double Luminance(Color c) {
            Func<byte,double> linear = v => { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x+0.055)/1.055,2.4); };
            return 0.2126*linear(c.R)+0.7152*linear(c.G)+0.0722*linear(c.B);
        }
        static double Contrast(Brush a, Brush b) {
            double x = Luminance(((SolidColorBrush)a).Color), y = Luminance(((SolidColorBrush)b).Color);
            return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05);
        }
        static void TestThemes() {
            var app = new Application();
            var window = new Window();
            using (var stream = File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Theme.xaml")))
                window.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            var grid = new StackPanel();
            window.Content = grid;
            var button = new Button { Content = "Test" };
            button.SetResourceReference(Control.BackgroundProperty,"Accent");
            button.SetResourceReference(Control.ForegroundProperty,"OnAccent");
            grid.Children.Add(button);
            grid.Children.Add(new ComboBox { ItemsSource = new[] {"One","Two"}, SelectedIndex = 0 });
            grid.Children.Add(new CheckBox { Content = "Test", IsChecked = true });
            grid.Children.Add(new Slider { Value = 0.5 });
            var scrollbar = new System.Windows.Controls.Primitives.ScrollBar { Orientation = Orientation.Vertical, Maximum = 100, ViewportSize = 20 };
            grid.Children.Add(scrollbar);
            grid.Children.Add(new ProgressBar { Value = 50 });
            var icon = new System.Windows.Shapes.Path();
            icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Muted"); grid.Children.Add(icon);
            foreach (string name in Themes.Names) {
                var palette = Themes.BrushesFor(name);
                Check(Contrast(palette["Ink"],palette["Bg"]) >= 4.5, name + " text contrast");
                Check(Contrast(palette["OnAccent"],palette["Accent"]) >= 4.5, name + " accent contrast");
                foreach (var pair in palette) window.Resources[pair.Key] = pair.Value;
                grid.Measure(new Size(400,400)); grid.Arrange(new Rect(0,0,400,400)); grid.UpdateLayout();
                scrollbar.ApplyTemplate();
                Check(((SolidColorBrush)button.Background).Color == ((SolidColorBrush)palette["Accent"]).Color, name + " button binding");
                Check(((SolidColorBrush)icon.Stroke).Color == ((SolidColorBrush)palette["Muted"]).Color, name + " icon binding");
            }
            window.Close();
        }
    }
}
