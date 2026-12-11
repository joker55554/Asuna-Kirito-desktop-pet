using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AincradDesktop
{
    internal enum Pose { Idle, Walk, Wave, Sit }

    internal sealed class PetArt
    {
        internal const double Aspect = 0.84;
        private const int CanvasWidth = 840, CanvasHeight = 1000;
        private readonly ImageSource[] eyes, steps, waves;
        private readonly ImageSource sitting;
        private static readonly int[] Gait = { 0, 1, 2, 1 };

        internal PetArt(Outfit outfit)
        {
            if (outfit.Id!="k-sao")
            {
                BitmapImage portrait=Load(outfit.Id+".png");
                double height=965, width=height*portrait.PixelWidth/portrait.PixelHeight;
                var standBox=new Rect((CanvasWidth-width)/2,987-height,width,height);
                eyes=new[] {Frame(portrait,standBox),Frame(PortraitBlink.Draw(portrait,outfit.Id,false),standBox),
                    Frame(PortraitBlink.Draw(portrait,outfit.Id,true),standBox)};
                BitmapImage actions=Load(outfit.Id+".actions.png");
                int w=actions.PixelWidth/3,h=actions.PixelHeight/2;
                var actionFrames=new ImageSource[6];
                for(int i=0;i<actionFrames.Length;i++)
                {
                    var tile=new CroppedBitmap(actions,new Int32Rect(i%3*w,i/3*h,w,h));
                    actionFrames[i]=Frame(tile,new Rect(0,0,CanvasWidth,CanvasHeight));
                }
                steps=new[] {actionFrames[0],actionFrames[1],actionFrames[2]};
                waves=new[] {actionFrames[3],actionFrames[4]};
                sitting=actionFrames[5];
                return;
            }
            BitmapImage stand = Load("kirito.png");
            double scale = (double)CanvasHeight / stand.PixelHeight;
            var box = new Rect(CanvasWidth / 2 - 285 * scale, 0,
                stand.PixelWidth * scale, CanvasHeight);
            eyes = new[] { Frame(stand, box), Frame(Eyelids.DrawFrame(stand, true, false), box),
                Frame(Eyelids.DrawFrame(stand, true, true), box) };

            BitmapImage atlas = Load("kirito.actions.png");
            // Per-frame torso anchors and soles, measured on the source sheet.
            int[] anchors = {231,621,1021,231,622,1012};
            int[] soles = {596,596,596,1240,1240,1244};
            double[] scales = {1.69,1.69,1.69,1.65,1.65,1.65};
            ImageSource[] cells = new ImageSource[6];
            for (int i = 0; i < cells.Length; i++)
            {
                int left = i % 3 * 418, top = i / 3 * 627;
                var tile = new CroppedBitmap(atlas, new Int32Rect(left, top, 418, 627));
                var bounds = new Rect(420 - (anchors[i] - left) * scales[i], 987 - (soles[i] - top) * scales[i],
                    tile.PixelWidth * scales[i], tile.PixelHeight * scales[i]);
                cells[i] = Frame(tile, bounds);
                if (i == 4)
                {
                    // The alternate drawing raises the other arm. Animate the same gloved wrist instead.
                    var ink = new DrawingGroup();
                    Geometry hand = Geometry.Parse("M 240,105 L 298,100 L 302,143 L 267,164 L 249,156 Z");
                    Geometry rest = Geometry.Combine(new RectangleGeometry(new Rect(0,0,418,627)), hand,
                        GeometryCombineMode.Exclude, null);
                    using (var dc = ink.Open())
                    {
                        var tileRect = new Rect(0,0,418,627);
                        dc.DrawRectangle(Brushes.Transparent, null, tileRect);
                        dc.PushClip(rest);
                        dc.DrawImage(tile, tileRect);
                        dc.Pop();
                        dc.PushTransform(new RotateTransform(-11, 258, 155));
                        dc.PushClip(hand);
                        dc.DrawImage(tile, tileRect);
                        dc.Pop();
                        dc.Pop();
                    }
                    cells[3] = Frame(new DrawingImage(ink), bounds);
                }
            }
            steps = new[] {cells[0],cells[1],cells[2]};
            waves = new[] {cells[3],cells[4]};
            sitting = cells[5];
        }

        internal ImageSource Select(Pose pose, double age, int blinkFrame)
        {
            switch (pose)
            {
                case Pose.Walk: return steps[Gait[(int)(age / 0.16) % Gait.Length]];
                case Pose.Wave: return waves[(int)(age / 0.20) % waves.Length];
                case Pose.Sit: return sitting;
                default: return eyes[blinkFrame];
            }
        }

        internal static DrawingImage Frame(ImageSource image, Rect rect)
        {
            var group = new DrawingGroup();
            var canvas = new Rect(0, 0, CanvasWidth, CanvasHeight);
            using (DrawingContext dc = group.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, canvas);
                dc.DrawImage(image, rect);
            }
            group.ClipGeometry = new RectangleGeometry(canvas);
            var frame = new DrawingImage(group);
            frame.Freeze();
            return frame;
        }

        private static BitmapImage Load(string resource)
        {
            var image = new BitmapImage();
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null) throw new FileNotFoundException("找不到角色素材。", resource);
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
    }
}
