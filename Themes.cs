using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace SplitTok {
    public static class Themes {
        // Background, surface, soft surface, text, secondary text, border, accent, text on accent.
        static readonly Dictionary<string,string[]> palettes = new Dictionary<string,string[]> {
            {"Светлая сирень", new[]{"#F8F7FC","#FFFFFF","#EFECF7","#211B32","#655D75","#E2DDEA","#6844B8","#FFFFFF"}},
            {"Тёмная сирень", new[]{"#16131F","#211D2C","#30283F","#F0EAFB","#BDB2CE","#40364F","#CBB6FF","#302052"}},
            {"Тёмно-зелёная", new[]{"#101C17","#182820","#23382D","#E1F2E6","#A8C6B3","#354D40","#83D5A2","#123822"}},
            {"Светло-зелёная", new[]{"#F3F9F3","#FFFFFF","#E1EFE2","#172B1C","#49654F","#C9DDCB","#27673D","#FFFFFF"}},
            {"Океан", new[]{"#101D2B","#172A3B","#213B51","#E1F0FF","#A9C4DE","#34516A","#78C8F5","#07334C"}},
            {"Графит", new[]{"#191A1D","#24262A","#32353A","#F1F1F3","#B8BCC5","#44474E","#C4CCD9","#262B33"}},
            {"Янтарь", new[]{"#231B10","#322719","#44351F","#FFF1D8","#D4BD97","#5B482D","#FFC56D","#422900"}},
            {"Розовый кварц", new[]{"#FFF5F8","#FFFFFF","#F9E4EC","#371C29","#795264","#E8C9D7","#A83B6A","#FFFFFF"}},
            {"Лазурь", new[]{"#F2F7FF","#FFFFFF","#E0ECFF","#17283F","#49617D","#C8D9F0","#245FA9","#FFFFFF"}},
            {"Обсидиан", new[]{"#17151E","#221E2E","#302840","#F1EAFE","#C0B4D2","#443953","#D8A5FF","#3C1954"}}
        };
        public static IEnumerable<string> Names { get { return palettes.Keys; } }
        public static string Normalize(string name) {
            if (name == "Светлая") return "Светлая сирень";
            if (name == "Тёмная") return "Тёмная сирень";
            return name != null && palettes.ContainsKey(name) ? name : "Светлая сирень";
        }
        public static Color Parse(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static Color Mix(Color a, Color b, double amount) {
            return Color.FromRgb((byte)(a.R+(b.R-a.R)*amount),(byte)(a.G+(b.G-a.G)*amount),(byte)(a.B+(b.B-a.B)*amount));
        }
        public static Dictionary<string,Brush> BrushesFor(string name) {
            string[] keys = {"Bg","Surface","Soft","Ink","Muted","Line","Accent","OnAccent"};
            string[] values = palettes[Normalize(name)];
            var colors = new Dictionary<string,Color>();
            for (int i=0;i<keys.Length;i++) colors[keys[i]]=Parse(values[i]);
            Color bg=colors["Bg"], surface=colors["Surface"], accent=colors["Accent"], ink=colors["Ink"];
            colors["Hero"] = Mix(Parse("#171520"),accent,0.32);
            colors["HeroText"] = Parse("#FFFFFF");
            colors["HeroMuted"] = Mix(Parse("#FFFFFF"),accent,0.25);
            colors["HeroOrb"] = Mix(colors["Hero"],accent,0.25);
            colors["HeroOrb2"] = Mix(colors["Hero"],accent,0.38);
            colors["HeroScreen"] = Mix(accent,Parse("#FFFFFF"),0.35);
            colors["HeroHill"] = Mix(accent,Parse("#172332"),0.38);
            colors["HeroSun"] = Parse("#FFD3A0");
            colors["HeroGround"] = Mix(accent,Parse("#39A58D"),0.60);
            colors["HeroDeep"] = Mix(colors["HeroGround"],Parse("#102B30"),0.40);
            colors["HeroLight"] = Mix(colors["HeroGround"],Parse("#D9FFEB"),0.40);
            colors["PreviewBg"] = Mix(Parse("#101018"),accent,0.12);
            colors["PreviewTop"] = Mix(Parse("#17151F"),accent,0.36);
            colors["PreviewBottom"] = Mix(Parse("#17151F"),colors["HeroGround"],0.38);
            colors["PreviewInk"] = Parse("#FFFFFF");
            colors["TrackTop"] = Mix(surface,accent,0.26);
            colors["TrackBottom"] = Mix(surface,colors["HeroGround"],0.29);
            colors["TrackAudio"] = Mix(surface,Parse("#E6A553"),0.32);
            colors["TrackInk"] = ink;
            colors["Hover"] = Mix(colors["Soft"],accent,0.16);
            var result = new Dictionary<string,Brush>();
            foreach (var pair in colors) { var brush = new SolidColorBrush(pair.Value); brush.Freeze(); result[pair.Key]=brush; }
            return result;
        }
    }
}
