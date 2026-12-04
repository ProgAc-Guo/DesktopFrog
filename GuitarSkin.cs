using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopFrog
{
    internal sealed class GuitarSkin : FrameworkElement
    {
        private static readonly Color ArmLight = Color.FromRgb(192, 215, 117);
        private static readonly Color ArmDark = Color.FromRgb(136, 165, 68);
        private static readonly Brush Hand = new SolidColorBrush(ArmLight);
        private static readonly Pen Finger = new Pen(new SolidColorBrush(ArmDark), 0.8);
        private static readonly Pen HandOutline = new Pen(new SolidColorBrush(Color.FromRgb(80, 101, 35)), 1.3);
        private static readonly Pen ArmEdge = RoundedPen(HandOutline.Brush, 9);
        private static readonly Pen ArmFill = RoundedPen(new SolidColorBrush(ArmDark), 6.5);
        private static readonly DrawingGroup Guitar = CreateGuitar();
        private Rect frogBody;
        private long playingFor;

        public GuitarSkin()
        {
            IsHitTestVisible = false;
            Visibility = Visibility.Collapsed;
        }

        public void SetPose(Rect body, long elapsedMilliseconds)
        {
            if (frogBody == body && playingFor == elapsedMilliseconds)
                return;

            frogBody = body;
            playingFor = elapsedMilliseconds;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            if (frogBody.IsEmpty || frogBody.Width == 0)
                return;

            // The guitar follows the body but keeps its proportions on the squashed landing frames.
            double squash = Math.Min(1, Math.Max(0, (94 - frogBody.Height) / 43));
            double scale = 1 - 0.15 * squash;
            var pose = Matrix.Identity;
            pose.Scale(scale, scale);
            pose.Rotate(20);
            pose.Translate(Math.Max(3, frogBody.Left - 30) + 10 * squash,
                Math.Min(frogBody.Top + frogBody.Height * 0.39, ActualHeight - 66 * scale));

            var toGuitarSpace = pose;
            toGuitarSpace.Invert();
            Point fretShoulder = toGuitarSpace.Transform(BodyPoint(0.27, 0.69));
            Point strumShoulder = toGuitarSpace.Transform(BodyPoint(0.81, 0.64));
            double fret = 2 * Math.PI * playingFor / 460.0;
            double strum = 2 * Math.PI * playingFor / 210.0;
            var fretHand = new Point(58 + 7 * Math.Sin(fret), 3.4 + 1.1 * Math.Sin(2 * fret));
            var strumHand = new Point(106 + 1.7 * Math.Sin(2 * strum), -3 + 8 * Math.Sin(strum));

            drawing.PushTransform(new MatrixTransform(pose));
            drawing.DrawDrawing(Guitar);
            DrawArm(drawing, fretShoulder, fretHand, 4.7, 5.4);
            DrawArm(drawing, strumShoulder, strumHand, 4.6, 5.2);
            drawing.Pop();
        }

        private Point BodyPoint(double x, double y)
        {
            return new Point(frogBody.X + frogBody.Width * x, frogBody.Y + frogBody.Height * y);
        }

        private static void DrawArm(DrawingContext drawing, Point shoulder, Point palm, double radiusX, double radiusY)
        {
            drawing.DrawLine(ArmEdge, shoulder, palm);
            drawing.DrawLine(ArmFill, shoulder, palm);
            drawing.DrawEllipse(Hand, HandOutline, palm, radiusX, radiusY);
            drawing.DrawLine(Finger, new Point(palm.X - 1, palm.Y - 3), new Point(palm.X - 2, palm.Y - 1));
            drawing.DrawLine(Finger, new Point(palm.X + 1.4, palm.Y - 2.8), new Point(palm.X + 0.3, palm.Y - 0.8));
        }

        private static Pen RoundedPen(Brush brush, double width)
        {
            return new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        }

        private static DrawingGroup CreateGuitar()
        {
            var outline = new Pen(Brushes.Maroon, 1.7) { LineJoin = PenLineJoin.Round };
            var bodyPaint = new LinearGradientBrush(Color.FromRgb(255, 124, 86),
                Color.FromRgb(186, 47, 48), 90);
            var cream = new SolidColorBrush(Color.FromRgb(255, 229, 190));
            var fretboard = new SolidColorBrush(Color.FromRgb(110, 63, 48));
            var bridge = new SolidColorBrush(Color.FromRgb(65, 37, 32));
            var fretWire = new Pen(new SolidColorBrush(Color.FromRgb(204, 153, 115)), 0.8);
            var strings = new Pen(new SolidColorBrush(Color.FromArgb(205, 255, 228, 195)), 0.45);
            var tuners = new SolidColorBrush(Color.FromRgb(243, 190, 92));
            var guitar = new DrawingGroup();
            using (DrawingContext drawing = guitar.Open())
            {
                drawing.DrawGeometry(bodyPaint, outline, Geometry.Parse(
                    "M 85,-5 C 89,-9 86,-18 94,-22 C 102,-27 112,-23 117,-15 " +
                    "C 126,-24 144,-17 143,-2 C 143,13 134,22 122,22 " +
                    "C 115,22 111,19 106,21 C 95,28 86,20 87,12 C 87,8 86,6 85,5 Z"));
                drawing.DrawGeometry(cream, null, Geometry.Parse(
                    "M 98,-4 C 105,-11 119,-10 128,-7 L 127,7 C 121,14 106,16 100,10 Q 96,6 98,-4 Z"));
                drawing.DrawGeometry(fretboard, outline, Geometry.Parse("M 22,-3.5 L 98,-4.5 V 4.5 L 22,3.5 Z"));
                for (int x = 29; x <= 92; x += 7)
                    drawing.DrawLine(fretWire, new Point(x, -3.7), new Point(x, 3.7));

                drawing.DrawRoundedRectangle(bridge, null, new Rect(121, -7, 5, 14), 1, 1);
                drawing.DrawRoundedRectangle(bridge, null, new Rect(108, -6.4, 3, 12.8), 0.8, 0.8);
                drawing.DrawRoundedRectangle(cream, outline, new Rect(100, -6.4, 3, 12.8), 0.8, 0.8);

                for (int x = 8; x <= 18; x += 5)
                {
                    drawing.DrawEllipse(tuners, null, new Point(x, -8), 1.9, 1.9);
                    drawing.DrawEllipse(tuners, null, new Point(x, 8), 1.9, 1.9);
                }
                drawing.DrawGeometry(cream, outline, Geometry.Parse("M 3,-7 Q 12,-6 21,-7 L 25,-3.7 V 3.7 L 21,7 Q 12,6 3,7 Z"));
                for (int i = 0; i < 6; i++)
                {
                    double y = i - 2.5;
                    drawing.DrawLine(strings, new Point(20, y * 0.8), new Point(123, y * 1.35));
                }
            }

            guitar.Freeze();
            return guitar;
        }

        public static Rect GetBodyBounds(BitmapSource frame)
        {
            var bitmap = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            int width = bitmap.PixelWidth;
            int height = bitmap.PixelHeight;
            int stride = width * 4;
            var pixels = new byte[stride * height];
            bitmap.CopyPixels(pixels, stride, 0);

            int left = width, top = height, right = 0, bottom = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * stride + x * 4 + 3] < 96)
                        continue;

                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
            }

            return right > left ? new Rect(left, top, right - left, bottom - top) : Rect.Empty;
        }
    }
}
