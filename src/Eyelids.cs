using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AincradDesktop
{
    internal static class Eyelids
    {
        // Paths are traced at 4x magnification relative to each portrait's face crop.
        private sealed class Eye
        {
            internal string Cover, Opening, HalfLash, ClosedLash;
            internal Color UpperSkin, LowerSkin, Ink;

            internal Eye(string cover, string opening, string halfLash, string closedLash,
                Color upperSkin, Color lowerSkin, Color ink)
            {
                Cover = cover;
                Opening = opening;
                HalfLash = halfLash;
                ClosedLash = closedLash;
                UpperSkin = upperSkin;
                LowerSkin = lowerSkin;
                Ink = ink;
            }
        }

        private static readonly Color KiritoInk = Color.FromRgb(53, 41, 39);
        private static readonly Color AsunaInk = Color.FromRgb(72, 44, 40);
        private static readonly Eye[] Kirito = {
            new Eye(
                "M 161,181 Q 173,150 217,148 Q 275,141 296,173 Q 290,204 274,238 Q 262,255 235,251 Q 193,239 161,190 Z",
                "M 166,184 Q 218,213 286,183 Q 277,247 240,246 Q 195,232 166,184 Z",
                "M 163,178 Q 218,204 289,178 Q 286,186 281,189 Q 213,212 169,191 Z",
                "M 164,180 Q 215,225 287,185 Q 284,192 274,198 Q 211,231 170,190 Z",
                Color.FromRgb(238,199,166), Color.FromRgb(238,200,170), KiritoInk),
            new Eye(
                "M 390,214 Q 396,188 417,185 Q 438,181 457,197 L 450,215 Q 439,253 425,270 Q 411,282 397,266 Q 385,248 390,214 Z",
                "M 394,216 Q 415,235 451,205 Q 437,261 418,271 Q 397,273 394,216 Z",
                "M 392,210 Q 414,229 455,199 Q 450,209 442,214 Q 413,237 395,220 Z",
                "M 392,212 Q 417,247 452,206 Q 449,216 441,225 Q 416,251 396,223 Z",
                Color.FromRgb(236,194,159), Color.FromRgb(239,200,169), KiritoInk)
        };

        private static readonly Eye[] Asuna = {
            new Eye(
                "M 305,214 Q 315,183 347,179 Q 385,169 422,190 Q 443,195 450,212 L 439,229 Q 431,275 377,286 Q 339,293 329,265 Q 318,250 315,228 Z",
                "M 312,216 Q 368,241 440,214 Q 428,268 378,281 Q 330,290 312,216 Z",
                "M 308,215 Q 370,234 446,207 L 438,220 Q 366,244 315,222 Z",
                "M 308,217 Q 367,258 446,207 Q 441,218 432,224 Q 368,261 318,227 Z",
                Color.FromRgb(241,209,189), Color.FromRgb(241,204,185), AsunaInk),
            new Eye(
                "M 147,263 Q 150,239 168,232 Q 197,219 217,255 L 220,276 Q 219,318 207,330 Q 191,344 174,322 Q 155,299 147,277 Z",
                "M 149,265 Q 177,283 214,258 Q 219,312 200,329 Q 173,335 149,265 Z",
                "M 148,258 Q 178,277 214,254 Q 211,264 206,267 Q 174,285 150,271 Z",
                "M 148,259 Q 177,302 215,260 Q 211,271 204,278 Q 177,304 151,273 Z",
                Color.FromRgb(239,203,181), Color.FromRgb(241,203,182), AsunaInk)
        };

        internal static ImageSource DrawFrame(BitmapSource open, bool kirito, bool closed)
        {
            var group = new DrawingGroup();
            double x = kirito ? 245 : 248;
            double y = kirito ? 73 : 86;
            using (DrawingContext dc = group.Open())
            {
                dc.DrawImage(open, new Rect(0, 0, open.PixelWidth, open.PixelHeight));
                dc.PushTransform(new MatrixTransform(0.25, 0, 0, 0.25, x, y));
                var portrait = new Rect(-4*x, -4*y, 4*open.PixelWidth, 4*open.PixelHeight);
                foreach (Eye eye in kirito ? Kirito : Asuna)
                {
                    var skin = new LinearGradientBrush(eye.UpperSkin, eye.LowerSkin, 90);
                    dc.DrawGeometry(skin, null, Geometry.Parse(eye.Cover));
                    if (!closed)
                    {
                        dc.PushClip(Geometry.Parse(eye.Opening));
                        dc.DrawImage(open, portrait);
                        dc.Pop();
                    }
                    dc.DrawGeometry(new SolidColorBrush(eye.Ink), null,
                        Geometry.Parse(closed ? eye.ClosedLash : eye.HalfLash));
                }
                dc.Pop();
            }
            // A fixed frame also preserves the original transparent margins at every size.
            group.ClipGeometry = new RectangleGeometry(new Rect(0, 0, open.PixelWidth, open.PixelHeight));
            var frame = new DrawingImage(group);
            frame.Freeze();
            return frame;
        }
    }
}
