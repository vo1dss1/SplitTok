using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

partial class MakeIcon {
    static void Label(Graphics g, string text, float x, float y, float size, Color color, FontStyle style) {
        using (var font=new Font("Segoe UI",size,style,GraphicsUnit.Pixel))
        using (var brush=new SolidBrush(color)) g.DrawString(text,font,brush,x,y);
    }
    static void Fill(Graphics g, string color, params PointF[] points) {
        using (var brush=new SolidBrush(C(color))) g.FillPolygon(brush,points);
    }
    static void WizardArt(string dir) {
        // Draw at twice the design size for high-DPI setup windows.
        using (var bmp=new Bitmap(656,1256,PixelFormat.Format32bppArgb))
        using (var g=Graphics.FromImage(bmp)) {
            g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(2,2);
            using (var bg=new LinearGradientBrush(new Rectangle(0,0,328,628),C("#17112C"),C("#39255C"),70f))
                g.FillRectangle(bg,0,0,328,628);
            using (var pen=new Pen(Color.FromArgb(34,190,163,255),1)) {
                for (int i=0;i<13;i++) g.DrawEllipse(pen,-150+i*9,85+i*14,590,365);
            }
            using (var pen=new Pen(Color.FromArgb(48,145,122,207),1)) {
                for (int i=0;i<8;i++) g.DrawArc(pen,-130+i*12,390+i*9,510,260,5,170);
            }
            var logo=g.Save(); g.TranslateTransform(23,28); Draw(g,40); g.Restore(logo);
            Label(g,"SplitTok",73,25,24,C("#F5EFFF"),FontStyle.Bold);
            Label(g,"VIDEO STUDIO",74,55,10,C("#C7B6ED"),FontStyle.Bold);
            var phone=g.Save(); g.TranslateTransform(87,119); g.RotateTransform(-7);
            for (int i=10;i>=1;i--) {
                using (var shadow=RoundRect(-3+i*0.4f,3+i*0.8f,155,308,23))
                using (var b=new SolidBrush(Color.FromArgb(15,0,0,0))) g.FillPath(b,shadow);
            }
            using (var body=RoundRect(-3,-3,155,308,23))
            using (var b=new LinearGradientBrush(new Rectangle(-3,-3,155,308),C("#E5D6FF"),C("#7654B2"),45f))
                g.FillPath(b,body);
            using (var screen=RoundRect(2,2,145,298,19)) {
                var clip=g.Save(); g.SetClip(screen);
                using (var sky=new LinearGradientBrush(new Rectangle(2,2,145,150),C("#9676DF"),C("#F2AFBB"),90f))
                    g.FillRectangle(sky,2,2,145,150);
                using (var sun=new SolidBrush(C("#FFE1B7"))) g.FillEllipse(sun,91,31,34,34);
                Fill(g,"#795AB6",new PointF(2,121),new PointF(39,70),new PointF(71,106),new PointF(100,77),new PointF(147,114),new PointF(147,153),new PointF(2,153));
                Fill(g,"#49387E",new PointF(2,132),new PointF(34,107),new PointF(70,126),new PointF(112,98),new PointF(147,121),new PointF(147,153),new PointF(2,153));
                using (var ground=new LinearGradientBrush(new Rectangle(2,151,145,150),C("#4BBFAE"),C("#205B72"),90f))
                    g.FillRectangle(ground,2,151,145,150);
                Fill(g,"#2C8890",new PointF(2,206),new PointF(39,164),new PointF(71,199),new PointF(113,169),new PointF(147,190),new PointF(147,300),new PointF(2,300));
                Fill(g,"#71D9B7",new PointF(2,253),new PointF(46,205),new PointF(78,232),new PointF(117,192),new PointF(147,213),new PointF(147,300),new PointF(2,300));
                Fill(g,"#276E78",new PointF(58,300),new PointF(86,246),new PointF(104,238),new PointF(95,266),new PointF(124,300));
                using (var line=new Pen(Color.FromArgb(200,245,235,255),1.5f)) g.DrawLine(line,2,151,147,151);
                using (var play=new SolidBrush(Color.FromArgb(224,29,20,52))) g.FillEllipse(play,54,132,42,42);
                Fill(g,"#F5EEFF",new PointF(71,142),new PointF(71,164),new PointF(86,153));
                g.Restore(clip);
            }
            g.Restore(phone);
            using (var panel=RoundRect(24,475,280,103,16))
            using (var b=new SolidBrush(Color.FromArgb(185,25,18,47)))
            using (var edge=new Pen(Color.FromArgb(85,196,171,255),1)) {
                g.FillPath(b,panel); g.DrawPath(edge,panel);
            }
            Label(g,"TIMELINE",38,483,10,C("#C7B6ED"),FontStyle.Bold);
            using (var a=RoundRect(38,508,226,14,5))
            using (var b=new SolidBrush(C("#AA8BFA"))) g.FillPath(b,a);
            using (var a=RoundRect(38,528,248,14,5))
            using (var b=new SolidBrush(C("#6CD5B1"))) g.FillPath(b,a);
            using (var a=RoundRect(38,548,166,12,5))
            using (var b=new SolidBrush(C("#E0A7D6"))) g.FillPath(b,a);
            using (var p=new Pen(C("#F8F1FF"),1.5f)) g.DrawLine(p,122,504,122,564);
            Label(g,"VERTICAL VIDEO",25,592,10,C("#C7B6ED"),FontStyle.Bold);
            Label(g,"9:16",267,590,13,C("#F2E9FF"),FontStyle.Bold);
            bmp.Save(Path.Combine(dir,"WizardHero.png"),ImageFormat.Png);
        }
        using (var bmp=new Bitmap(220,220,PixelFormat.Format32bppArgb))
        using (var g=Graphics.FromImage(bmp)) {
            g.Clear(Color.Transparent); Draw(g,220); bmp.Save(Path.Combine(dir,"WizardSmall.png"),ImageFormat.Png);
        }
    }
}
