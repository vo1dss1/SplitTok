using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

partial class MakeIcon {
    static Color C(string hex) { return ColorTranslator.FromHtml(hex); }
    static GraphicsPath RoundRect(float x, float y, float w, float h, float r) {
        var p = new GraphicsPath();
        p.AddArc(x,y,r*2,r*2,180,90); p.AddArc(x+w-r*2,y,r*2,r*2,270,90);
        p.AddArc(x+w-r*2,y+h-r*2,r*2,r*2,0,90); p.AddArc(x,y+h-r*2,r*2,r*2,90,90);
        p.CloseFigure(); return p;
    }
    static PointF Near(PointF a, PointF b, float distance) {
        float dx=b.X-a.X, dy=b.Y-a.Y, len=(float)Math.Sqrt(dx*dx+dy*dy);
        return new PointF(a.X+dx*distance/len,a.Y+dy*distance/len);
    }
    static GraphicsPath Ribbon(PointF[] points, float radius) {
        var p = new GraphicsPath();
        for (int i=0;i<points.Length;i++) {
            PointF prev=points[(i+points.Length-1)%points.Length], cur=points[i], next=points[(i+1)%points.Length];
            PointF a=Near(cur,prev,radius), b=Near(cur,next,radius);
            if (i==0) p.StartFigure();
            var c1=new PointF(a.X+(cur.X-a.X)*2/3,a.Y+(cur.Y-a.Y)*2/3);
            var c2=new PointF(b.X+(cur.X-b.X)*2/3,b.Y+(cur.Y-b.Y)*2/3);
            p.AddBezier(a,c1,c2,b);
        }
        p.CloseFigure(); return p;
    }
    static void Draw(Graphics g, int size) {
        g.SmoothingMode=SmoothingMode.AntiAlias; g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.ScaleTransform(size/256f,size/256f);
        using (var tile=RoundRect(8,8,240,240,55))
        using (var fill=new LinearGradientBrush(new Rectangle(8,8,240,240),C("#302052"),C("#7149B8"),48f))
        using (var edge=new Pen(Color.FromArgb(95,222,206,255),2)) {
            g.FillPath(fill,tile); g.DrawPath(edge,tile);
        }
        var top=new[] { new PointF(66,63),new PointF(205,63),new PointF(177,113),new PointF(40,113) };
        var bottom=new[] { new PointF(79,142),new PointF(216,142),new PointF(188,192),new PointF(51,192) };
        using (var p=Ribbon(top,8))
        using (var fill=new LinearGradientBrush(new Rectangle(40,63,165,50),C("#F2E9FF"),C("#BDA3FF"),0f))
            g.FillPath(fill,p);
        using (var p=Ribbon(bottom,8))
        using (var fill=new LinearGradientBrush(new Rectangle(51,142,165,50),C("#B3FFE3"),C("#57D7AD"),0f))
            g.FillPath(fill,p);
    }
    static void Main(string[] args) {
        string dir=Path.GetFullPath(args[0]); Directory.CreateDirectory(dir);
        int[] sizes={16,24,32,48,64,128,256};
        byte[][] images=new byte[sizes.Length][];
        for (int i=0;i<sizes.Length;i++) {
            using (var bmp=new Bitmap(sizes[i],sizes[i],PixelFormat.Format32bppArgb))
            using (var g=Graphics.FromImage(bmp))
            using (var mem=new MemoryStream()) {
                g.Clear(Color.Transparent); Draw(g,sizes[i]); bmp.Save(mem,ImageFormat.Png); images[i]=mem.ToArray();
                if (sizes[i]==256) File.WriteAllBytes(Path.Combine(dir,"SplitTok.png"),images[i]);
            }
        }
        using (var w=new BinaryWriter(File.Create(Path.Combine(dir,"SplitTok.ico")))) {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            for (int i=0;i<sizes.Length;i++) {
                w.Write((byte)(sizes[i]==256?0:sizes[i])); w.Write((byte)(sizes[i]==256?0:sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32);
                w.Write(images[i].Length); w.Write(offset); offset+=images[i].Length;
            }
            foreach (var image in images) w.Write(image);
        }
        WizardArt(dir);
    }
}
