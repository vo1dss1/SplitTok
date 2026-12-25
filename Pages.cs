using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace SplitTok {
    public partial class MainWindow {
        void Heading(StackPanel s, string title, string sub) {
            Add(s, T(title, 32, "Ink", true), T(sub, 15, "Muted", false, 0, 5));
        }
        void Home() {
            var s = Stack();
            var hero = new Border { CornerRadius = new CornerRadius(28), Margin = new Thickness(0,0,12,25), ClipToBounds = true };
            hero.SetResourceReference(BackgroundProperty,"Hero");
            var grid = new Grid { MinHeight = 245 }; grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); hero.Child = grid;
            var copy = Stack(); copy.Margin = new Thickness(30,26,6,24);
            var tag = T("SPLIT VIDEO STUDIO", 11, "HeroMuted", true);
            var title = T("Создавайте шортсы\nв два слоя", 33, "HeroText", true, 0, 10);
            var sub = T("Вертикальный монтаж, субтитры и реклама в одном проекте.", 15, "HeroMuted", false, 0, 7);
            var actions = Row(); actions.Margin = new Thickness(0,18,0,0);
            var create = Btn("＋  Новый проект", NewProject, true); actions.Children.Add(create);
            Add(copy, tag, title, sub, actions); grid.Children.Add(copy);
            var art = HeroArt(); Grid.SetColumn(art, 1); grid.Children.Add(art); s.Children.Add(hero);
            var row = new DockPanel(); var all = Btn("Все проекты  →", () => ShowPage("Мои проекты")); DockPanel.SetDock(all, Dock.Right); row.Children.Add(all);
            row.Children.Add(T("Недавние проекты", 23, "Ink", true, 0, 2)); s.Children.Add(row);
            var projects = Store.AllProjects().Take(4).ToList();
            if (projects.Count == 0) {
                var empty = Stack(); Add(empty, T("Здесь появятся ваши проекты", 18, "Ink", true),
                    T("Создайте первый проект и добавьте два видео на дорожки.", 14, "Muted", false, 0, 5),
                    Btn("Создать проект", NewProject, true)); s.Children.Add(Card(empty));
            } else foreach (var p in projects) s.Children.Add(ProjectCard(p, false));
            s.Children.Add(T("Быстрый старт", 23, "Ink", true, 0, 12));
            var quick = new WrapPanel { Margin = new Thickness(0,12,0,0) };
            foreach (string name in new[] { "Классический", "Верх 60%", "Низ 60%" }) {
                string n = name; var card = Stack(); Add(card, T(n, 17, "Ink", true), T("Шаблон разделения", 13, "Muted", false,0,4),
                    Btn("Использовать", () => { NewProject(); Change(() => ApplyTemplate(n), true); }, true));
                quick.Children.Add(Card(card, 15));
            }
            s.Children.Add(quick); PageBody(s);
        }
        UIElement HeroArt() {
            var canvas = new Canvas { Width = 300, Height = 235, ClipToBounds = true };
            Action<double,double,double,string> orb = (x,y,d,c) => {
                var el = new Ellipse { Width = d, Height = d }; el.SetResourceReference(Shape.FillProperty,c); Canvas.SetLeft(el,x); Canvas.SetTop(el,y); canvas.Children.Add(el);
            };
            orb(30,12,196,"HeroOrb"); orb(110,65,150,"HeroOrb2");
            var phone = new Border { Width = 110, Height = 202, CornerRadius = new CornerRadius(20), Padding = new Thickness(5),
                RenderTransform = new RotateTransform(-10,55,101) };
            phone.SetResourceReference(BackgroundProperty,"HeroMuted");
            var screen = new Border { CornerRadius = new CornerRadius(15), ClipToBounds = true }; screen.SetResourceReference(BackgroundProperty,"HeroOrb2"); phone.Child = screen;
            var g = new Grid(); screen.Child = g; g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition());
            var top = new Grid { ClipToBounds = true }; top.SetResourceReference(BackgroundProperty,"HeroScreen");
            var sun = new Ellipse { Width = 49, Height = 49, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0,10,10,0) };
            sun.SetResourceReference(Shape.FillProperty,"HeroSun"); top.Children.Add(sun);
            var hill = new Polygon { Points = new PointCollection { new Point(0,85),new Point(30,36),new Point(63,73),new Point(87,48),new Point(110,85),new Point(110,100),new Point(0,100) }, VerticalAlignment = VerticalAlignment.Bottom };
            hill.SetResourceReference(Shape.FillProperty,"HeroHill"); top.Children.Add(hill);
            g.Children.Add(top);
            var bottom = new Grid { ClipToBounds = true }; bottom.SetResourceReference(BackgroundProperty,"HeroGround"); Grid.SetRow(bottom,1);
            var deep = new Polygon { Points = new PointCollection { new Point(0,100),new Point(28,30),new Point(62,58),new Point(90,14),new Point(110,22),new Point(110,100) } };
            deep.SetResourceReference(Shape.FillProperty,"HeroDeep"); bottom.Children.Add(deep);
            var light = new Polygon { Points = new PointCollection { new Point(0,94),new Point(33,63),new Point(70,80),new Point(110,48),new Point(110,100),new Point(0,100) } };
            light.SetResourceReference(Shape.FillProperty,"HeroLight"); bottom.Children.Add(light);
            g.Children.Add(bottom);
            Canvas.SetLeft(phone, 95); Canvas.SetTop(phone,16); canvas.Children.Add(phone);
            var playIcon = T("▶",17,"OnAccent",false); playIcon.HorizontalAlignment = HorizontalAlignment.Center; playIcon.VerticalAlignment = VerticalAlignment.Center;
            var play = new Border { CornerRadius = new CornerRadius(22), Width = 42, Height = 42, Child = playIcon }; play.SetResourceReference(BackgroundProperty,"Accent");
            Canvas.SetLeft(play,195); Canvas.SetTop(play,99); canvas.Children.Add(play);
            return new Viewbox { Child = canvas, Stretch = Stretch.Uniform, Margin = new Thickness(0,8,12,8), MaxHeight = 245 };
        }
        Border ProjectCard(Project p, bool manage) {
            var d = new DockPanel(); var buttons = Row(); DockPanel.SetDock(buttons,Dock.Right); d.Children.Add(buttons);
            buttons.Children.Add(Btn("Открыть", () => OpenProject(p), true));
            if (manage) {
                buttons.Children.Add(Btn("Имя", () => RenameProject(p)));
                buttons.Children.Add(Btn("Копия", () => DuplicateProject(p)));
                buttons.Children.Add(Btn("Удалить", () => DeleteProject(p)));
            }
            var label = Stack(); Add(label, T(p.Name,18,"Ink",true), T(p.Updated.ToString("dd.MM.yyyy  HH:mm") + "  ·  " + p.Fps + " FPS",13,"Muted",false,0,4)); d.Children.Add(label);
            return Card(d, 16);
        }
        void ProjectsPage() {
            var s = Stack(); Heading(s,"Мои проекты","Открывайте сохранённые монтажи и управляйте копиями.");
            s.Children.Add(Btn("＋  Новый проект",NewProject,true));
            var list = Store.AllProjects(); if (list.Count == 0) s.Children.Add(Card(T("Пока нет сохранённых проектов.",16,"Muted",false)));
            foreach (var p in list) s.Children.Add(ProjectCard(p,true)); PageBody(s);
        }
        void RenameProject(Project p) {
            string value = Ask("Название проекта",p.Name); if (String.IsNullOrWhiteSpace(value)) return;
            p.Name = value.Trim(); p.Updated = DateTime.Now; Store.Write(Store.ProjectPath(p.Id),p);
            if (project != null && project.Id == p.Id) project = p; ProjectsPage();
        }
        void DuplicateProject(Project p) {
            var copy = Store.Clone(p); copy.Id = Guid.NewGuid().ToString("N"); copy.Name += " — копия"; copy.Updated = DateTime.Now;
            Store.Write(Store.ProjectPath(copy.Id),copy); ProjectsPage();
        }
        bool Confirm(string text) { return MessageBox.Show(this,text,"SplitTok",MessageBoxButton.YesNo,MessageBoxImage.Question) == MessageBoxResult.Yes; }
        void DeleteProject(Project p) {
            if (!Confirm("Удалить проект «" + p.Name + "»?")) return;
            if (project != null && project.Id == p.Id) { saveTimer.Stop(); project = null; dirty = false; }
            File.Delete(Store.ProjectPath(p.Id)); ProjectsPage();
        }
        string Ask(string title, string initial) {
            var fields = Form(title, new Dictionary<string,string> { { "Значение", initial } });
            return fields == null ? null : fields["Значение"];
        }
        Dictionary<string,string> Form(string title, Dictionary<string,string> initial) {
            var win = new Window { Title = title, Owner = this, Width = 460, SizeToContent = SizeToContent.Height, MaxHeight = 700, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, Background = B("Bg") };
            ThemeScope(win);
            var s = Stack(); s.Margin = new Thickness(22); win.Content = new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            s.Children.Add(T(title,22,"Ink",true));
            var inputs = new Dictionary<string,TextBox>();
            foreach (var kv in initial) {
                s.Children.Add(T(kv.Key,13,"Muted",true,0,10));
                var box = new TextBox { Text = kv.Value ?? "", Margin = new Thickness(0,4,0,0) }; inputs[kv.Key] = box; s.Children.Add(box);
            }
            var r = Row(); r.Margin = new Thickness(0,18,0,0); var ok = Btn("Сохранить", () => win.DialogResult = true, true);
            Add(r,ok,Btn("Отмена", () => win.DialogResult = false)); s.Children.Add(r);
            if (win.ShowDialog() != true) return null;
            return inputs.ToDictionary(k => k.Key, k => k.Value.Text);
        }
        void LibraryPage() {
            var s = Stack(); Heading(s,"Библиотека видео","Ваши фоновые видео и аудиофайлы хранятся локально.");
            var r = new WrapPanel(); r.Margin = new Thickness(0,14,0,8);
            var category = new ComboBox { ItemsSource = state.Categories, SelectedIndex = 0, MinWidth = 160, Margin = new Thickness(0,0,8,6) };
            Add(r,Btn("＋  Импорт файлов", () => PickImport(false, Convert.ToString(category.SelectedItem)),true),
                Btn("Из ссылки", () => ImportUrlTo(-1,Convert.ToString(category.SelectedItem))),category,
                Btn("Новая категория", () => { string n = Ask("Новая категория",""); if (!String.IsNullOrWhiteSpace(n) && !state.Categories.Contains(n.Trim())) { state.Categories.Add(n.Trim()); SaveState(); LibraryPage(); } }));
            s.Children.Add(r);
            var filter = new ComboBox { MinWidth = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,0,0,10) };
            filter.Items.Add("Все категории"); foreach (string c in state.Categories) filter.Items.Add(c); filter.SelectedIndex = 0;
            s.Children.Add(filter); var list = Stack(); s.Children.Add(list);
            Action fill = () => {
                list.Children.Clear(); string selected = Convert.ToString(filter.SelectedItem);
                var media = state.Library.Where(m => selected == "Все категории" || m.Category == selected).ToList();
                if (media.Count == 0) list.Children.Add(Card(T("Перетащите файлы сюда или нажмите «Импорт файлов».",16,"Muted",false)));
                foreach (var m in media) {
                    var d = new DockPanel(); var r2 = Row(); DockPanel.SetDock(r2,Dock.Right); d.Children.Add(r2);
                    r2.Children.Add(Btn("Категория", () => { string c = Ask("Категория",m.Category); if (!String.IsNullOrWhiteSpace(c)) { if (!state.Categories.Contains(c.Trim())) state.Categories.Add(c.Trim()); m.Category = c.Trim(); SaveState(); LibraryPage(); } }));
                    r2.Children.Add(Btn("Удалить", () => {
                        if (!Confirm("Удалить из библиотеки «" + m.Name + "»?")) return;
                        state.Library.Remove(m); SaveState();
                        // Keep media on disk while any saved project or template references it.
                        bool used = Store.AllProjects().Concat(state.Templates).Any(p =>
                            (p.Ad.Video != null && p.Ad.Video.Id == m.Id) ||
                            new[] { p.Top,p.Bottom,p.Music }.Any(c => c.Media != null && c.Media.Id == m.Id));
                        if (!used) { if (File.Exists(m.Path)) File.Delete(m.Path); if (m.Proxy != m.Path && File.Exists(m.Proxy)) File.Delete(m.Proxy); }
                        LibraryPage();
                    }));
                    var label = Stack(); Add(label,T(m.Name,16,"Ink",true),T(m.Category + "  ·  " + m.Duration.ToString("0.0") + " сек  ·  " + (m.Video ? "Видео" : "Аудио"),13,"Muted",false,0,4)); d.Children.Add(label);
                    list.Children.Add(Card(d,14));
                }
            };
            filter.SelectionChanged += (a,b) => fill(); fill(); PageBody(s);
        }
        void LinksPage() {
            var s = Stack(); Heading(s,"Реферальные ссылки","Управляйте предложениями и добавляйте прозрачные рекламные блоки в видео.");
            s.Children.Add(Btn("＋  Добавить ссылку", () => EditLink(null),true));
            foreach (var l in state.Links) {
                var d = new DockPanel(); var r = Row(); DockPanel.SetDock(r,Dock.Right); d.Children.Add(r);
                Add(r,Btn("Копировать", () => { Clipboard.SetText(l.Url); Record(l,"Копирование"); }),Btn("Изменить", () => EditLink(l)),
                    Btn("Удалить", () => { if (Confirm("Удалить ссылку?")) { state.Links.Remove(l); SaveState(); LinksPage(); } }));
                var a = Stack(); Add(a,T(l.Name,18,"Ink",true),T(l.Url,14,"Muted",false,0,3),T(l.Description,13,"Muted",false,0,3)); d.Children.Add(a); s.Children.Add(Card(d));
            }
            s.Children.Add(T("История использования",22,"Ink",true,0,12));
            if (state.History.Count == 0) s.Children.Add(Card(T("Копирования и добавления в проекты появятся здесь.",14,"Muted",false)));
            foreach (var h in state.History.OrderByDescending(x => x.Date).Take(100))
                s.Children.Add(T(h.Date.ToString("dd.MM HH:mm") + "  ·  " + h.Name + "  ·  " + h.Action,14,"Muted",false,0,5));
            PageBody(s);
        }
        void Record(Link l, string action) { state.History.Add(new Usage { LinkId = l.Id, Name = l.Name, Action = action }); SaveState(); }
        void EditLink(Link existing) {
            var l = existing == null ? new Link() : Store.Clone(existing);
            var values = Form("Реферальная ссылка", new Dictionary<string,string> {
                {"Название",l.Name},{"URL",l.Url},{"Описание",l.Description},{"Текст предложения",l.Offer},{"Путь к логотипу (необязательно)",l.Logo} });
            if (values == null) return;
            Uri uri; if (!Uri.TryCreate(values["URL"].Trim(),UriKind.Absolute,out uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
                throw new InvalidOperationException("Укажите полный HTTP или HTTPS URL.");
            if (String.IsNullOrWhiteSpace(values["Название"])) throw new InvalidOperationException("Укажите название.");
            l.Name = values["Название"].Trim(); l.Url = values["URL"].Trim(); l.Description = values["Описание"]; l.Offer = values["Текст предложения"];
            string logo = values["Путь к логотипу (необязательно)"].Trim();
            if (!String.IsNullOrEmpty(logo) && !File.Exists(logo)) throw new FileNotFoundException("Логотип не найден.",logo);
            if (!String.IsNullOrEmpty(logo) && logo != l.Logo) {
                string dir = Path.Combine(Store.Root,"Logos"); Directory.CreateDirectory(dir);
                string dest = Path.Combine(dir,Guid.NewGuid().ToString("N") + Path.GetExtension(logo)); File.Copy(logo,dest); logo = dest;
            }
            l.Logo = logo;
            if (existing == null) state.Links.Add(l); else state.Links[state.Links.IndexOf(existing)] = l;
            SaveState(); LinksPage();
        }
        void SettingsPage() {
            var s = Stack(); Heading(s,"Настройки","Параметры приложения и инструментов обработки видео.");
            var a = Stack(); Add(a,T("Внешний вид",18,"Ink",true),T("Выберите палитру интерфейса",14,"Muted",false,0,5));
            var swatches = new WrapPanel { Margin = new Thickness(0,12,0,0) };
            foreach (string name in Themes.Names) {
                string selected = name; var palette = Themes.BrushesFor(name);
                var tile = new StackPanel { Orientation = Orientation.Horizontal };
                var sample = new Border { Background = palette["Bg"], BorderBrush = palette["Line"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Width = 34, Height = 25, Padding = new Thickness(4) };
                var stripes = new StackPanel { Orientation = Orientation.Horizontal }; sample.Child = stripes;
                foreach (string key in new[] {"Surface","Soft","Accent"}) stripes.Children.Add(new Border { Background = palette[key], Width = 8, Height = 15, CornerRadius = new CornerRadius(3) });
                tile.Children.Add(sample); tile.Children.Add(T((state.Theme == name ? "✓  " : "") + name,14,state.Theme == name ? "OnAccent" : "Ink",false,8,2));
                var button = Btn("", () => SelectTheme(selected), state.Theme == name); button.Content = tile;
                button.Padding = new Thickness(10,7,10,7); swatches.Children.Add(button);
            }
            a.Children.Add(swatches);
            s.Children.Add(Card(a));
            var b = Stack(); Add(b,T("FFmpeg",18,"Ink",true),T("Папка с ffmpeg.exe и ffprobe.exe",14,"Muted",false,0,5));
            var path = new TextBox { Text = state.Ffmpeg, Margin = new Thickness(0,6,0,8) }; b.Children.Add(path);
            var r = Row(); Add(r,Btn("Сохранить путь", () => { state.Ffmpeg = path.Text.Trim(); SaveState(); SettingsPage(); },true),
                Btn("Проверить", () => { MediaEngine.Tool("ffmpeg",path.Text.Trim()); MediaEngine.Tool("ffprobe",path.Text.Trim()); MessageBox.Show(this,"FFmpeg и ffprobe найдены."); }),
                Btn("Установить FFmpeg", InstallFfmpeg));
            b.Children.Add(r); b.Children.Add(T("Установка загружает проверенную сборку с gyan.dev в локальную папку SplitTok.",13,"Muted",false,0,4)); s.Children.Add(Card(b));
            var c = Stack(); Add(c,T("Локальные данные",18,"Ink",true),T(Store.Root,14,"Muted",false,0,5)); s.Children.Add(Card(c)); PageBody(s);
        }
    }
}
