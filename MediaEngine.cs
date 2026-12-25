using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SplitTok {
    public static class MediaEngine {
        static string Number(double n) { return n.ToString("0.######", CultureInfo.InvariantCulture); }
        public static string Tool(string name, string configured) {
            foreach (string dir in new[] { configured, Path.Combine(Store.Root, "Tools"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "ffmpeg"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg", "bin"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin") }) {
                if (!String.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, name + ".exe"))) return Path.Combine(dir, name + ".exe");
            }
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) {
                try { if (File.Exists(Path.Combine(dir.Trim('"'), name + ".exe"))) return Path.Combine(dir.Trim('"'), name + ".exe"); } catch { }
            }
            throw new FileNotFoundException("Не найден " + name + ". Установите FFmpeg в настройках.");
        }
        // Quote each argument according to Windows command-line parsing rules.
        internal static string Quote(string s) {
            StringBuilder q = new StringBuilder("\"");
            int slashes = 0;
            foreach (char ch in s) {
                if (ch == '\\') { slashes++; continue; }
                if (ch == '"') { q.Append('\\', slashes * 2 + 1); q.Append(ch); }
                else { q.Append('\\', slashes); q.Append(ch); }
                slashes = 0;
            }
            return q.Append('\\', slashes * 2).Append('"').ToString();
        }
        static Process Start(string exe, IEnumerable<string> args) {
            Process p = new Process();
            p.StartInfo = new ProcessStartInfo(exe, String.Join(" ", args.Select(Quote))) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            p.Start(); return p;
        }
        internal static string Run(string exe, IEnumerable<string> args, CancellationToken token, Action<double> progress, double duration) {
            token.ThrowIfCancellationRequested();
            using (Process p = Start(exe, args))
            using (token.Register(() => { try { if (!p.HasExited) p.Kill(); } catch { } })) {
                Task<string> errors = p.StandardError.ReadToEndAsync();
                StringBuilder output = new StringBuilder();
                string line;
                while ((line = p.StandardOutput.ReadLine()) != null) {
                    if (progress != null && line.StartsWith("out_time_us=")) {
                        double us;
                        if (Double.TryParse(line.Substring(12), NumberStyles.Float, CultureInfo.InvariantCulture, out us))
                            progress(Math.Min(0.99, us / 1000000 / Math.Max(0.01, duration)));
                    } else if (progress == null) output.AppendLine(line);
                }
                p.WaitForExit(); string err = errors.Result;
                token.ThrowIfCancellationRequested();
                if (p.ExitCode != 0) throw new InvalidOperationException(String.IsNullOrWhiteSpace(err) ? "FFmpeg завершился с ошибкой." : err);
                return output.ToString();
            }
        }
        public static Media Import(string source, string category, string ffmpeg, CancellationToken token) {
            string probe = Tool("ffprobe", ffmpeg);
            string json = Run(probe, new[] { "-v", "error", "-show_format", "-show_streams", "-of", "json", source }, token, null, 0);
            var data = Store.Decode<Dictionary<string, object>>(json);
            var streams = (System.Collections.IEnumerable)data["streams"];
            bool video = false, audio = false;
            foreach (object stream in streams) {
                var s = (Dictionary<string, object>)stream;
                if (!s.ContainsKey("codec_type")) continue;
                video |= (string)s["codec_type"] == "video";
                audio |= (string)s["codec_type"] == "audio";
            }
            double duration;
            var format = (Dictionary<string, object>)data["format"];
            if ((!video && !audio) || !format.ContainsKey("duration") ||
                !Double.TryParse(Convert.ToString(format["duration"]), NumberStyles.Float, CultureInfo.InvariantCulture, out duration) ||
                Double.IsInfinity(duration) || Double.IsNaN(duration) || duration <= 0)
                throw new InvalidOperationException("Файл не содержит поддерживаемого видео или аудио с известной длительностью.");
            string id = Guid.NewGuid().ToString("N");
            string dest = Path.Combine(Store.MediaDir, id + Path.GetExtension(source));
            string proxy = video ? Path.Combine(Store.Cache, id + ".mp4") : dest;
            try {
                File.Copy(source, dest);
                if (video) Run(Tool("ffmpeg", ffmpeg), new[] {
                    "-v", "error", "-y", "-i", dest, "-map", "0:v:0", "-map", "0:a:0?", "-vf",
                    "scale=trunc(iw*min(1\\,min(854/iw\\,480/ih))/2)*2:trunc(ih*min(1\\,min(854/iw\\,480/ih))/2)*2",
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "26", "-pix_fmt", "yuv420p",
                    "-c:a", "aac", "-movflags", "+faststart", "-threads", "4", proxy
                }, token, null, 0);
                return new Media { Id = id, Name = Path.GetFileName(source), Path = dest, Proxy = proxy, Category = category, Duration = duration, Video = video, Audio = audio };
            } catch { if (File.Exists(dest)) File.Delete(dest); if (proxy != dest && File.Exists(proxy)) File.Delete(proxy); throw; }
        }
        public static double Available(Clip c) {
            return c == null || c.Media == null ? 0 : Math.Max(0, ((c.End > 0 ? Math.Min(c.End,c.Media.Duration) : c.Media.Duration) - c.Start) / Math.Max(0.25, c.Speed));
        }
        public static double Length(Project p) {
            return Math.Max(0, Math.Min(p.Duration, Math.Min(Available(p.Top), Available(p.Bottom))));
        }
        static void AudioFilter(List<string> filters, List<string> labels, Clip c, int input, string label, double duration, bool loop) {
            if (c.Media == null || !c.Media.Audio || c.Muted || c.Volume <= 0) return;
            filters.Add("[" + input + ":a]atrim=start=" + Number(c.Start) + ":duration=" + Number(duration * c.Speed) +
                ",asetpts=PTS-STARTPTS,atempo=" + Number(c.Speed) + ",volume=" + Number(c.Volume) + ",apad,atrim=duration=" + Number(duration) + "[" + label + "]");
            labels.Add("[" + label + "]");
        }
        public static void Export(Project p, string output, string overlay, string endCard, string ffmpeg, CancellationToken token, Action<double> progress, string adLabel = null) {
            double d = Length(p);
            if (d < 0.1) throw new InvalidOperationException("Добавьте два видео и проверьте границы обрезки.");
            if (p.Fps != 30 && p.Fps != 60) throw new InvalidOperationException("Недопустимый FPS.");
            int top = Math.Max(2, Math.Min(1918, (int)Math.Round(1920 * p.Split / 2) * 2));
            var args = new List<string> { "-hide_banner", "-v", "error", "-y", "-filter_complex_threads", "2" };
            foreach (Clip c in new[] { p.Top, p.Bottom }) { args.Add("-i"); args.Add(c.Media.Path); }
            bool music = p.Music.Media != null && p.Music.Media.Audio && !p.Music.Muted && p.Music.Volume > 0;
            int next = 2, musicIndex = -1;
            if (music) { musicIndex = next++; args.Add("-stream_loop"); args.Add("-1"); args.Add("-i"); args.Add(p.Music.Media.Path); }
            bool adVideo=p.Ad.Mode == "Видео" && p.Ad.Video != null;
            int adIndex=-1, labelIndex=-1;
            if (adVideo) { adIndex=next++; args.Add("-i"); args.Add(p.Ad.Video.Path); }
            int overlayIndex = -1, endIndex = -1;
            if (!String.IsNullOrEmpty(overlay)) { overlayIndex = next++; args.AddRange(new[] { "-loop", "1", "-i", overlay }); }
            if (!String.IsNullOrEmpty(endCard)) { endIndex = next++; args.AddRange(new[] { "-loop", "1", "-i", endCard }); }
            if (adVideo && !String.IsNullOrEmpty(adLabel)) { labelIndex=next++; args.AddRange(new[] { "-loop","1","-i",adLabel }); }
            var f = new List<string>();
            Clip[] clips = { p.Top, p.Bottom };
            for (int i = 0; i < 2; i++) {
                Clip c = clips[i]; int h = i == 0 ? top : 1920 - top;
                f.Add("[" + i + ":v]trim=start=" + Number(c.Start) + ":duration=" + Number(d * c.Speed) +
                    ",setpts=(PTS-STARTPTS)/" + Number(c.Speed) + ",fps=" + p.Fps +
                    ",scale=1080:" + h + ":force_original_aspect_ratio=increase:force_divisible_by=2,crop=1080:" + h +
                    ",setsar=1,format=yuv420p[v" + i + "]");
            }
            f.Add("[v0][v1]vstack=inputs=2[base]");
            string video = "base";
            if (adVideo) {
                double seconds=AdLayout.Duration(p.Ad,d);
                f.Add("["+adIndex+":v]trim=duration="+Number(seconds)+",setpts=PTS-STARTPTS,fps="+p.Fps+
                    ",scale=900:506:force_original_aspect_ratio=increase:force_divisible_by=2,crop=900:506,setsar=1[advid]");
                f.Add("["+video+"][advid]overlay="+AdLayout.Left(p.Ad)+":"+AdLayout.Top(p.Ad)+
                    ":eof_action=pass:repeatlast=0:enable='lt(t,"+Number(seconds)+")'[withad]"); video="withad";
                if (labelIndex >= 0) {
                    f.Add("["+labelIndex+":v]format=rgba[adlabel]");
                    f.Add("["+video+"][adlabel]overlay=0:0:shortest=1:enable='lt(t,"+Number(seconds)+")'[labeled]"); video="labeled";
                }
            }
            if (overlayIndex >= 0) {
                string ov = "[" + overlayIndex + ":v]format=rgba";
                if (p.Caption.Animation == "Fade") ov += ",fade=t=in:st=0:d=0.5:alpha=1";
                f.Add(ov + "[ov]");
                string y = p.Caption.Animation == "Slide" ? "if(lt(t,0.5),80*(1-t/0.5),0)" : "0";
                f.Add("[" + video + "][ov]overlay=x=0:y='" + y + "':shortest=1[withtext]"); video = "withtext";
            }
            if (endIndex >= 0) {
                f.Add("[" + endIndex + ":v]format=rgba[endcard]");
                string when = p.Ad.Mode == "Рекламная заставка" ? "lt(t," + Number(Math.Min(3,d)) + ")" : "gte(t," + Number(Math.Max(0, d - 3)) + ")";
                f.Add("[" + video + "][endcard]overlay=0:0:enable='" + when + "':shortest=1[finalv]"); video = "finalv";
            }
            var audio = new List<string>();
            AudioFilter(f, audio, p.Top, 0, "a0", d, false);
            AudioFilter(f, audio, p.Bottom, 1, "a1", d, false);
            if (music) AudioFilter(f, audio, p.Music, musicIndex, "am", d, true);
            if (adVideo && p.Ad.Video.Audio && p.Ad.VideoVolume > 0) {
                f.Add("["+adIndex+":a]atrim=duration="+Number(AdLayout.Duration(p.Ad,d))+
                    ",asetpts=PTS-STARTPTS,volume="+Number(Math.Min(1,p.Ad.VideoVolume))+",apad,atrim=duration="+Number(d)+"[aa]");
                audio.Add("[aa]");
            }
            if (audio.Count > 1) f.Add(String.Join("", audio) + "amix=inputs=" + audio.Count + ":duration=longest:normalize=0,alimiter=limit=0.95[aout]");
            args.AddRange(new[] { "-filter_complex", String.Join(";", f), "-map", "[" + video + "]" });
            if (audio.Count == 1) args.AddRange(new[] { "-map", audio[0] });
            if (audio.Count > 1) args.AddRange(new[] { "-map", "[aout]" });
            args.AddRange(new[] { "-t", Number(d), "-c:v", "libx264", "-preset", "veryfast", "-crf", p.Crf.ToString(CultureInfo.InvariantCulture),
                "-pix_fmt", "yuv420p", "-r", p.Fps.ToString(CultureInfo.InvariantCulture), "-threads", "4", "-c:a", "aac", "-b:a", "192k",
                "-movflags", "+faststart", "-progress", "pipe:1", output });
            Run(Tool("ffmpeg", ffmpeg), args, token, progress, d);
            progress(1);
        }
    }
}
