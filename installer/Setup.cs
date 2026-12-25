using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace SplitTokSetup {
    static class DialogTheme {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        public static void Apply(Window window) {
            window.SourceInitialized += (s,e) => {
                try {
                    IntPtr handle=new WindowInteropHelper(window).Handle;
                    int dark=1, caption=0x181214, text=0xE9E0E6;
                    if (DwmSetWindowAttribute(handle,20,ref dark,4) != 0) DwmSetWindowAttribute(handle,19,ref dark,4);
                    DwmSetWindowAttribute(handle,35,ref caption,4); DwmSetWindowAttribute(handle,36,ref text,4);
                } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
            };
        }
    }
    public static class Entry {
        [STAThread] public static void Main(string[] args) {
            try {
                AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false);
                var app = new Application();
                var controller = new Wizard();
                if (args.Contains("--self-test")) { controller.Test(); Environment.ExitCode = 0; return; }
                if (args.Length >= 2 && args[0] == "--render-preview") { controller.Preview(args[1],args.Length > 2 ? Int32.Parse(args[2]) : 0); Environment.ExitCode = 0; return; }
                app.Run(controller.Window);
            } catch (Exception ex) {
                Console.Error.WriteLine(ex);
                if (!args.Contains("--self-test")) MessageBox.Show(ex.Message,"SplitTok Studio",MessageBoxButton.OK,MessageBoxImage.Error);
                Environment.ExitCode = 1;
            }
        }
    }
    public class Wizard {
        public readonly Window Window;
        readonly StackPanel body, steps;
        readonly Button back, next, close;
        readonly Brush primary = Brush("#D0BCFF"), ink = Brush("#E6E0E9"), muted = Brush("#CAC4D0");
        readonly Brush container = Brush("#211F26"), outline = Brush("#49454F");
        readonly Brush onPrimary = Brush("#381E72"), errorInk = Brush("#F2B8B5");
        int page;
        bool running, desktop, allUsers, launch = true, confirmed;
        string destination = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","SplitTok");
        string failure = "";
        TextBox pathBox;
        TextBlock validation, progressText;
        ProgressBar progress;
        static Assembly Assembly { get { return typeof(Wizard).Assembly; } }
        static Stream Resource(string name) {
            var stream = Assembly.GetManifestResourceStream(name);
            if (stream == null) throw new FileNotFoundException("Отсутствует ресурс установщика: " + name);
            return stream;
        }
        static SolidColorBrush Brush(string hex) {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
        static BitmapImage ImageResource(string name) {
            using (var stream = Resource(name)) {
                var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream; image.EndInit(); image.Freeze(); return image;
            }
        }
        T Find<T>(string name) where T : class { return (T)Window.FindName(name); }
        public Wizard() {
            using (var stream = Resource("Setup.xaml")) Window = (Window)XamlReader.Load(stream);
            Window.Icon = ImageResource("SplitTok.png");
            Find<Border>("HeroPanel").Background = new ImageBrush(ImageResource("WizardHero.png")) { Stretch = Stretch.UniformToFill };
            double width = SystemParameters.WorkArea.Width, height = SystemParameters.WorkArea.Height;
            Window.Width = Math.Min(948,Math.Max(550,width-16)); Window.Height = Math.Min(638,Math.Max(430,height-16));
            if (Window.Width < 790) Find<ColumnDefinition>("HeroColumn").Width = new GridLength(200);
            if (Window.Width < 690) { Find<ColumnDefinition>("HeroColumn").Width = new GridLength(0); Find<Border>("HeroPanel").Visibility = Visibility.Collapsed; }
            body = Find<StackPanel>("Body"); steps = Find<StackPanel>("Steps");
            back = Find<Button>("BackButton"); next = Find<Button>("NextButton"); close = Find<Button>("CloseButton");
            back.Click += (s,e) => { if (!running && page > 0) { page--; Render(); } };
            next.Click += (s,e) => Next();
            close.Click += (s,e) => Window.Close();
            Find<Button>("MinButton").Click += (s,e) => Window.WindowState = WindowState.Minimized;
            Find<Grid>("TitleBar").MouseLeftButtonDown += (s,e) => {
                DependencyObject node = e.OriginalSource as DependencyObject;
                while (node != null && node != Find<Grid>("TitleBar")) {
                    if (node is Button) return;
                    node = VisualTreeHelper.GetParent(node);
                }
                if (e.ButtonState == MouseButtonState.Pressed) Window.DragMove();
            };
            Window.Closing += (s,e) => { if (running) e.Cancel = true; };
            Window.KeyDown += (s,e) => { if (e.Key == Key.Escape && !running) Window.Close(); };
            Render();
        }
        TextBlock Text(string text, double size, Brush color, bool bold = false) {
            return new TextBlock { Text = text, FontSize = size, Foreground = color, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.34 };
        }
        Button MakeButton(string text, bool main = false) {
            return new Button { Content = text, Style = (Style)Window.FindResource(main ? "PrimaryButton" : "TextButton") };
        }
        void Gap(double h) { body.Children.Add(new Border { Height = h }); }
        Border Box(UIElement child, double padding = 16) {
            return new Border { Background = container, CornerRadius = new CornerRadius(18), Padding = new Thickness(padding), Child = child };
        }
        void Heading(string label, string description) {
            body.Children.Add(Text(label,32,ink,true)); Gap(8); body.Children.Add(Text(description,15,muted)); Gap(22);
        }
        void Stepper() {
            steps.Children.Clear();
            string[] labels = { "Начало","Папка","Установка" };
            for (int i=0;i<3;i++) {
                if (i>0) steps.Children.Add(new Border { Width=16, Height=2, Background=outline, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(3,0,3,0) });
                bool active = i == Math.Min(page,2), past = i < page;
                var label = Text((past ? "✓" : (i+1).ToString()) + "  " + labels[i],12,active ? onPrimary : primary,true);
                steps.Children.Add(new Border { Background=active ? primary : container, CornerRadius=new CornerRadius(18), Padding=new Thickness(10,6,10,6), Child=label });
            }
        }
        void Render() {
            body.Children.Clear(); Stepper();
            back.Visibility = page == 1 || page == 2 ? Visibility.Visible : Visibility.Collapsed;
            back.IsEnabled = !running; close.IsEnabled = !running;
            next.IsEnabled = !running; next.Content = page == 0 ? "Далее" : page == 1 ? "Далее" : page == 2 ? "Установить" : page == 3 ? "Установка…" : "Готово";
            if (page == 0) {
                Heading("Установка SplitTok","Мастер поможет установить SplitTok Studio на этот компьютер.");
                var card = new StackPanel();
                card.Children.Add(Text("SplitTok Studio  ·  1.5.0",17,primary,true));
                card.Children.Add(Text("Редактор вертикальных видео с двумя дорожками, субтитрами и шаблонами.",14,muted));
                body.Children.Add(Box(card)); Gap(12);
                body.Children.Add(Text("Windows 10 / 11 · 64 бита",13,muted));
            } else if (page == 1) {
                Heading("Папка установки","Введите полный путь или выберите папку на компьютере. Новая папка будет создана при установке.");
                body.Children.Add(Text("Путь к папке",13,primary,true)); Gap(5);
                pathBox = new TextBox { Text=destination }; body.Children.Add(pathBox);
                pathBox.TextChanged += (s,e) => { destination=pathBox.Text; confirmed=false; };
                Gap(8);
                var actions = new StackPanel { Orientation=Orientation.Horizontal };
                var browse = MakeButton("Обзор"); browse.Click += (s,e) => Browse();
                var create = MakeButton("Новая папка"); create.Click += (s,e) => NewFolder();
                actions.Children.Add(browse); actions.Children.Add(create); body.Children.Add(actions);
                Gap(10); validation = Text("",13,errorInk); body.Children.Add(validation);
                Gap(10); var check = new CheckBox { Content="Создать ярлык на рабочем столе", IsChecked=desktop };
                check.Checked += (s,e) => desktop=true; check.Unchecked += (s,e) => desktop=false; body.Children.Add(check);
                var admin = new CheckBox { Content="Для всех пользователей (права администратора)", IsChecked=allUsers };
                admin.Checked += (s,e) => { allUsers=true; ChangeScopePath(); };
                admin.Unchecked += (s,e) => { allUsers=false; ChangeScopePath(); };
                body.Children.Add(admin);
            } else if (page == 2) {
                Heading("Всё готово","Проверьте параметры перед установкой.");
                var card = new StackPanel();
                card.Children.Add(Text("Папка установки",13,primary,true));
                card.Children.Add(Text(destination,15,ink)); Gap(0);
                card.Children.Add(Text(desktop ? "Ярлык на рабочем столе включён" : "Ярлык на рабочем столе выключен",13,muted));
                card.Children.Add(Text(allUsers ? "Для всех пользователей · запрос прав администратора" : "Для текущего пользователя",13,muted));
                body.Children.Add(Box(card)); Gap(12);
                if (NeedsConfirmation(destination)) {
                    body.Children.Add(Text("Папка уже содержит файлы. Файлы SplitTok с совпадающими именами могут быть заменены.",14,errorInk)); Gap(8);
                    var check = new CheckBox { Content="Я проверил выбранную папку", IsChecked=confirmed };
                    next.IsEnabled=confirmed;
                    check.Checked += (s,e) => { confirmed=true; next.IsEnabled=true; };
                    check.Unchecked += (s,e) => { confirmed=false; next.IsEnabled=false; }; body.Children.Add(check);
                }
                if (!String.IsNullOrEmpty(failure)) { Gap(12); body.Children.Add(Text(failure,14,errorInk)); }
            } else if (page == 3) {
                Heading("Установка","Подождите, пока будут скопированы файлы и созданы ярлыки.");
                progress = new ProgressBar { Height=8, Minimum=0, Maximum=100, Value=0 };
                progress.Foreground=primary; progress.Background=container; body.Children.Add(progress); Gap(9);
                progressText = Text("Подготовка…",14,muted); body.Children.Add(progressText);
            } else {
                Heading("SplitTok готов к работе","Установка успешно завершена.");
                var check = new CheckBox { Content="Запустить SplitTok Studio", IsChecked=launch };
                check.Checked += (s,e) => launch=true; check.Unchecked += (s,e) => launch=false; body.Children.Add(Box(check));
            }
            // Animate the illustration only, leaving interactive controls at their final position.
            Find<Border>("HeroPanel").BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0.85,1,TimeSpan.FromMilliseconds(180)));
        }
        static string ValidPath(string path, bool allowRoot = false) {
            if (String.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите папку установки.");
            path=path.Trim().Trim('"');
            if (!Regex.IsMatch(path,@"^(?:[A-Za-z]:[\\/]|\\\\[^\\/]+[\\/][^\\/]+)"))
                throw new ArgumentException("Укажите полный путь, например D:\\Apps\\SplitTok.");
            string full=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string root=Path.GetPathRoot(full).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if (String.Equals(full,root,StringComparison.OrdinalIgnoreCase)) {
                if (allowRoot) return Path.GetPathRoot(Path.GetFullPath(path));
                throw new ArgumentException("Выберите отдельную папку внутри диска.");
            }
            if (File.Exists(full)) throw new ArgumentException("По этому пути находится файл.");
            return full;
        }
        void ChangeScopePath() {
            string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","SplitTok");
            string machine=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"SplitTok");
            if (String.Equals(pathBox.Text,allUsers ? local : machine,StringComparison.OrdinalIgnoreCase))
                pathBox.Text=allUsers ? machine : local;
        }
        static bool NeedsConfirmation(string path) {
            try { return Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any() &&
                !(File.Exists(Path.Combine(path,"SplitTok.exe")) && File.Exists(Path.Combine(path,"Theme.xaml"))); }
            catch { return true; }
        }
        Window CreateDialog(string title, double width) {
            var dialog=new Window { Title=title, Owner=Window, Width=width, SizeToContent=SizeToContent.Height,
                WindowStartupLocation=WindowStartupLocation.CenterOwner, ResizeMode=ResizeMode.NoResize,
                Background=Brush("#141218"), Foreground=ink, Icon=Window.Icon, FontFamily=new FontFamily("Segoe UI") };
            dialog.Resources.MergedDictionaries.Add(Window.Resources);
            DialogTheme.Apply(dialog); return dialog;
        }
        class FolderEntry {
            public string Name { get; set; }
            public string FullName { get; set; }
        }
        void Browse() {
            var dialog=CreateDialog("Выбор папки",580);
            var panel=new DockPanel { Margin=new Thickness(22) }; dialog.Content=panel;
            var top=new StackPanel(); DockPanel.SetDock(top,Dock.Top); panel.Children.Add(top);
            top.Children.Add(Text("Выберите папку",24,ink,true));
            top.Children.Add(Text("Откройте папку двойным нажатием.",13,muted));
            var address=new Grid { Margin=new Thickness(0,12,0,8) };
            address.ColumnDefinitions.Add(new ColumnDefinition()); address.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            var location=new TextBox(); address.Children.Add(location);
            var go=MakeButton("Перейти"); go.Margin=new Thickness(8,0,0,0); Grid.SetColumn(go,1); address.Children.Add(go); top.Children.Add(address);
            var drives=new WrapPanel(); top.Children.Add(drives);
            var bottom=new StackPanel { Margin=new Thickness(0,10,0,0) }; DockPanel.SetDock(bottom,Dock.Bottom); panel.Children.Add(bottom);
            var status=Text("",13,muted); bottom.Children.Add(status);
            var actions=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,8,0,0) };
            var up=MakeButton("Вверх"); var cancel=MakeButton("Отмена"); var choose=MakeButton("Выбрать",true);
            foreach (var b in new[] { up,cancel,choose }) { b.Margin=new Thickness(6,0,0,0); actions.Children.Add(b); }
            bottom.Children.Add(actions);
            var list=new ListBox { Height=220, DisplayMemberPath="Name", Margin=new Thickness(0,8,0,0) }; panel.Children.Add(list);
            string current=null; int request=0; bool closed=false;
            dialog.Closed += (s,e) => { closed=true; request++; };
            Action<string> navigate=async path => {
                int id=++request; choose.IsEnabled=false; status.Text="Загрузка…";
                try {
                    string full=Path.GetFullPath(path);
                    var entries=await Task.Run(() => Directory.GetDirectories(full).OrderBy(x => x,StringComparer.CurrentCultureIgnoreCase)
                        .Select(x => new FolderEntry { FullName=x, Name="▸   "+Path.GetFileName(x) }).ToList());
                    if (closed || id != request) return;
                    current=full; location.Text=full; list.ItemsSource=entries; status.Foreground=muted; status.Text=entries.Count+" папок";
                    choose.IsEnabled=true; up.IsEnabled=Directory.GetParent(full) != null;
                } catch (Exception ex) {
                    if (closed || id != request) return;
                    status.Text="Не удалось открыть папку. "+ex.Message; status.Foreground=errorInk;
                }
            };
            go.Click += (s,e) => navigate(location.Text);
            location.KeyDown += (s,e) => { if (e.Key == Key.Enter) { navigate(location.Text); e.Handled=true; } };
            up.Click += (s,e) => { if (current != null) { var parent=Directory.GetParent(current); if (parent != null) navigate(parent.FullName); } };
            cancel.Click += (s,e) => dialog.Close();
            choose.Click += (s,e) => {
                var selected=list.SelectedItem as FolderEntry;
                if (current != null) { pathBox.Text=selected == null ? current : selected.FullName; dialog.Close(); }
            };
            list.MouseDoubleClick += (s,e) => { var selected=list.SelectedItem as FolderEntry; if (selected != null) navigate(selected.FullName); };
            try {
                foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady)) {
                    string root=drive.RootDirectory.FullName;
                    var button=MakeButton(root); button.Padding=new Thickness(12,5,12,5); button.Margin=new Thickness(0,0,6,4);
                    button.Click += (s,e) => navigate(root); drives.Children.Add(button);
                }
            } catch { }
            dialog.Loaded += (s,e) => {
                string start=destination;
                try { while (!String.IsNullOrEmpty(start) && !Directory.Exists(start)) start=Path.GetDirectoryName(start); } catch { start=null; }
                navigate(String.IsNullOrEmpty(start) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : start);
            };
            dialog.ShowDialog();
        }
        void NewFolder() {
            string parent;
            try { parent=ValidPath(pathBox.Text,true); }
            catch (Exception ex) { validation.Text=ex.Message; return; }
            var dialog = CreateDialog("Новая папка",390);
            var stack = new StackPanel { Margin=new Thickness(20) }; dialog.Content=stack;
            stack.Children.Add(Text("Создать папку",22,ink,true)); stack.Children.Add(Text("Внутри выбранного пути",13,muted));
            var name = new TextBox { Text="SplitTok", Margin=new Thickness(0,12,0,8), Style=(Style)Window.FindResource(typeof(TextBox)) };
            stack.Children.Add(name); var error=Text("",12,errorInk); stack.Children.Add(error);
            var btn=MakeButton("Добавить",true); btn.HorizontalAlignment=HorizontalAlignment.Right; stack.Children.Add(btn);
            btn.Click += (s,e) => {
                string n=name.Text.Trim();
                if (String.IsNullOrWhiteSpace(n) || n == "." || n == ".." || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { error.Text="Введите корректное имя папки."; return; }
                try { pathBox.Text=ValidPath(Path.Combine(parent,n)); dialog.DialogResult=true; }
                catch (Exception ex) { error.Text=ex.Message; }
            };
            dialog.ShowDialog();
        }
        void Next() {
            if (running) return;
            if (page == 0) { page=1; Render(); }
            else if (page == 1) {
                try { destination=ValidPath(pathBox.Text); page=2; failure=""; Render(); }
                catch (Exception ex) { validation.Text=ex.Message; }
            } else if (page == 2) {
                if (NeedsConfirmation(destination) && !confirmed) return;
                if (Process.GetProcessesByName("SplitTok").Length > 0) {
                    failure="Закройте SplitTok Studio перед установкой и повторите попытку."; Render(); return;
                }
                Install();
            } else if (page == 4) {
                if (launch) try { Process.Start(Path.Combine(destination,"SplitTok.exe")); }
                    catch (Exception ex) { MessageBox.Show(ex.Message,"SplitTok Studio"); }
                Window.Close();
            }
        }
        static string Quote(string value) { return "\"" + value.Replace("\"","") + "\""; }
        async void Install() {
            running=true; page=3; Render();
            string temp=Path.Combine(Path.GetTempPath(),"SplitTokSetup-"+Guid.NewGuid().ToString("N"));
            string engine=Path.Combine(temp,"engine.exe"), file=Path.Combine(temp,"progress.txt"), log=Path.Combine(temp,"setup.log");
            try {
                Directory.CreateDirectory(temp);
                using (var input=Resource("SplitTok.Engine.exe"))
                using (var output=File.Create(engine)) input.CopyTo(output);
                string args="/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART "+(allUsers ? "/ALLUSERS" : "/CURRENTUSER")+" /DIR="+Quote(destination)+
                    " /ProgressFile="+Quote(file)+" /LOG="+Quote(log)+(desktop ? " /TASKS=desktopicon" : "");
                var info = new ProcessStartInfo(engine,args) { UseShellExecute=allUsers, CreateNoWindow=!allUsers, WindowStyle=ProcessWindowStyle.Hidden };
                if (allUsers) info.Verb="runas";
                using (var proc=Process.Start(info)) {
                    while (!proc.HasExited) {
                        await Task.Delay(150);
                        try {
                            if (File.Exists(file)) using (var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                            using (var r=new StreamReader(f)) {
                                int n; if (Int32.TryParse(r.ReadToEnd(),out n)) {
                                    progress.Value=Math.Min(99,n); progressText.Text="Копирование файлов и создание ярлыков · "+Math.Min(99,n)+"%";
                                }
                            }
                        } catch (IOException) { }
                    }
                    if (proc.ExitCode != 0) throw new IOException("Установка завершилась с кодом "+proc.ExitCode+". Проверьте доступ к папке и свободное место.");
                }
                running=false; page=4; Render();
            } catch (Exception ex) {
                failure=ex.Message;
                try {
                    if (File.Exists(log)) {
                        string logs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SplitTok","SetupLogs");
                        Directory.CreateDirectory(logs); string saved=Path.Combine(logs,"setup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".log");
                        File.Copy(log,saved,true); failure += "\nЖурнал: "+saved;
                    }
                } catch { }
                running=false; page=2; Render();
            } finally {
                foreach (string f in new[] {engine,file,log}) try { if (File.Exists(f)) File.Delete(f); } catch { }
                try { if (Directory.Exists(temp)) Directory.Delete(temp); } catch { }
            }
        }
        public void Test() {
            using (var stream=Resource("SplitTok.Engine.exe")) if (stream.Length < 1000) throw new Exception("Engine missing");
            if (String.IsNullOrEmpty(ValidPath(@"C:\Apps\SplitTok"))) throw new Exception("Path validation failed");
            bool rejected=false; try { ValidPath(@"C:\"); } catch (ArgumentException) { rejected=true; }
            if (!rejected || body.Children.Count == 0 || steps.Children.Count == 0) throw new Exception("Wizard initialization failed");
            Window.Close();
        }
        public void Preview(string path, int previewPage) {
            if (previewPage >= 0 && previewPage <= 4) { page=previewPage; Render(); }
            body.BeginAnimation(UIElement.OpacityProperty,null); body.Opacity=1;
            var root=(FrameworkElement)Window.Content;
            root.Measure(new Size(Window.Width,Window.Height));
            root.Arrange(new Rect(0,0,Window.Width,Window.Height)); root.UpdateLayout();
            var image=new RenderTargetBitmap((int)Window.Width,(int)Window.Height,96,96,PixelFormats.Pbgra32);
            image.Render(root);
            var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream=File.Create(path)) encoder.Save(stream);
            Window.Close();
        }
    }
}
