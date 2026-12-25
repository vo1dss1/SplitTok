using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SplitTok {
    public static class InternetMedia {
        public static Uri Validate(string value) {
            Uri uri;
            if (!Uri.TryCreate(value.Trim(),UriKind.Absolute,out uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
                throw new InvalidOperationException("Укажите полный HTTP или HTTPS адрес видео.");
            return uri;
        }
        static bool Youtube(Uri uri) {
            string h=uri.IdnHost.ToLowerInvariant();
            return h == "youtu.be" || h == "youtube.com" || h.EndsWith(".youtube.com") || h == "youtube-nocookie.com" || h.EndsWith(".youtube-nocookie.com");
        }
        static string ToolPath(string name) {
            foreach (string dir in new[] { Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tools"), Path.Combine(Store.Root,"Tools") }) {
                string path=Path.Combine(dir,name); if (File.Exists(path)) return path;
            }
            throw new FileNotFoundException("Компонент импорта YouTube не найден. Переустановите SplitTok.");
        }
        static string YoutubeDownload(Uri uri, string dir, CancellationToken token, Action<double> progress, out string title) {
            title = null;
            string python=ToolPath(Path.Combine("python","python.exe")), deno=ToolPath("deno.exe");
            string[] args={ "-m","yt_dlp","--ignore-config","--no-playlist","--no-cache-dir","--no-part","--no-mtime",
                "--no-warnings","--no-colors","--fixup","never","--js-runtimes","deno:"+deno,
                "--format","bv[ext=mp4]/bv","--output",Path.Combine(dir,"source.%(ext)s"),
                "--newline","--progress","--progress-template","download:PROGRESS:%(progress.downloaded_bytes)s:%(progress.total_bytes,progress.total_bytes_estimate)s",
                "--print","after_move:TITLE:%(title)s","--no-simulate","--",uri.AbsoluteUri };
            var info=new ProcessStartInfo(python,String.Join(" ",args.Select(MediaEngine.Quote))) {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8, WorkingDirectory=Path.GetDirectoryName(python)
            };
            info.EnvironmentVariables["PYTHONUTF8"]="1";
            using (var p=Process.Start(info))
            using (token.Register(() => { try { if (!p.HasExited) p.Kill(); } catch { } })) {
                Task<string> errors=p.StandardError.ReadToEndAsync(); string line;
                while ((line=p.StandardOutput.ReadLine()) != null) {
                    if (line.StartsWith("TITLE:")) title = line.Substring(6).Trim();
                    if (line.StartsWith("PROGRESS:")) {
                        var parts=line.Split(':'); double got,total;
                        if (parts.Length >= 3 && Double.TryParse(parts[1],out got) && Double.TryParse(parts[2],out total) && total > 0)
                            progress(0.75*Math.Min(1,got/total));
                    }
                }
                p.WaitForExit(); string err=errors.Result; token.ThrowIfCancellationRequested();
                if (p.ExitCode != 0) throw new InvalidOperationException("Не удалось загрузить видео YouTube. "+err);
            }
            string file=Directory.GetFiles(dir,"source.*").FirstOrDefault();
            if (file == null) throw new InvalidOperationException("YouTube не предоставил доступный видеопоток.");
            return file;
        }
        static string DirectDownload(Uri uri, string dir, CancellationToken token, Action<double> progress) {
            string ext=Path.GetExtension(uri.AbsolutePath);
            if (String.IsNullOrEmpty(ext) || ext.Length > 7 || ext.Skip(1).Any(c => !Char.IsLetterOrDigit(c))) ext=".mp4";
            string file=Path.Combine(dir,"source"+ext);
            var req=(HttpWebRequest)WebRequest.Create(uri); req.Timeout=60000; req.ReadWriteTimeout=60000;
            using (token.Register(() => req.Abort()))
            using (var response=req.GetResponse())
            using (var input=response.GetResponseStream())
            using (var output=File.Create(file)) {
                byte[] buffer=new byte[65536]; long total=0; int n;
                while ((n=input.Read(buffer,0,buffer.Length)) > 0) {
                    token.ThrowIfCancellationRequested(); output.Write(buffer,0,n); total+=n;
                    if (response.ContentLength > 0) progress(0.75*Math.Min(1,(double)total/response.ContentLength));
                }
            }
            return file;
        }
        public static Media Import(string url, string category, string ffmpeg, CancellationToken token, Action<double> progress) {
            MediaEngine.Tool("ffmpeg",ffmpeg); MediaEngine.Tool("ffprobe",ffmpeg);
            Uri uri=Validate(url); string dir=Path.Combine(Store.Cache,"online-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try {
                // Online imports contain video only. Audio can be added from the local library.
                string title=null;
                string source=Youtube(uri) ? YoutubeDownload(uri,dir,token,progress,out title) : DirectDownload(uri,dir,token,progress);
                token.ThrowIfCancellationRequested(); progress(0.78);
                string video=Path.Combine(dir,"video.mkv");
                MediaEngine.Run(MediaEngine.Tool("ffmpeg",ffmpeg),new[] { "-v","error","-y","-i",source,"-map","0:v:0","-an","-c:v","copy",video },token,null,0);
                var media=MediaEngine.Import(video,category,ffmpeg,token);
                string name=Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(uri.AbsolutePath));
                media.Name=!String.IsNullOrWhiteSpace(title) ? title : String.IsNullOrWhiteSpace(name) || name == "watch" ? (Youtube(uri) ? "YouTube видео" : uri.Host+" видео") : name;
                progress(1); return media;
            } finally {
                // The directory is created here with a unique name under the application cache.
                try { foreach (string file in Directory.GetFiles(dir)) File.Delete(file); Directory.Delete(dir); } catch { }
            }
        }
    }
}
