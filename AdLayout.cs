using System;

namespace SplitTok {
    public static class AdLayout {
        public const int Width=900, Height=506, LabelHeight=108;
        public static int Left(Ad ad) { return (int)Math.Round((Math.Max(450,Math.Min(630,ad.X*1080))-Width/2)/2)*2; }
        public static int Top(Ad ad) { return (int)Math.Round((Math.Max(270,Math.Min(1500,ad.Y*1920))-Height/2)/2)*2; }
        public static double Duration(Ad ad, double total) {
            return ad.Video == null ? 0 : Math.Max(0,Math.Min(total,Math.Min(ad.Video.Duration,ad.VideoSeconds)));
        }
    }
}
