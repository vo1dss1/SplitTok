using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace SplitTok {
    public class Media {
        public string Id, Name, Path, Proxy, Category;
        public double Duration;
        public bool Audio, Video;
    }
    public class Clip {
        public Media Media;
        public double Start = 0, End = 0, Speed = 1, Volume = 1;
        public bool Muted;
    }
    public class Caption {
        public string Text = "", Font = "Segoe UI", Color = "#FFFFFF", Animation = "Fade";
        public double Size = 72, X = 0.5, Y = 0.23;
    }
    public class Ad {
        public string LinkId = "", Text = "", Mode = "Текст", CTA = "Ссылка в описании";
        public double X = 0.5, Y = 0.82;
        public Media Video;
        public double VideoSeconds = 5, VideoVolume = 0;
    }
    public class Project {
        public string Id = Guid.NewGuid().ToString("N"), Name = "Новый проект";
        public DateTime Updated = DateTime.Now;
        public Clip Top = new Clip(), Bottom = new Clip(), Music = new Clip();
        public double Split = 0.5, Duration = 15;
        public Caption Caption = new Caption();
        public Ad Ad = new Ad();
        public int Fps = 30, Crf = 20;
        public string Template = "Классический";
    }
    public class Link {
        public string Id = Guid.NewGuid().ToString("N"), Name = "", Url = "", Description = "", Offer = "", Logo = "";
    }
    public class Usage {
        public string LinkId, Name, Action;
        public DateTime Date = DateTime.Now;
    }
    public class State {
        public List<Media> Library = new List<Media>();
        public List<Link> Links = new List<Link>();
        public List<Usage> History = new List<Usage>();
        public List<string> Categories = new List<string> { "Minecraft Parkour", "Subway Surfers", "Satisfying", "Gameplay", "Abstract", "Other" };
        public List<Project> Templates = new List<Project>();
        public string Theme = "Светлая", Ffmpeg = "";
    }
    public static class Store {
        public static readonly string Root = Environment.GetEnvironmentVariable("SPLITTOK_DATA_DIR") ??
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SplitTok");
        public static readonly string Projects = System.IO.Path.Combine(Root, "Projects");
        public static readonly string MediaDir = System.IO.Path.Combine(Root, "Media");
        public static readonly string Cache = System.IO.Path.Combine(Root, "Cache");
        static JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        public static void Init() { Directory.CreateDirectory(Projects); Directory.CreateDirectory(MediaDir); Directory.CreateDirectory(Cache); }
        public static string Encode<T>(T value) { return Json.Serialize(value); }
        public static T Decode<T>(string text) { return Json.Deserialize<T>(text); }
        public static T Clone<T>(T value) { return Decode<T>(Encode(value)); }
        public static T Read<T>(string path, T fallback) { return File.Exists(path) ? Decode<T>(File.ReadAllText(path)) : fallback; }
        public static void Write<T>(string path, T value) {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Encode(value));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }
        public static string ProjectPath(string id) { return System.IO.Path.Combine(Projects, id + ".json"); }
        public static List<Project> AllProjects() {
            return Directory.GetFiles(Projects, "*.json").Select(p => Read<Project>(p, null)).Where(p => p != null).OrderByDescending(p => p.Updated).ToList();
        }
    }
}
