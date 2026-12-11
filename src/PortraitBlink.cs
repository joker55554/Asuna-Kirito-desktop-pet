using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AincradDesktop
{
    internal static class PortraitBlink
    {
        // Eye bounds on a 360 x 600 reference with the figure fitted inside 350 x 590.
        private static readonly Dictionary<string,Rect[]> Eyes = new Dictionary<string,Rect[]> {
            {"k-alo", Pair(172,59,16,12,198,60,10,12)},
            {"k-academy", Pair(144,56,14,13,170,51,16,14)},
            {"k-ggo", Pair(138,57,14,16,166,53,18,16)},
            {"a-sao", Pair(132,58,11,15,152,52,18,15)},
            {"a-alo", Pair(139,47,12,14,160,45,16,14)},
            {"a-stacia", Pair(138,53,13,13,161,47,16,14)},
            {"a-casual", Pair(149,56,14,14,173,50,17,15)}
        };

        private static Rect[] Pair(double x,double y,double w,double h,double x2,double y2,double w2,double h2)
        { return new[] {new Rect(x,y,w,h),new Rect(x2,y2,w2,h2)}; }

        internal static ImageSource Draw(BitmapSource source,string id,bool closed)
        {
            var image=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int w=image.PixelWidth,h=image.PixelHeight;
            double scale=Math.Min(350.0/w,590.0/h), left=(360-w*scale)/2,top=(600-h*scale)/2;
            byte[] rgba=new byte[w*h*4];
            image.CopyPixels(rgba,w*4,0);
            var group=new DrawingGroup();
            using(var dc=group.Open())
            {
                dc.DrawImage(source,new Rect(0,0,w,h));
                foreach(Rect eye in Eyes[id])
                {
                    double ex=(eye.X-left)/scale,ey=(eye.Y-top)/scale,ew=eye.Width/scale,eh=eye.Height/scale;
                    int x=Math.Max(0,Math.Min(w-1,(int)(ex+ew*.52)));
                    int y=Math.Max(0,Math.Min(h-1,(int)(ey+eh+1/scale)));
                    int i=(y*w+x)*4;
                    Color skin=Color.FromRgb(rgba[i+2],rgba[i+1],rgba[i]);
                    if(skin.R<170 || skin.G<110) skin=Color.FromRgb(244,207,178);
                    dc.PushTransform(new MatrixTransform(ew,0,0,eh,ex,ey));
                    var area=Geometry.Parse("M -.02,.44 Q .04,-.03 .5,-.04 Q .87,-.06 1.02,.27 L 1.01,.72 Q .89,1.03 .53,1.05 Q .09,1.05 -.02,.44 Z");
                    dc.DrawGeometry(new SolidColorBrush(skin),null,area);
                    if(!closed)
                    {
                        dc.PushClip(area);
                        dc.PushClip(new RectangleGeometry(new Rect(0,.48,1,.5)));
                        dc.DrawImage(source,new Rect(-ex/ew,.48-ey*.50/eh,w/ew,h*.50/eh));
                        dc.Pop();dc.Pop();
                    }
                    var lash=Geometry.Parse(closed ?
                        "M .00,.47 Q .47,.87 1,.38 Q .59,1 .08,.60 Z" :
                        "M .00,.49 Q .50,.38 1,.46 Q .58,.55 .05,.58 Z");
                    dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(76,53,49)),null,lash);
                    dc.Pop();
                }
            }
            var frame=new DrawingImage(group);frame.Freeze();return frame;
        }
    }
}
