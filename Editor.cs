using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SplitTok {
    public partial class MainWindow {
        Grid picture;
        RowDefinition upperRow, lowerRow;
        MediaElement[] players;
        MediaElement adPlayer;
        Border adFrame;
        Image adLabel;
        Canvas adCanvas;
        bool adOpened;
        MediaPlayer musicPlayer;
        Image overlay, ending;
        Slider seek;
        TextBlock timeLabel;
        Button playButton;
        bool playing, seeking, showEnd;
        bool[] opened = new bool[2];
        double position, playStart;
        Stopwatch watch = new Stopwatch();
        int selectedTrack;
        string[] trackNames = { "Верхнее видео", "Нижнее видео", "Музыка" };
        Clip Track(int n) { return n == 0 ? project.Top : n == 1 ? project.Bottom : project.Music; }
        double Duration() { return project == null ? 0 : MediaEngine.Length(project); }
        void StopPlayback() {
            playing = false; watch.Reset(); if (playbackTimer != null) playbackTimer.Stop();
            if (players != null) foreach (var p in players) if (p != null) { try { p.Stop(); p.Close(); } catch { } }
            if (musicPlayer != null) { musicPlayer.Close(); musicPlayer = null; }
            if (adPlayer != null) { try { adPlayer.Stop(); adPlayer.Close(); } catch { } adPlayer = null; }
            adOpened = false; adFrame = null; adLabel = null; adCanvas = null;
            players = null; opened = new bool[2];
        }
        void Editor() {
            double previousScroll = page == "Создать видео" && content.Content is ScrollViewer ? ((ScrollViewer)content.Content).VerticalOffset : 0;
            StopPlayback(); position = Math.Min(position, Duration()); showEnd = false;
            var s = Stack();
            var header = new DockPanel();
            var buttons = Row(); DockPanel.SetDock(buttons,Dock.Right); header.Children.Add(buttons);
            Add(buttons,Btn("↶", () => History(true)),Btn("↷", () => History(false)),Btn("Экспорт  ↗",ExportVideo,true));
            var name = new TextBox { Text = project.Name, FontSize = 23, FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(0), MaxWidth = 350, HorizontalAlignment = HorizontalAlignment.Left };
            name.LostKeyboardFocus += (a,b) => { if (!String.IsNullOrWhiteSpace(name.Text)) Change(() => project.Name = name.Text.Trim()); };
            header.Children.Add(name); s.Children.Add(header);
            s.Children.Add(T("Редактор  /  Вертикальное видео 9:16",14,"Muted",false,0,3));
            var quick = new WrapPanel();
            Add(quick,Btn("Разделить один исходник на две дорожки", AutoSplit),Btn("Фон по ссылке", () => ImportUrlTo(1,"Other")));
            s.Children.Add(quick);
            var work = new Grid { Margin = new Thickness(0,16,0,0) };
            work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1,GridUnitType.Star), MinWidth = 260 });
            work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
            var preview = Stack(); preview.HorizontalAlignment = HorizontalAlignment.Stretch;
            var holder = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(15), Margin = new Thickness(0,0,12,8) };
            holder.SetResourceReference(BackgroundProperty,"PreviewBg");
            var pv = Stack(); holder.Child = pv; pv.Children.Add(T("ПРЕДПРОСМОТР",11,"PreviewInk",true,0,0));
            var frame = new Border { Width = 270, Height = 480, HorizontalAlignment = HorizontalAlignment.Center,
                CornerRadius = new CornerRadius(12), ClipToBounds = true, Margin = new Thickness(0,12,0,10) };
            frame.SetResourceReference(BackgroundProperty,"PreviewTop");
            picture = new Grid { ClipToBounds = true }; frame.Child = picture;
            upperRow = new RowDefinition { Height = new GridLength(project.Split,GridUnitType.Star) };
            lowerRow = new RowDefinition { Height = new GridLength(1-project.Split,GridUnitType.Star) };
            picture.RowDefinitions.Add(upperRow); picture.RowDefinitions.Add(lowerRow);
            players = new MediaElement[2]; opened = new bool[2];
            for (int i = 0; i < 2; i++) {
                int index = i; var panel = new Grid { ClipToBounds = true };
                panel.SetResourceReference(BackgroundProperty,i == 0 ? "PreviewTop" : "PreviewBottom");
                Grid.SetRow(panel,i); picture.Children.Add(panel);
                var c = Track(i);
                if (c.Media == null) {
                    var hint = T(i == 0 ? "01\nОсновное видео" : "02\nФоновое видео",16,"PreviewInk",true);
                    hint.TextAlignment = TextAlignment.Center; hint.HorizontalAlignment = HorizontalAlignment.Center; hint.VerticalAlignment = VerticalAlignment.Center; panel.Children.Add(hint);
                } else {
                    var media = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop, Stretch = Stretch.UniformToFill,
                        Source = new Uri(c.Media.Proxy), Volume = Math.Min(1,c.Volume), IsMuted = c.Muted, SpeedRatio = c.Speed };
                    players[i] = media; panel.Children.Add(media);
                    media.MediaOpened += (a,b) => { opened[index] = true; if (players != null) SyncPlayer(index,true); };
                    media.MediaFailed += (a,b) => { opened[index] = false; };
                    media.Play(); media.Pause();
                }
            }
            if (project.Ad.Mode == "Видео" && project.Ad.Video != null) {
                adCanvas = new Canvas { IsHitTestVisible = false, ClipToBounds = true }; Grid.SetRowSpan(adCanvas,2); picture.Children.Add(adCanvas);
                var clipFrame = new Grid { ClipToBounds = true, Background = Brushes.Black };
                adFrame = new Border { Width = 225, Height = 126.5, ClipToBounds = true, Child = clipFrame };
                adCanvas.Children.Add(adFrame);
                var local = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Stop,
                    Stretch = Stretch.UniformToFill, Source = new Uri(project.Ad.Video.Proxy),
                    Volume = Math.Max(0,Math.Min(1,project.Ad.VideoVolume)), IsMuted = project.Ad.VideoVolume <= 0 };
                adPlayer = local; clipFrame.Children.Add(local);
                local.MediaOpened += (a,b) => { if (adPlayer == local) { adOpened = true; SyncAd(true); } };
                local.MediaFailed += (a,b) => { if (adPlayer == local) adOpened = false; };
                local.Play(); local.Pause();
                adLabel = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false }; Grid.SetRowSpan(adLabel,2); picture.Children.Add(adLabel);
            }
            overlay = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false }; Grid.SetRowSpan(overlay,2); picture.Children.Add(overlay);
            ending = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false, Visibility = Visibility.Collapsed }; Grid.SetRowSpan(ending,2); picture.Children.Add(ending);
            pv.Children.Add(frame);
            var controls = Row(); controls.HorizontalAlignment = HorizontalAlignment.Center;
            playButton = Btn("▶  Пуск",TogglePlayback,true); playButton.IsEnabled = Duration() > 0;
            Add(controls,playButton,Btn("↺", () => { SetPosition(0); })); pv.Children.Add(controls);
            seek = new Slider { Minimum = 0, Maximum = Math.Max(0.1,Duration()), Value = position, Margin = new Thickness(8,3,8,2) };
            seek.ValueChanged += (a,b) => { if (!seeking) SetPosition(b.NewValue); }; pv.Children.Add(seek);
            timeLabel = T("",12,"PreviewInk",false); timeLabel.HorizontalAlignment = HorizontalAlignment.Center; pv.Children.Add(timeLabel);
            var endPreview = new CheckBox { Content = "Показать финальный экран", Margin = new Thickness(8,8,0,0) };
            endPreview.SetResourceReference(ForegroundProperty,"PreviewInk");
            endPreview.Checked += (a,b) => { showEnd = true; UpdateOverlay(); }; endPreview.Unchecked += (a,b) => { showEnd = false; UpdateOverlay(); };
            pv.Children.Add(endPreview); preview.Children.Add(holder); work.Children.Add(preview);
            var inspector = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 660, Content = Inspector() };
            Grid.SetColumn(inspector,1); work.Children.Add(inspector); s.Children.Add(work);
            s.Children.Add(T("Таймлайн",21,"Ink",true,0,12));
            var timeline = Stack(); timeline.Margin = new Thickness(0,10,0,0);
            for (int i = 0; i < 3; i++) {
                int n = i; var row = new Grid { Margin = new Thickness(0,0,0,7) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                var label = Btn(trackNames[i], () => { selectedTrack = n; Editor(); }, selectedTrack == i); label.Margin = new Thickness(0,0,6,0); row.Children.Add(label);
                var c = Track(i); string labelText = c.Media == null ? "＋ Добавить дорожку" : c.Media.Name + "  ·  " + Math.Min(Duration(),MediaEngine.Available(c)).ToString("0.0") + " с";
                var bar = Btn(labelText, () => { selectedTrack = n; if (c.Media == null) ChooseMedia(n); else Editor(); });
                bar.SetResourceReference(BackgroundProperty,i == 0 ? "TrackTop" : i == 1 ? "TrackBottom" : "TrackAudio");
                bar.SetResourceReference(ForegroundProperty,"TrackInk");
                bar.HorizontalContentAlignment = HorizontalAlignment.Left; Grid.SetColumn(bar,1); row.Children.Add(bar); timeline.Children.Add(row);
            }
            s.Children.Add(Card(timeline,14));
            PageBody(s); UpdateOverlay(); UpdateTime();
            if (previousScroll > 0) {
                var scroll = content.Content as ScrollViewer;
                if (scroll != null) scroll.Dispatcher.BeginInvoke(new Action(() => scroll.ScrollToVerticalOffset(previousScroll)));
            }
        }
        UIElement Inspector() {
            var s = Stack();
            var panel = Stack(); Add(panel,T("Дорожки",20,"Ink",true));
            var track = Choice(trackNames,selectedTrack); track.SelectionChanged += (a,b) => { if (track.SelectedIndex >= 0 && selectedTrack != track.SelectedIndex) { selectedTrack = track.SelectedIndex; Editor(); } };
            panel.Children.Add(track); var clip = Track(selectedTrack);
            var buttons = new WrapPanel(); Add(buttons,Btn("Выбрать", () => ChooseMedia(selectedTrack),true),Btn("Импорт", () => PickImport(true,"Other")));
            if (selectedTrack < 2) buttons.Children.Add(Btn("Из ссылки", () => ImportUrlTo(selectedTrack,"Other")));
            panel.Children.Add(buttons);
            if (clip.Media != null) {
                panel.Children.Add(T(clip.Media.Name,14,"Muted",false,0,4));
                panel.Children.Add(Btn("Убрать с дорожки", () => Change(() => clip.Media = null,true)));
                NumberField(panel,"Начало, сек",clip.Start,0,Math.Max(0,clip.Media.Duration-0.1),v => clip.Start = v,true);
                NumberField(panel,"Конец, сек (0 — до конца)",clip.End,0,clip.Media.Duration,v => clip.End = v,true);
                NumberField(panel,"Скорость (0,5–2×)",clip.Speed,0.5,2,v => clip.Speed = v,true);
                SliderField(panel,"Громкость",clip.Volume,0,1,v => clip.Volume = v);
                var mute = new CheckBox { Content = "Без звука", IsChecked = clip.Muted, Margin = new Thickness(0,6,0,0) };
                mute.Checked += (a,b) => Change(() => clip.Muted = true); mute.Unchecked += (a,b) => Change(() => clip.Muted = false); panel.Children.Add(mute);
            }
            s.Children.Add(Card(panel,15));
            var layout = Stack(); layout.Children.Add(T("Композиция",20,"Ink",true));
            SliderField(layout,"Доля верхнего видео",project.Split,0.2,0.8,v => { project.Split = v; project.Template = "Своя"; });
            NumberField(layout,"Длительность, сек",project.Duration,0.1,3600,v => project.Duration = v,true);
            var names = new List<string> { "Классический","Верх 60%","Низ 60%" }; names.AddRange(state.Templates.Select(t => t.Name));
            var templates = Choice(names, Math.Max(0,names.IndexOf(project.Template)));
            templates.SelectionChanged += (a,b) => { if (templates.SelectedItem != null) Change(() => ApplyTemplate((string)templates.SelectedItem),true); };
            layout.Children.Add(T("Шаблон",13,"Muted",true,0,8)); layout.Children.Add(templates);
            layout.Children.Add(Btn("Сохранить шаблон", () => { string n = Ask("Название шаблона","Мой шаблон"); if (String.IsNullOrWhiteSpace(n)) return;
                var copy = Store.Clone(project); copy.Name = n.Trim(); copy.Template = copy.Name; copy.Top.Media = copy.Bottom.Media = copy.Music.Media = null;
                state.Templates.RemoveAll(t => t.Name == copy.Name); state.Templates.Add(copy); SaveState(); Editor(); }));
            s.Children.Add(Card(layout,15));
            var cap = Stack(); cap.Children.Add(T("Текст и субтитры",20,"Ink",true));
            TextField(cap,"Текст",project.Caption.Text,v => project.Caption.Text = v);
            var fonts = Choice(new[] { "Segoe UI","Arial","Georgia","Verdana","Tahoma","Consolas" },0);
            fonts.SelectedItem = project.Caption.Font; fonts.SelectionChanged += (a,b) => { if (fonts.SelectedItem != null) Change(() => project.Caption.Font = (string)fonts.SelectedItem); };
            cap.Children.Add(T("Шрифт",13,"Muted",true,0,6)); cap.Children.Add(fonts);
            TextField(cap,"Цвет HEX",project.Caption.Color,v => project.Caption.Color = v);
            SliderField(cap,"Размер",project.Caption.Size,24,150,v => project.Caption.Size = v);
            SliderField(cap,"Положение X",project.Caption.X,0.1,0.9,v => project.Caption.X = v);
            SliderField(cap,"Положение Y",project.Caption.Y,0.05,0.95,v => project.Caption.Y = v);
            var anim = Choice(new[] { "Нет","Fade","Slide" },0); anim.SelectedItem = project.Caption.Animation;
            anim.SelectionChanged += (a,b) => { if (anim.SelectedItem != null) Change(() => project.Caption.Animation = (string)anim.SelectedItem); };
            cap.Children.Add(T("Анимация появления",13,"Muted",true,0,6)); cap.Children.Add(anim); s.Children.Add(Card(cap,15));
            var ad = Stack(); ad.Children.Add(T("Рекламный блок",20,"Ink",true));
            var linkNames = new List<string> { "Без ссылки" }; linkNames.AddRange(state.Links.Select(l => l.Name));
            int linkIndex = state.Links.FindIndex(l => l.Id == project.Ad.LinkId) + 1;
            var links = Choice(linkNames,linkIndex); ad.Children.Add(T("Ссылка для рекламы",13,"Muted",true,0,8)); ad.Children.Add(links);
            links.SelectionChanged += (a,b) => { int i = links.SelectedIndex; Change(() => { project.Ad.LinkId = i > 0 ? state.Links[i-1].Id : ""; });
                if (i > 0) Record(state.Links[i-1],"Добавлено в проект"); };
            var modes = Choice(new[] { "Текст","QR-код","Видео","Рекламная заставка","Финальный экран" },0); modes.SelectedItem = project.Ad.Mode;
            modes.SelectionChanged += (a,b) => { if (modes.SelectedItem != null) Change(() => {
                project.Ad.Mode = (string)modes.SelectedItem; if (project.Ad.Mode == "Видео") FitAdPosition();
            },true); };
            ad.Children.Add(T("Формат рекламы",13,"Muted",true,0,8));
            ad.Children.Add(modes);
            if (project.Ad.Mode == "Видео") {
                ad.Children.Add(T("Рекламное видео",14,"Muted",true,0,8));
                var adButtons = new WrapPanel();
                Add(adButtons,Btn("Выбрать",ChooseAdVideo,true),Btn("Из файла",ImportAdFile),Btn("Из ссылки",() => ImportUrlTo(3,"Other")));
                ad.Children.Add(adButtons);
                if (project.Ad.Video != null) {
                    ad.Children.Add(T(project.Ad.Video.Name,14,"Muted",false,0,4));
                    ad.Children.Add(Btn("Убрать видео",() => Change(() => project.Ad.Video = null,true)));
                    NumberField(ad,"Длительность рекламы, сек",project.Ad.VideoSeconds,1,3600,v => project.Ad.VideoSeconds = v,false);
                    SliderField(ad,"Громкость рекламы",project.Ad.VideoVolume,0,1,v => { project.Ad.VideoVolume = v; SyncAd(false); });
                }
            }
            TextField(ad,"Предложение",project.Ad.Text,v => project.Ad.Text = v);
            TextField(ad,"Призыв к действию",project.Ad.CTA,v => project.Ad.CTA = v);
            bool videoAd = project.Ad.Mode == "Видео";
            SliderField(ad,"Положение X",project.Ad.X,videoAd ? 0.42 : 0.1,videoAd ? 0.58 : 0.9,v => project.Ad.X = v);
            SliderField(ad,"Положение Y",project.Ad.Y,videoAd ? 0.15 : 0.1,videoAd ? 0.78 : 0.9,v => project.Ad.Y = v);
            s.Children.Add(Card(ad,15));
            var export = Stack(); export.Children.Add(T("Экспорт",20,"Ink",true));
            var fps = Choice(new[] { "30 FPS","60 FPS" },project.Fps == 60 ? 1 : 0);
            fps.SelectionChanged += (a,b) => Change(() => project.Fps = fps.SelectedIndex == 1 ? 60 : 30); export.Children.Add(fps);
            NumberField(export,"Качество CRF (16–30, меньше лучше)",project.Crf,16,30,v => project.Crf = (int)v,false);
            s.Children.Add(Card(export,15));
            var hist = Stack(); hist.Children.Add(T("История действий",18,"Ink",true));
            hist.Children.Add(T("Изменений: " + undo.Count,14,"Muted",false,0,4));
            var hr = Row(); Add(hr,Btn("Отменить", () => History(true)),Btn("Повторить", () => History(false))); hist.Children.Add(hr);
            s.Children.Add(Card(hist,15)); return s;
        }
        ComboBox Choice(IEnumerable<string> values, int index) {
            var c = new ComboBox { ItemsSource = values, SelectedIndex = index, HorizontalAlignment = HorizontalAlignment.Stretch }; return c;
        }
        void TextField(StackPanel s, string label, string value, Action<string> set) {
            s.Children.Add(T(label,13,"Muted",true,0,8));
            var box = new TextBox { Text = value ?? "", Margin = new Thickness(0,3,0,0) };
            box.TextChanged += (a,b) => Change(() => set(box.Text)); s.Children.Add(box);
        }
        void NumberField(StackPanel s, string label, double value, double min, double max, Action<double> set, bool redraw) {
            s.Children.Add(T(label,13,"Muted",true,0,8));
            var box = new TextBox { Text = value.ToString("0.##",CultureInfo.InvariantCulture), Margin = new Thickness(0,3,0,0) };
            Action apply = () => {
                double v; if (!Double.TryParse(box.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out v) || Double.IsNaN(v) || Double.IsInfinity(v) || v < min || v > max) {
                    box.Text = value.ToString("0.##",CultureInfo.InvariantCulture); return;
                }
                if (v != value) Change(() => set(v),redraw);
            };
            box.LostKeyboardFocus += (a,b) => apply(); box.KeyDown += (a,b) => { if (b.Key == System.Windows.Input.Key.Enter) { apply(); b.Handled = true; } };
            s.Children.Add(box);
        }
        void SliderField(StackPanel s, string label, double value, double min, double max, Action<double> set) {
            var text = T(label + "  ·  " + value.ToString("0.##"),13,"Muted",true,0,8); s.Children.Add(text);
            var sl = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = 0.01, IsSnapToTickEnabled = true, Margin = new Thickness(0,2,0,0) };
            sl.ValueChanged += (a,b) => { text.Text = label + "  ·  " + b.NewValue.ToString("0.##"); Change(() => set(b.NewValue)); UpdateComposition(); };
            s.Children.Add(sl);
        }
        void ApplyTemplate(string name) {
            if (name == "Классический") project.Split = 0.5;
            else if (name == "Верх 60%") project.Split = 0.6;
            else if (name == "Низ 60%") project.Split = 0.4;
            else {
                var t = state.Templates.FirstOrDefault(x => x.Name == name); if (t == null) return;
                project.Split = t.Split; project.Duration = t.Duration; project.Caption = Store.Clone(t.Caption);
                project.Ad = Store.Clone(t.Ad); project.Fps = t.Fps; project.Crf = t.Crf;
                project.Top.Speed = t.Top.Speed; project.Bottom.Speed = t.Bottom.Speed;
                project.Top.Volume = t.Top.Volume; project.Bottom.Volume = t.Bottom.Volume;
            }
            project.Template = name;
        }
        void UpdateComposition() {
            if (upperRow == null || lowerRow == null) return;
            upperRow.Height = new GridLength(project.Split,GridUnitType.Star); lowerRow.Height = new GridLength(1-project.Split,GridUnitType.Star);
            if (players != null) for (int i = 0; i < 2; i++) if (players[i] != null) {
                players[i].Volume = Math.Min(1,Math.Max(0,Track(i).Volume)); players[i].IsMuted = Track(i).Muted;
            }
            if (adFrame != null) {
                Canvas.SetLeft(adFrame,AdLayout.Left(project.Ad)/4.0); Canvas.SetTop(adFrame,AdLayout.Top(project.Ad)/4.0);
            }
        }
        void UpdateOverlay() {
            if (overlay == null || project == null) return;
            var link = state.Links.FirstOrDefault(l => l.Id == project.Ad.LinkId);
            bool end = link != null && (project.Ad.Mode == "Финальный экран" || project.Ad.Mode == "Рекламная заставка");
            try {
                bool video = project.Ad.Mode == "Видео";
                overlay.Source = Overlay.Render(project, end || video ? null : link,false);
                if (adLabel != null) adLabel.Source = Overlay.RenderVideoLabel(project,link);
                ending.Source = end ? Overlay.Render(project,link,true) : null;
                UpdateTime();
            } catch (Exception ex) { overlay.Source = null; ending.Source = null; if (showEnd) Error(ex); }
        }
        void UpdateTime() {
            if (timeLabel == null) return;
            timeLabel.Text = TimeSpan.FromSeconds(position).ToString(@"mm\:ss") + " / " + TimeSpan.FromSeconds(Duration()).ToString(@"mm\:ss");
            if (seek != null) { seeking = true; seek.Value = position; seeking = false; }
            bool adTime = project.Ad.Mode == "Рекламная заставка" ? position < Math.Min(3,Duration()) : position >= Math.Max(0,Duration()-3);
            if (ending != null) ending.Visibility = ending.Source != null && (showEnd || adTime) ? Visibility.Visible : Visibility.Collapsed;
            if (adFrame != null) {
                UpdateComposition();
                bool visible = position < AdLayout.Duration(project.Ad,Duration());
                adFrame.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                if (adLabel != null) adLabel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            }
            if (overlay != null) {
                double a = playing && project.Caption.Animation == "Fade" ? Math.Min(1,position / 0.5) : 1;
                overlay.Opacity = a;
                overlay.RenderTransform = project.Caption.Animation == "Slide" ? new TranslateTransform(0, Math.Max(0,1-position/0.5)*20) : Transform.Identity;
            }
        }
        void SyncPlayer(int i, bool force) {
            if (players == null || players[i] == null || !opened[i]) return;
            var c = Track(i); var m = players[i]; double t = c.Start + position * c.Speed;
            try {
                m.SpeedRatio = c.Speed; m.Volume = Math.Max(0,Math.Min(1,c.Volume)); m.IsMuted = c.Muted;
                if (force || Math.Abs(m.Position.TotalSeconds-t) > 0.22) m.Position = TimeSpan.FromSeconds(t);
                if (playing) m.Play(); else m.Pause();
            } catch { }
        }
        void SyncAd(bool force) {
            if (adPlayer == null || !adOpened || project == null) return;
            try {
                adPlayer.Volume = Math.Max(0,Math.Min(1,project.Ad.VideoVolume)); adPlayer.IsMuted = project.Ad.VideoVolume <= 0;
                double limit = AdLayout.Duration(project.Ad,Duration());
                if (force || Math.Abs(adPlayer.Position.TotalSeconds-position) > 0.3)
                    adPlayer.Position = TimeSpan.FromSeconds(Math.Max(0,Math.Min(position,Math.Max(0,limit-0.01))));
                if (playing && position < limit) adPlayer.Play(); else adPlayer.Pause();
            } catch { }
        }
        void SetPosition(double v) {
            position = Math.Max(0,Math.Min(Duration(),v)); if (playing) { playStart = position; watch.Restart(); }
            for (int i = 0; i < 2; i++) SyncPlayer(i,true);
            SyncAd(true);
            if (musicPlayer != null) try { musicPlayer.Position = TimeSpan.FromSeconds(position + project.Music.Start); } catch { }
            UpdateTime();
        }
        void TogglePlayback() {
            if (Duration() <= 0) return;
            if (playing) {
                playing = false; watch.Stop(); playbackTimer.Stop();
                for (int i = 0; i < 2; i++) SyncPlayer(i,true);
                SyncAd(true);
                if (musicPlayer != null) musicPlayer.Pause(); playButton.Content = "▶  Пуск"; return;
            }
            if (position >= Duration()-0.05) SetPosition(0);
            playing = true; playStart = position; watch.Restart();
            for (int i = 0; i < 2; i++) SyncPlayer(i,true);
            SyncAd(true);
            var music = project.Music;
            if (music.Media != null && !music.Muted) {
                if (musicPlayer != null) musicPlayer.Close();
                musicPlayer = new MediaPlayer(); var mp = musicPlayer;
                mp.MediaOpened += (a,b) => { mp.Volume = Math.Max(0,Math.Min(1,music.Volume)); mp.Position = TimeSpan.FromSeconds((music.Start+position) % Math.Max(0.01,music.Media.Duration)); if (playing) mp.Play(); };
                mp.Open(new Uri(music.Media.Proxy));
            }
            playButton.Content = "Ⅱ  Пауза"; playbackTimer.Start();
        }
        void PlaybackTick() {
            if (!playing) return;
            position = playStart + watch.Elapsed.TotalSeconds;
            if (position >= Duration()) { position = Duration(); TogglePlayback(); UpdateTime(); return; }
            for (int i = 0; i < 2; i++) SyncPlayer(i,false);
            SyncAd(false);
            UpdateTime();
        }
    }
}
