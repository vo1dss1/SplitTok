using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace SplitTok {
    public static class Program {
        [STAThread] public static void Main(string[] args) {
            if (args.Contains("--self-test")) {
                try { Tests.Run(); Environment.ExitCode = 0; }
                catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
                return;
            }
            Store.Init();
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) => {
                MessageBox.Show(e.Exception.Message, "SplitTok", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true;
            };
            app.Run(new MainWindow());
        }
    }
    public partial class MainWindow : Window {
        State state;
        Project project;
        string page = "Главная";
        readonly string[] pages = { "Главная", "Создать видео", "Мои проекты", "Библиотека видео", "Реферальные ссылки", "Настройки" };
        readonly string[] icons = { "home", "plus", "folder", "film", "link", "settings" };
        Grid shell;
        StackPanel nav;
        ContentControl content;
        TextBlock breadcrumb;
        DispatcherTimer saveTimer, overlayTimer, playbackTimer;
        List<string> undo = new List<string>(), redo = new List<string>();
        bool dirty;
        readonly Dictionary<string, string> glyphs = new Dictionary<string, string> {
            {"home","M3,10 L12,3 21,10 21,21 15,21 15,14 9,14 9,21 3,21 Z"},
            {"plus","M12,4 L12,20 M4,12 L20,12"},
            {"folder","M3,6 L10,6 12,9 21,9 21,20 3,20 Z"},
            {"film","M3,4 L21,4 21,20 3,20 Z M8,4 L8,20 M16,4 L16,20 M3,9 L8,9 M3,15 L8,15 M16,9 L21,9 M16,15 L21,15"},
            {"link","M9,15 L15,9 M8,13 L5,16 Q3,20 7,21 Q9,22 12,19 L15,16 M16,11 L19,8 Q21,4 17,3 Q15,2 12,5 L9,8"},
            {"settings","M12,3 A9,9 0 1 1 11.9,3 M12,8 A4,4 0 1 1 11.9,8"},
            {"sun","M12,7 A5,5 0 1 1 11.9,7 M12,1 L12,4 M12,20 L12,23 M1,12 L4,12 M20,12 L23,12 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4"},
            {"play","M7,4 L20,12 7,20 Z"}, {"undo","M9,5 L3,11 9,17 M3,11 L15,11 Q22,11 21,19"},
            {"export","M12,16 L12,3 M6,9 L12,3 18,9 M3,15 L3,21 21,21 21,15"}
        };
        public MainWindow() {
            Title = "SplitTok Studio"; Width = 1360; Height = 880; MinWidth = 1000; MinHeight = 660;
            using (var icon = typeof(MainWindow).Assembly.GetManifestResourceStream("SplitTok.png")) {
                if (icon != null) Icon = System.Windows.Media.Imaging.BitmapFrame.Create(icon, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            }
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI");
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            using (var stream = File.OpenRead(Path.Combine(dir, "Theme.xaml"))) Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream));
            state = Store.Read(Path.Combine(Store.Root, "state.json"), new State());
            SetTheme();
            SourceInitialized += (s,e) => WindowTheme.Apply(this,state.Theme);
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            saveTimer.Tick += (s,e) => { saveTimer.Stop(); SaveProject(); };
            overlayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            overlayTimer.Tick += (s,e) => { overlayTimer.Stop(); UpdateOverlay(); };
            playbackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            playbackTimer.Tick += (s,e) => PlaybackTick();
            shell = new Grid(); shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(226) });
            shell.ColumnDefinitions.Add(new ColumnDefinition()); Content = shell;
            var sidebar = new Border { BorderThickness = new Thickness(0,0,1,0) };
            sidebar.SetResourceReference(BackgroundProperty,"Surface"); sidebar.SetResourceReference(BorderBrushProperty,"Line");
            shell.Children.Add(sidebar);
            var side = new DockPanel { LastChildFill = true }; sidebar.Child = side;
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20,27,12,30) };
            var mark = new Border { CornerRadius = new CornerRadius(14), Width = 42, Height = 42 };
            mark.SetResourceReference(BackgroundProperty,"Accent");
            var bars = new Grid(); mark.Child = bars;
            var markTop = new Border { Width = 23, Height = 9, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0,10,0,0) };
            markTop.SetResourceReference(BackgroundProperty,"OnAccent"); bars.Children.Add(markTop);
            var markBottom = new Border { Width = 23, Height = 9, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0,0,0,10) };
            markBottom.SetResourceReference(BackgroundProperty,"OnAccent"); markBottom.Opacity = 0.65; bars.Children.Add(markBottom);
            brand.Children.Add(mark); brand.Children.Add(T("SplitTok", 24, "Ink", true, 12, 3));
            DockPanel.SetDock(brand, Dock.Top); side.Children.Add(brand);
            var footer = T("STUDIO  /  LOCAL", 11, "Muted", true, 22, 18);
            DockPanel.SetDock(footer, Dock.Bottom); side.Children.Add(footer);
            nav = new StackPanel { Margin = new Thickness(10,0,10,0) }; side.Children.Add(nav);
            var main = new DockPanel(); Grid.SetColumn(main, 1); shell.Children.Add(main);
            var header = new Border { Padding = new Thickness(28,16,24,16), BorderThickness = new Thickness(0,0,0,1) };
            header.SetResourceReference(BackgroundProperty,"Bg"); header.SetResourceReference(BorderBrushProperty,"Line");
            DockPanel.SetDock(header, Dock.Top); main.Children.Add(header);
            var row = new DockPanel(); header.Child = row;
            Button theme = null;
            theme = Btn("◐  Тема", () => {
                var menu = new ContextMenu { PlacementTarget = theme, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                ThemeScope(menu);
                foreach (string name in Themes.Names) {
                    string selected = name;
                    var item = new MenuItem { Header = (state.Theme == name ? "✓  " : "     ") + name };
                    item.Click += (a,b) => SelectTheme(selected); menu.Items.Add(item);
                }
                menu.IsOpen = true;
            });
            DockPanel.SetDock(theme, Dock.Right); row.Children.Add(theme);
            breadcrumb = T("Рабочее пространство", 15, "Muted", false, 0, 7); row.Children.Add(breadcrumb);
            content = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            main.Children.Add(content);
            AllowDrop = true;
            DragOver += (s,e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s,e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { var files = (string[])e.Data.GetData(DataFormats.FileDrop); if (page == "Создать видео" || page == "Библиотека видео") ImportFiles(files, page == "Создать видео"); } };
            PreviewKeyDown += KeysDown;
            Closing += (s,e) => { saveTimer.Stop(); SaveProject(); StopPlayback(); };
            ShowPage("Главная");
        }
        void SetTheme() {
            state.Theme = Themes.Normalize(state.Theme);
            foreach (var pair in Themes.BrushesFor(state.Theme)) Resources[pair.Key] = pair.Value;
            SetResourceReference(BackgroundProperty,"Bg"); SetResourceReference(ForegroundProperty,"Ink");
        }
        void SelectTheme(string name) {
            state.Theme = Themes.Normalize(name); SetTheme(); WindowTheme.Apply(this,state.Theme); SaveState(); ShowPage(page);
        }
        void ThemeScope(FrameworkElement element) {
            foreach (var dictionary in Resources.MergedDictionaries) element.Resources.MergedDictionaries.Add(dictionary);
            foreach (var pair in Themes.BrushesFor(state.Theme)) element.Resources[pair.Key] = pair.Value;
            var window = element as Window;
            if (window != null) window.SourceInitialized += (s,e) => WindowTheme.Apply(window,state.Theme);
        }
        public Brush B(string key) { return (Brush)FindResource(key); }
        TextBlock T(string text, double size, string color, bool bold, double x = 0, double y = 0) {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(x,y,0,0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, color); return t;
        }
        Button Btn(string label, Action action, bool primary = false) {
            var b = new Button { Content = label, Margin = new Thickness(0,0,8,6) };
            if (primary) { b.SetResourceReference(BackgroundProperty, "Accent"); b.SetResourceReference(ForegroundProperty, "OnAccent"); }
            b.Click += (s,e) => Guard(action); return b;
        }
        void Guard(Action action) { try { action(); } catch (Exception ex) { Error(ex); } }
        void Error(Exception ex) { MessageBox.Show(this, ex.Message, "SplitTok", MessageBoxButton.OK, MessageBoxImage.Warning); }
        Border Card(UIElement child, double padding = 18) {
            var b = new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), Padding = new Thickness(padding), Margin = new Thickness(0,0,12,12), Child = child };
            b.SetResourceReference(BackgroundProperty, "Surface"); b.SetResourceReference(BorderBrushProperty, "Line"); return b;
        }
        StackPanel Stack() { return new StackPanel(); }
        StackPanel Row() { return new StackPanel { Orientation = Orientation.Horizontal }; }
        void Add(Panel p, params UIElement[] children) { foreach (var c in children) p.Children.Add(c); }
        UIElement Glyph(string name, string color) {
            var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(glyphs[name]), StrokeThickness = 1.8, Width = 22, Height = 22, Stretch = Stretch.Uniform };
            path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,color);
            return path;
        }
        void ShowPage(string next) {
            if (page == "Создать видео" && next != page) { SaveProject(); StopPlayback(); }
            page = next; breadcrumb.Text = next + "  /  SplitTok Studio";
            nav.Children.Clear();
            for (int i = 0; i < pages.Length; i++) {
                string dest = pages[i]; bool active = dest == next;
                var b = Btn("", () => ShowPage(dest), active);
                b.Margin = new Thickness(0,0,0,7); b.Padding = new Thickness(12,12,8,12); b.HorizontalContentAlignment = HorizontalAlignment.Left;
                if (!active) b.Background = Brushes.Transparent;
                var r = Row(); Add(r, Glyph(icons[i], active ? "OnAccent" : "Muted"), T(dest, 14, active ? "OnAccent" : "Ink", active, 12, 1)); b.Content = r;
                nav.Children.Add(b);
            }
            if (next == "Главная") Home();
            else if (next == "Создать видео") { if (project == null) NewProject(); else Editor(); }
            else if (next == "Мои проекты") ProjectsPage();
            else if (next == "Библиотека видео") LibraryPage();
            else if (next == "Реферальные ссылки") LinksPage();
            else SettingsPage();
        }
        void PageBody(FrameworkElement child) {
            content.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = new Border { Padding = new Thickness(28,24,16,24), Child = child } };
        }
        void SaveState() { Store.Write(Path.Combine(Store.Root, "state.json"), state); }
        void SaveProject() {
            if (project == null || !dirty) return;
            project.Updated = DateTime.Now; Store.Write(Store.ProjectPath(project.Id), project); dirty = false;
        }
        void Change(Action change, bool redraw = false) {
            if (project == null) return;
            string before = Store.Encode(project); change();
            if (before == Store.Encode(project)) return;
            undo.Add(before); if (undo.Count > 60) undo.RemoveAt(0); redo.Clear();
            dirty = true; saveTimer.Stop(); saveTimer.Start();
            if (redraw) Editor(); else { overlayTimer.Stop(); overlayTimer.Start(); }
        }
        void History(bool back) {
            var from = back ? undo : redo; var to = back ? redo : undo;
            if (project == null || from.Count == 0) return;
            to.Add(Store.Encode(project)); project = Store.Decode<Project>(from[from.Count - 1]); from.RemoveAt(from.Count - 1);
            dirty = true; SaveProject(); Editor();
        }
        void NewProject() {
            SaveProject(); StopPlayback(); project = new Project { Name = "Проект " + DateTime.Now.ToString("dd.MM HH:mm") };
            undo.Clear(); redo.Clear(); dirty = true; SaveProject(); ShowPage("Создать видео");
        }
        void OpenProject(Project p) {
            SaveProject(); StopPlayback(); project = p; undo.Clear(); redo.Clear(); ShowPage("Создать видео");
        }
        void KeysDown(object sender, KeyEventArgs e) {
            if (Keyboard.Modifiers == ModifierKeys.Control) {
                if (e.Key == Key.S) { SaveProject(); e.Handled = true; }
                if (e.Key == Key.N) { NewProject(); e.Handled = true; }
                if (page == "Создать видео" && e.Key == Key.Z) { History(true); e.Handled = true; }
                if (page == "Создать видео" && e.Key == Key.Y) { History(false); e.Handled = true; }
                if (page == "Создать видео" && e.Key == Key.E) { Guard(ExportVideo); e.Handled = true; }
            }
            if (page == "Создать видео" && e.Key == Key.Space && !(Keyboard.FocusedElement is TextBox) && !(Keyboard.FocusedElement is ComboBox)) { TogglePlayback(); e.Handled = true; }
        }
    }
}
