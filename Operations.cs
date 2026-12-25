using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace SplitTok {
    public partial class MainWindow {
        Task<bool> Operation(string title, Func<CancellationToken, IProgress<double>, Task> work) {
            var cancel = new CancellationTokenSource();
            var win = new Window { Title = title, Owner = this, Width = 430, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = B("Bg") };
            ThemeScope(win);
            var s = Stack(); s.Margin = new Thickness(24); win.Content = s;
            s.Children.Add(T(title,21,"Ink",true));
            var bar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 1, Margin = new Thickness(0,16,0,8) }; s.Children.Add(bar);
            var label = T("Подготовка…",14,"Muted",false); s.Children.Add(label);
            bool done = false;
            var stop = Btn("Отмена", () => { cancel.Cancel(); label.Text = "Отмена…"; }); stop.Margin = new Thickness(0,12,0,0); s.Children.Add(stop);
            win.Closing += (a,b) => { if (!done) { b.Cancel = true; cancel.Cancel(); label.Text = "Отмена…"; } };
            Exception failure = null; bool success = false;
            win.Loaded += async (a,b) => {
                var prog = new Progress<double>(v => { bar.Value = Math.Max(0,Math.Min(1,v)); label.Text = (v*100).ToString("0") + "%"; });
                try { await work(cancel.Token,prog); success = !cancel.IsCancellationRequested; }
                catch (OperationCanceledException) { }
                catch (Exception ex) { if (!cancel.IsCancellationRequested) failure = ex; }
                finally { done = true; win.Close(); }
            };
            win.ShowDialog(); cancel.Dispose();
            if (failure != null) Error(failure);
            return Task.FromResult(success);
        }
        void PickImport(bool assign, string category) {
            var dlg = new OpenFileDialog { Title = "Импорт видео или аудио", Multiselect = true,
                Filter = "Видео и аудио|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg|Все файлы|*.*" };
            if (dlg.ShowDialog(this) == true) ImportFiles(dlg.FileNames,assign,category);
        }
        void ImportFiles(string[] files, bool assign) { ImportFiles(files,assign,"Other"); }
        async void ImportUrlTo(int target, string category) {
            var fields = Form("Импорт видео по ссылке", new Dictionary<string,string> { { "Ссылка на YouTube или видеофайл", "" } });
            if (fields == null) return;
            string url = fields["Ссылка на YouTube или видеофайл"];
            try {
                InternetMedia.Validate(url);
                Media media = null; string ff = state.Ffmpeg;
                bool ok = await Operation("Загрузка видео", (token, progress) => Task.Run(() => {
                    media = InternetMedia.Import(url,category,ff,token,v => progress.Report(v));
                },token));
                if (!ok || media == null) return;
                state.Library.Add(media); SaveState();
                if (target == 3) SetAdVideo(media);
                else if (target >= 0) { selectedTrack = target; Assign(target,media); Editor(); }
                else LibraryPage();
            } catch (Exception ex) { Error(ex); }
        }
        void SetAdVideo(Media media) {
            if (media != null) Change(() => { project.Ad.Video = media; project.Ad.Mode = "Видео"; FitAdPosition(); },true);
        }
        void FitAdPosition() {
            project.Ad.X = Math.Max(0.42,Math.Min(0.58,project.Ad.X));
            project.Ad.Y = Math.Max(0.15,Math.Min(0.78,project.Ad.Y));
        }
        void ChooseAdVideo() { SetAdVideo(SelectMedia(true,"Видео для рекламы")); }
        async void ImportAdFile() {
            var dlg = new OpenFileDialog { Title = "Видео для рекламы", Filter = "Видео|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.wmv|Все файлы|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            try {
                Media media = null; string ff = state.Ffmpeg, file = dlg.FileName;
                bool ok = await Operation("Импорт рекламного видео", (token, progress) => Task.Run(() => {
                    media = MediaEngine.Import(file,"Other",ff,token); progress.Report(1);
                },token));
                if (!ok || media == null) return;
                state.Library.Add(media); SaveState();
                if (!media.Video) { MessageBox.Show(this,"Файл не содержит видео."); return; }
                SetAdVideo(media);
            } catch (Exception ex) { Error(ex); }
        }
        async void ImportFiles(string[] files, bool assign, string category) {
            var imported = new List<Media>();
            bool success = await Operation("Импорт медиа", (token, progress) => Task.Run(() => {
                for (int i = 0; i < files.Length; i++) {
                    token.ThrowIfCancellationRequested();
                    var m = MediaEngine.Import(files[i],category,state.Ffmpeg,token); imported.Add(m);
                    progress.Report((i+1.0)/files.Length);
                }
            },token));
            if (imported.Count == 0) return;
            state.Library.AddRange(imported); SaveState();
            if (assign && project != null) {
                int track = selectedTrack;
                foreach (var m in imported) {
                    if (track < 2 && !m.Video) { if (m.Audio && project.Music.Media == null) Assign(2,m); continue; }
                    if (track == 2 && !m.Audio) continue;
                    Assign(track,m); track++; if (track > 2) break;
                }
                Editor();
            } else if (page == "Библиотека видео") LibraryPage();
            if (!success) return;
        }
        void Assign(int n, Media m) {
            Change(() => {
                Clip c = Track(n); bool wasEmpty = c.Media == null;
                c.Media = m; c.Start = 0; c.End = 0;
                if (n == 2 && wasEmpty) c.Volume = 0.35;
                if (project.Top.Media != null && project.Bottom.Media != null && (wasEmpty || project.Duration <= 0))
                    project.Duration = Math.Min(3600,Math.Min(MediaEngine.Available(project.Top),MediaEngine.Available(project.Bottom)));
            });
        }
        Media SelectMedia(bool video, string title) {
            var win = new Window { Title = title, Owner = this, Width = 460, Height = 420, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = B("Bg") };
            ThemeScope(win);
            var d = new DockPanel { Margin = new Thickness(20) }; win.Content = d;
            var buttons = Row(); DockPanel.SetDock(buttons,Dock.Bottom); d.Children.Add(buttons);
            var list = new ListBox { ItemsSource = state.Library.Where(m => video ? m.Video : m.Audio).ToList(), DisplayMemberPath = "Name", Margin = new Thickness(0,10,0,10) };
            Add(buttons,Btn("Выбрать", () => { if (list.SelectedItem != null) win.DialogResult = true; },true),Btn("Отмена", () => win.DialogResult = false));
            d.Children.Add(list); list.MouseDoubleClick += (a,b) => { if (list.SelectedItem != null) win.DialogResult = true; };
            return win.ShowDialog() == true ? (Media)list.SelectedItem : null;
        }
        void ChooseMedia(int n) {
            var m = SelectMedia(n != 2,trackNames[n]);
            if (m != null) { Assign(n,m); Editor(); }
        }
        void AutoSplit() {
            var m = SelectMedia(true,"Исходное видео для разделения");
            if (m == null) return;
            if (m.Duration < 0.2) throw new InvalidOperationException("Видео слишком короткое.");
            Change(() => {
                project.Top = new Clip { Media = m, End = m.Duration / 2 };
                project.Bottom = new Clip { Media = m, Start = m.Duration / 2, Muted = true };
                project.Duration = Math.Min(3600,m.Duration / 2);
            },true);
        }
        async void ExportVideo() {
            if (project == null || Duration() < 0.1) { MessageBox.Show(this,"Добавьте два видео на дорожки."); return; }
            var dlg = new SaveFileDialog { Title = "Экспорт MP4", Filter = "MP4 видео|*.mp4", DefaultExt = ".mp4", FileName = SafeName(project.Name) + ".mp4" };
            if (dlg.ShowDialog(this) != true) return;
            StopPlayback();
            string id = Guid.NewGuid().ToString("N"), ov = Path.Combine(Store.Cache,id+"-overlay.png"), end = Path.Combine(Store.Cache,id+"-end.png"), label = Path.Combine(Store.Cache,id+"-ad.png");
            string temp = Path.Combine(Path.GetDirectoryName(dlg.FileName), "." + id + ".tmp.mp4");
            try {
                var snapshot = Store.Clone(project);
                var link = state.Links.FirstOrDefault(l => l.Id == snapshot.Ad.LinkId);
                bool adVideo = snapshot.Ad.Mode == "Видео";
                if (adVideo && snapshot.Ad.Video == null) throw new InvalidOperationException("Добавьте рекламное видео.");
                bool card = link != null && (snapshot.Ad.Mode == "Финальный экран" || snapshot.Ad.Mode == "Рекламная заставка");
                bool text = !String.IsNullOrWhiteSpace(snapshot.Caption.Text) || (link != null && !card && !adVideo);
                if (text) Overlay.Save(Overlay.Render(snapshot,card || adVideo ? null : link,false),ov); else ov = null;
                if (card) Overlay.Save(Overlay.Render(snapshot,link,true),end); else end = null;
                if (adVideo) Overlay.Save(Overlay.RenderVideoLabel(snapshot,link),label); else label = null;
                string ff = state.Ffmpeg;
                bool ok = await Operation("Экспорт видео", (token,progress) => Task.Run(() =>
                    MediaEngine.Export(snapshot,temp,ov,end,ff,token,v => progress.Report(v),label),token));
                if (ok) {
                    if (File.Exists(dlg.FileName)) File.Replace(temp,dlg.FileName,null); else File.Move(temp,dlg.FileName);
                    MessageBox.Show(this,"Видео сохранено.\n" + dlg.FileName,"Экспорт завершён",MessageBoxButton.OK,MessageBoxImage.Information);
                }
            } catch (Exception ex) { Error(ex); }
            finally { foreach (string f in new[] { ov,end,label,temp }) if (!String.IsNullOrEmpty(f) && File.Exists(f)) try { File.Delete(f); } catch { } }
        }
        string SafeName(string name) { return String.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.'); }
        async void InstallFfmpeg() {
            if (!Confirm("Загрузить FFmpeg 9.1 с gyan.dev (около 114 МБ) в локальную папку SplitTok?")) return;
            string zip = Path.Combine(Store.Cache,Guid.NewGuid().ToString("N")+".zip");
            try {
                bool ok = await Operation("Установка FFmpeg", (token,progress) => Task.Run(() => {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    var req = (HttpWebRequest)WebRequest.Create("https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip");
                    req.Timeout = 60000; req.ReadWriteTimeout = 60000;
                    using (token.Register(() => req.Abort()))
                    using (var response = req.GetResponse())
                    using (var input = response.GetResponseStream())
                    using (var output = File.Create(zip)) {
                        byte[] buffer = new byte[65536]; int n; long total = 0;
                        while ((n = input.Read(buffer,0,buffer.Length)) > 0) {
                            token.ThrowIfCancellationRequested(); output.Write(buffer,0,n); total += n;
                            if (response.ContentLength > 0) progress.Report(Math.Min(0.9,0.9*total/response.ContentLength));
                        }
                    }
                    using (var sha = SHA256.Create())
                    using (var f = File.OpenRead(zip)) {
                        string hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
                        if (hash != "b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd") throw new InvalidDataException("Контрольная сумма FFmpeg не совпала.");
                    }
                    token.ThrowIfCancellationRequested();
                    string dir = Path.Combine(Store.Root,"Tools"); Directory.CreateDirectory(dir);
                    using (var archive = ZipFile.OpenRead(zip)) {
                        foreach (string name in new[] { "ffmpeg.exe","ffprobe.exe" }) {
                            var entry = archive.Entries.First(e => e.FullName.EndsWith("/bin/"+name,StringComparison.OrdinalIgnoreCase));
                            entry.ExtractToFile(Path.Combine(dir,name),true);
                        }
                    }
                    progress.Report(1);
                },token));
                if (ok) { state.Ffmpeg = Path.Combine(Store.Root,"Tools"); SaveState(); SettingsPage(); }
            } finally { if (File.Exists(zip)) try { File.Delete(zip); } catch { } }
        }
    }
}
