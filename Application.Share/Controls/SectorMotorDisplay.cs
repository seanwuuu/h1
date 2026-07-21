using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Application.Share.Controls
{
    public class SectorMotorDisplay : FrameworkElement
    {
        static SectorMotorDisplay()
        {
            RpmProperty = DependencyProperty.Register(
                nameof(Rpm), typeof(int), typeof(SectorMotorDisplay),
                new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender, OnRpmChanged));

            LoadProperty = DependencyProperty.Register(
                nameof(Load), typeof(double), typeof(SectorMotorDisplay),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

            MaxRpmProperty = DependencyProperty.Register(
                nameof(MaxRpm), typeof(int), typeof(SectorMotorDisplay),
                new FrameworkPropertyMetadata(240, FrameworkPropertyMetadataOptions.AffectsRender));

            RedRpmProperty = DependencyProperty.Register(
                nameof(RedRpm), typeof(int), typeof(SectorMotorDisplay),
                new FrameworkPropertyMetadata(210, FrameworkPropertyMetadataOptions.AffectsRender, OnRedRpmChanged));

            SegmentsProperty = DependencyProperty.Register(
                nameof(Segments), typeof(int), typeof(SectorMotorDisplay),
                new FrameworkPropertyMetadata(8, FrameworkPropertyMetadataOptions.AffectsRender));

            NeedleAngleProperty = DependencyProperty.Register(
                nameof(NeedleAngle), typeof(double), typeof(SectorMotorDisplay),
                new FrameworkPropertyMetadata(210.0, FrameworkPropertyMetadataOptions.AffectsRender, OnNeedleAngleChanged));
        }

        public int Rpm
        {
            get => (int)GetValue(RpmProperty);
            set => SetValue(RpmProperty, value);
        }

        public double Load
        {
            get => (double)GetValue(LoadProperty);
            set => SetValue(LoadProperty, Math.Max(0, Math.Min(100, Math.Abs(value))));
        }

        public int MaxRpm
        {
            get => (int)GetValue(MaxRpmProperty);
            set => SetValue(MaxRpmProperty, value);
        }

        public int RedRpm
        {
            get => (int)GetValue(RedRpmProperty);
            set => SetValue(RedRpmProperty, Math.Max(0, Math.Min(value, MaxRpm)));
        }

        public int Segments
        {
            get => (int)GetValue(SegmentsProperty);
            set => SetValue(SegmentsProperty, value);
        }

        public double NeedleAngle
        {
            get => (double)GetValue(NeedleAngleProperty);
            set => SetValue(NeedleAngleProperty, value);
        }

        private static void OnRpmChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (SectorMotorDisplay)d;
            int newRpm = Math.Abs((int)e.NewValue);
            double targetAngle = StartAngle + (Math.Abs(AngleSpan) * newRpm / control.MaxRpm);

            var animation = new DoubleAnimation(control.NeedleAngle, targetAngle, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            control.BeginAnimation(NeedleAngleProperty, animation);
        }

        private static void OnRedRpmChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SectorMotorDisplay)d).InvalidateVisual();
        }

        private static void OnNeedleAngleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SectorMotorDisplay)d).InvalidateVisual();
        }

        // 几何常量（弧线范围：从210°到-30°，顺时针240°）
        private const double StartAngle = 210.0;   // 8点钟方向（弧线起点）
        private const double EndAngle = -30.0;     // 4点钟方向（弧线终点）
        private const double AngleSpan = EndAngle-StartAngle; // 240 度（顺时针）

        private Point center;
        private double radius;

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            if (ActualWidth == 0 || ActualHeight == 0) return;

            double padding = 10;
            double borderPadding = 5;
            double sectorHeight = ActualHeight * 0.9;
            double bottomHeight = ActualHeight * 0.1;

            var borderRect = new Rect(padding, padding, ActualWidth - 2 * padding, sectorHeight + bottomHeight * 0.01 - 10 * borderPadding);
            var sectorRect = new Rect(padding + borderPadding, padding + borderPadding,
                                      ActualWidth - 2 * (padding + borderPadding),
                                      sectorHeight - 2 * borderPadding);

            center = new Point(sectorRect.Left + sectorRect.Width / 2, sectorRect.Top + sectorRect.Height / 2);
            radius = Math.Min(sectorRect.Width, sectorRect.Height) * 0.45;

            var leftPoint = CalculatePointOnCircle(radius * 1.05, StartAngle);
            var rightPoint = CalculatePointOnCircle(radius * 1.05, EndAngle);

            double bottomWidth = rightPoint.X - leftPoint.X;
            double bottomLeftX = leftPoint.X;
            double bottomRectHeight = bottomHeight + radius * 0.02;
            double bottomY = borderRect.Bottom - bottomRectHeight - 10;

            if (bottomY + bottomRectHeight > borderRect.Bottom)
                bottomY = borderRect.Bottom - bottomRectHeight;

            double statusWidthRatio = 1.0 / 3.0;
            double batteryWidthRatio = 2.0 / 3.0;

            var statusRect = new Rect(bottomLeftX, bottomY, bottomWidth * statusWidthRatio, bottomRectHeight);
            var loadRect = new Rect(bottomLeftX + bottomWidth * statusWidthRatio, bottomY, bottomWidth * batteryWidthRatio, bottomRectHeight);

            DrawFillBorder(dc, borderRect);
            DrawArc(dc);
            DrawNeedle(dc);
            DrawScale(dc);
            DrawRpmValue(dc);
            DrawStatus(dc, statusRect);
            DrawLoad(dc, loadRect);
            DrawBorder(dc, borderRect);
        }

        private Point CalculatePointOnCircle(double r, double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            return new Point(center.X + r * Math.Cos(rad), center.Y - r * Math.Sin(rad));
        }

        private void DrawArc(DrawingContext dc)
        {
            if (Segments <= 0) return;

            double angleGreen = AngleSpan * RedRpm / MaxRpm;
            double angleRed = AngleSpan - angleGreen;

            if (RedRpm > 0)
            {
                var geometry = CreateArcGeometry(StartAngle, angleGreen);
                var pen = new Pen(new SolidColorBrush(Color.FromRgb(80, 200, 80)), 12);
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                dc.DrawGeometry(null, pen, geometry);
            }

            if (RedRpm < MaxRpm)
            {
                var geometry = CreateArcGeometry(StartAngle + angleGreen, angleRed);
                var pen = new Pen(new SolidColorBrush(Color.FromRgb(255, 80, 80)), 12);
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                dc.DrawGeometry(null, pen, geometry);
            }
        }

        private Geometry CreateArcGeometry(double startAngle, double sweepAngle)
        {
            double outerRadius = radius * 0.95;
            var rect = new Rect(center.X - outerRadius, center.Y - outerRadius, outerRadius * 2, outerRadius * 2);
            var startPoint = CalculatePointOnCircle(outerRadius, startAngle);
            var endPoint = CalculatePointOnCircle(outerRadius, startAngle + sweepAngle);

            var geometry = new PathGeometry();
            var figure = new PathFigure { StartPoint = startPoint, IsClosed = false };
            var arc = new ArcSegment(endPoint, new Size(outerRadius, outerRadius), 0,
                                     Math.Abs(sweepAngle) > 180,
                                     sweepAngle < 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
                                     true);
            figure.Segments.Add(arc);
            geometry.Figures.Add(figure);
            return geometry;
        }

        private void DrawNeedle(DrawingContext dc)
        {
            var transform = new TranslateTransform(center.X, center.Y);
            dc.PushTransform(transform);
            // 固定偏移：使指针初始指向8点钟方向（150°）
            dc.PushTransform(new RotateTransform(150));
            // 动态旋转：基于 RPM 的角度变化（从0°到-240°）
            dc.PushTransform(new RotateTransform(NeedleAngle - StartAngle));

            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(0, 0), true, true);
                ctx.LineTo(new Point(-8, -10), true, true);
                ctx.LineTo(new Point(radius * 0.85, 0), true, true);
                ctx.LineTo(new Point(-8, 10), true, true);
            }

            var gradient = new LinearGradientBrush(Colors.White, Colors.LightGray, 0);
            gradient.StartPoint = new Point(0, 0);
            gradient.EndPoint = new Point(1, 0);
            dc.DrawGeometry(gradient, new Pen(Brushes.Black, 1), geometry);

            dc.DrawEllipse(Brushes.White, new Pen(Brushes.Black, 2), new Point(0, 0), 12, 12);
            dc.DrawEllipse(null, new Pen(Brushes.White, 2), new Point(0, 0), 8, 8);

            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private void DrawScale(DrawingContext dc)
        {
            for (int i = 0; i <= Segments; i++)
            {
                double angle = StartAngle + (AngleSpan * i / Segments);
                double rad = angle * Math.PI / 180.0;
                double inner = radius * 0.8;
                double outer = radius * 0.85;

                var innerPt = new Point(center.X + inner * Math.Cos(rad), center.Y - inner * Math.Sin(rad));
                var outerPt = new Point(center.X + outer * Math.Cos(rad), center.Y - outer * Math.Sin(rad));
                dc.DrawLine(new Pen(Brushes.LightGray, 2), innerPt, outerPt);

                int value = MaxRpm * i / Segments;
                double textRad = radius * 0.7;
                var textPt = new Point(center.X + textRad * Math.Cos(rad), center.Y - textRad * Math.Sin(rad));

                var typeface = new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
                var ft = new FormattedText(value.ToString(),
                                           System.Globalization.CultureInfo.CurrentCulture,
                                           FlowDirection.LeftToRight,
                                           typeface,
                                           Math.Max(12, radius * 0.1),
                                           Brushes.LightGray,
                                           VisualTreeHelper.GetDpi(this).PixelsPerDip);
                ft.TextAlignment = TextAlignment.Center;
                ft.MaxTextWidth = ft.Width + 8;
                ft.MaxTextHeight = ft.Height + 4;

                if (angle > 90 && angle < 270)
                    ft.TextAlignment = TextAlignment.Right;
                else
                    ft.TextAlignment = TextAlignment.Left;

                dc.DrawText(ft, new Point(textPt.X - ft.Width / 2, textPt.Y - ft.Height / 2));
            }
        }

        private void DrawRpmValue(DrawingContext dc)
        {
            double textY = center.Y + radius * 0.4;
            var valueFt = new FormattedText(Rpm.ToString(),
                                            System.Globalization.CultureInfo.CurrentCulture,
                                            FlowDirection.LeftToRight,
                                            new Typeface(new FontFamily("Arial Black"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                                            Math.Min(20, radius * 0.2),
                                            new SolidColorBrush(Color.FromRgb(0, 220, 255)),
                                            VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var unitFt = new FormattedText("RPM",
                                           System.Globalization.CultureInfo.CurrentCulture,
                                           FlowDirection.LeftToRight,
                                           new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                                           Math.Min(12, radius * 0.1),
                                           new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                                           VisualTreeHelper.GetDpi(this).PixelsPerDip);

            double totalWidth = valueFt.Width + unitFt.Width + 10;
            double startX = center.X - totalWidth / 2;
            dc.DrawText(valueFt, new Point(startX, textY - valueFt.Height / 2));
            dc.DrawText(unitFt, new Point(startX + valueFt.Width + 5, textY - unitFt.Height / 2));
        }

        private void DrawStatus(DrawingContext dc, Rect statusRect)
        {
            var ft = new FormattedText("Load",
                                       System.Globalization.CultureInfo.CurrentCulture,
                                       FlowDirection.LeftToRight,
                                       new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                                       Math.Max(10, statusRect.Height * 0.5),
                                       new SolidColorBrush(Color.FromRgb(80, 200, 80)),
                                       VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var textRect = new Rect(statusRect.X + (statusRect.Width - ft.Width) / 2,
                                    statusRect.Y + (statusRect.Height - ft.Height) / 2,
                                    ft.Width, ft.Height);
            dc.DrawText(ft, textRect.Location);
        }

        private void DrawLoad(DrawingContext dc, Rect loadRect)
        {
            double loadHeight = loadRect.Height * 0.9;
            double loadWidth = loadRect.Width * 0.85;
            var batteryRect = new Rect(loadRect.X + (loadRect.Width - loadWidth) / 2,
                                       loadRect.Y + (loadRect.Height - loadHeight) / 2,
                                       loadWidth, loadHeight);

            dc.DrawRoundedRectangle(Brushes.Black, new Pen(Brushes.LightGray, 3), batteryRect, 8, 8);

            if (Load > 0)
            {
                double fillPadding = 6;
                var fillRect = new Rect(batteryRect.X + fillPadding,
                                        batteryRect.Y + fillPadding,
                                        (batteryRect.Width - 2 * fillPadding) * (Load / 100.0),
                                        batteryRect.Height - 2 * fillPadding);
                Color fillColor;
                if (Load > 70)
                    fillColor = Color.FromRgb(200, 80, 80);
                else if (Load > 50)
                    fillColor = Color.FromRgb(255, 200, 50);
                else
                    fillColor = Color.FromRgb(80, 200, 80);

                Color lighter = Lighten(fillColor, 0.2);
                Color darker = Darken(fillColor, 0.2);
                var grad = new LinearGradientBrush(lighter, darker, 45);
                dc.DrawRoundedRectangle(grad, null, fillRect, 5, 5);
            }

            var ft = new FormattedText($"{(int)Load}%",
                                       System.Globalization.CultureInfo.CurrentCulture,
                                       FlowDirection.LeftToRight,
                                       new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                                       Math.Max(8, batteryRect.Height * 0.3),
                                       Brushes.White,
                                       VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var textRect = new Rect(batteryRect.X + (batteryRect.Width - ft.Width) / 2,
                                    batteryRect.Y + (batteryRect.Height - ft.Height) / 2,
                                    ft.Width, ft.Height);
            dc.DrawText(ft, textRect.Location);
        }

        private void DrawBorder(DrawingContext dc, Rect borderRect)
        {
            var path = CreateBorderPath(borderRect);
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(80, 100, 150)), 3);
            dc.DrawGeometry(null, pen, path);
            pen = new Pen(new SolidColorBrush(Color.FromRgb(120, 150, 200)), 1);
            dc.DrawGeometry(null, pen, path);
        }

        private void DrawFillBorder(DrawingContext dc, Rect borderRect)
        {
            var path = CreateBorderPath(borderRect);
            var grad = new LinearGradientBrush(Color.FromRgb(44, 44, 55), Color.FromRgb(20, 20, 30), 45);
            dc.DrawGeometry(grad, null, path);
        }

        private Geometry CreateBorderPath(Rect borderRect)
        {
            double outerRadius = radius * 1.1;
            var leftPoint = CalculatePointOnCircle(outerRadius, StartAngle);
            var rightPoint = CalculatePointOnCircle(outerRadius, EndAngle);
            double bottomY = borderRect.Bottom;
            var bottomLeft = new Point(leftPoint.X, bottomY);
            var bottomRight = new Point(rightPoint.X, bottomY);

            var fig = new PathFigure { StartPoint = leftPoint, IsClosed = true };
            fig.Segments.Add(new ArcSegment(rightPoint, new Size(outerRadius, outerRadius), 0,
                                            Math.Abs(AngleSpan) > 180,
                                            AngleSpan < 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
                                            true));
            fig.Segments.Add(new LineSegment(bottomRight, true));
            fig.Segments.Add(new LineSegment(bottomLeft, true));

            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        private static Color Lighten(Color color, double amount)
        {
            return Color.FromArgb(color.A,
                (byte)Math.Min(255, color.R + (255 - color.R) * amount),
                (byte)Math.Min(255, color.G + (255 - color.G) * amount),
                (byte)Math.Min(255, color.B + (255 - color.B) * amount));
        }

        private static Color Darken(Color color, double amount)
        {
            return Color.FromArgb(color.A,
                (byte)Math.Max(0, color.R * (1 - amount)),
                (byte)Math.Max(0, color.G * (1 - amount)),
                (byte)Math.Max(0, color.B * (1 - amount)));
        }

        public static readonly DependencyProperty RpmProperty;
        public static readonly DependencyProperty LoadProperty;
        public static readonly DependencyProperty MaxRpmProperty;
        public static readonly DependencyProperty RedRpmProperty;
        public static readonly DependencyProperty SegmentsProperty;
        public static readonly DependencyProperty NeedleAngleProperty;
    }
}