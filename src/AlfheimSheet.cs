using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AincradDesktop
{
    internal static class AlfheimSheet
    {
        internal static ImageSource[] Frames(BitmapSource original,bool kirito)
        {
            var atlas=CleanAlpha(original);
            var frames=new ImageSource[9];
            int[] anchors=kirito?new[]{210,628,1046,213,631,1043,214,631,1013}:
                new[]{225,617,1009,215,612,1004,223,616,1026};
            int[] soles=kirito?new[]{413,413,413,831,831,830,1250,1250,1252}:
                new[]{414,414,414,830,830,830,1249,1249,1248};
            const double scale=2.36;
            for(int i=0;i<9;i++)
            {
                int x=(i%3)*418,y=(i/3)*418;
                var sprite=new CroppedBitmap(atlas,new Int32Rect(x,y,418,418));
                var box=new Rect(420-(anchors[i]-x)*scale,987-(soles[i]-y)*scale,418*scale,418*scale);
                frames[i]=PetArt.Frame(sprite,box);
                if(i==0)
                {
                    // Only replace the eyelids, keeping the head and body absolutely still between frames.
                    Rect eyes=kirito?new Rect(204,51,37,18):new Rect(203,36,35,22);
                    for(int b=1;b<=2;b++)
                    {
                        var group=new DrawingGroup();
                        using(var dc=group.Open())
                        {
                            dc.DrawImage(sprite,new Rect(0,0,418,418));
                            int shift=b*(kirito?418:392);
                            var patch=new CroppedBitmap(atlas,new Int32Rect((int)eyes.X+shift,(int)eyes.Y,
                                (int)eyes.Width,(int)eyes.Height));
                            dc.PushOpacity(kirito && b==1?.68:1);
                            dc.DrawImage(patch,eyes);dc.Pop();
                        }
                        frames[b]=PetArt.Frame(new DrawingImage(group),box);
                    }
                    i=2;
                }
                else if(i==7 && kirito)
                {
                    // Keep the raised hand on the same side and pivot it at the cuff.
                    var group=new DrawingGroup();
                    var hand=Geometry.Parse("M 252,72 L 302,72 L 301,113 L 277,126 L 253,125 L 248,116 Z");
                    var rect=new Rect(0,0,418,418);
                    using(var dc=group.Open())
                    {
                        dc.DrawRectangle(Brushes.Transparent,null,rect);
                        dc.PushClip(Geometry.Combine(new RectangleGeometry(rect),hand,GeometryCombineMode.Exclude,null));
                        dc.DrawImage(sprite,rect);dc.Pop();
                        dc.PushTransform(new RotateTransform(-15,264,120));dc.PushClip(hand);
                        dc.DrawImage(sprite,rect);dc.Pop();dc.Pop();
                    }
                    frames[6]=PetArt.Frame(new DrawingImage(group),box);
                }
            }
            return frames;
        }

        private static BitmapSource CleanAlpha(BitmapSource input)
        {
            var source=new FormatConvertedBitmap(input,PixelFormats.Bgra32,null,0);
            int stride=source.PixelWidth*4;
            byte[] pixels=new byte[stride*source.PixelHeight];
            source.CopyPixels(pixels,stride,0);
            // Remove the nearly invisible matte around the cels; transparent space must pass mouse clicks.
            for(int i=3;i<pixels.Length;i+=4)
            {
                int a=pixels[i];
                if(a<12)pixels[i]=0;
                else if(a<40)pixels[i]=(byte)((a-12)*40/28);
            }
            var image=BitmapSource.Create(source.PixelWidth,source.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,stride);
            image.Freeze();return image;
        }
    }
}
