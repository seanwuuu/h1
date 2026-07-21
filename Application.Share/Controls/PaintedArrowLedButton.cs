using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Application.Share.Controls
{
    public enum ArrowDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    public class PaintedArrowLedButton : Button
    {
        static PaintedArrowLedButton()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(typeof(PaintedArrowLedButton)));
        }

        public PaintedArrowLedButton()
        {
            Width = 60;
            Height = 70;

            // 鼠标悬停事件
            MouseEnter += (s, e) => { _isMouseOver = true; InvalidateVisual(); };
            MouseLeave += (s, e) => { _isMouseOver = false; InvalidateVisual(); };

            // 监听 IsPressed 变化，强制重绘（核心修复）
            DependencyPropertyDescriptor.FromProperty(IsPressedProperty, typeof(Button))
                .AddValueChanged(this, (s, e) => InvalidateVisual());

            Cursor = Cursors.Hand;

            // 默认值
            SetCurrentValue(BackgroundColorProperty, Color.FromRgb(85, 85, 127));
            SetCurrentValue(BorderColorProperty, Color.FromRgb(60, 60, 100));
            SetCurrentValue(ArrowColorProperty, Colors.White);
            SetCurrentValue(PressedArrowColorProperty, Color.FromRgb(0, 255, 128));
            SetCurrentValue(BorderRadiusProperty, 10.0);

            SetCurrentValue(LedEnabledProperty, true);
            SetCurrentValue(LedStateProperty, false);
            SetCurrentValue(LedOnColorProperty, Color.FromRgb(0, 255, 0));
            SetCurrentValue(LedOffColorProperty, Color.FromRgb(128, 128, 128));
            SetCurrentValue(LedSizeProperty, 8.0);
            SetCurrentValue(LedPositionXProperty, 10.0);
            SetCurrentValue(LedPositionYProperty, 10.0);
            SetCurrentValue(ArrowDirectionProperty, ArrowDirection.Down);
            SetCurrentValue(GlowEffectEnabledProperty, true);
            SetCurrentValue(GradientBackgroundEnabledProperty, true);
        }

        // ========== 依赖属性 ==========

        public static readonly DependencyProperty BackgroundColorProperty =
            DependencyProperty.Register(nameof(BackgroundColor), typeof(Color), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(Colors.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color BackgroundColor
        {
            get => (Color)GetValue(BackgroundColorProperty);
            set => SetValue(BackgroundColorProperty, value);
        }

        public static readonly DependencyProperty BorderColorProperty =
            DependencyProperty.Register(nameof(BorderColor), typeof(Color), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(Colors.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color BorderColor
        {
            get => (Color)GetValue(BorderColorProperty);
            set => SetValue(BorderColorProperty, value);
        }

        public static readonly DependencyProperty ArrowColorProperty =
            DependencyProperty.Register(nameof(ArrowColor), typeof(Color), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color ArrowColor
        {
            get => (Color)GetValue(ArrowColorProperty);
            set => SetValue(ArrowColorProperty, value);
        }

        public static readonly DependencyProperty PressedArrowColorProperty =
            DependencyProperty.Register(nameof(PressedArrowColor), typeof(Color), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(Color.FromRgb(0, 255, 128), FrameworkPropertyMetadataOptions.AffectsRender));

        public Color PressedArrowColor
        {
            get => (Color)GetValue(PressedArrowColorProperty);
            set => SetValue(PressedArrowColorProperty, value);
        }

        public static readonly DependencyProperty BorderRadiusProperty =
            DependencyProperty.Register(nameof(BorderRadius), typeof(double), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double BorderRadius
        {
            get => (double)GetValue(BorderRadiusProperty);
            set => SetValue(BorderRadiusProperty, value);
        }

        public static readonly DependencyProperty ArrowScaleProperty =
            DependencyProperty.Register(nameof(ArrowScale), typeof(double), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(0.4, FrameworkPropertyMetadataOptions.AffectsRender));

        public double ArrowScale
        {
            get => (double)GetValue(ArrowScaleProperty);
            set => SetValue(ArrowScaleProperty, value);
        }

        public static readonly DependencyProperty LedEnabledProperty =
            DependencyProperty.Register(nameof(LedEnabled), typeof(bool), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public bool LedEnabled
        {
            get => (bool)GetValue(LedEnabledProperty);
            set => SetValue(LedEnabledProperty, value);
        }

        public static readonly DependencyProperty LedStateProperty =
            DependencyProperty.Register(nameof(LedState), typeof(bool), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnLedStateChanged));

        public bool LedState
        {
            get => (bool)GetValue(LedStateProperty);
            set => SetValue(LedStateProperty, value);
        }

        private static void OnLedStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            // 可在此触发事件
        }

        public static readonly DependencyProperty LedOnColorProperty =
            DependencyProperty.Register(nameof(LedOnColor), typeof(Color), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(Color.FromRgb(0, 255, 0), FrameworkPropertyMetadataOptions.AffectsRender));

        public Color LedOnColor
        {
            get => (Color)GetValue(LedOnColorProperty);
            set => SetValue(LedOnColorProperty, value);
        }

        public static readonly DependencyProperty LedOffColorProperty =
            DependencyProperty.Register(nameof(LedOffColor), typeof(Color), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(Color.FromRgb(128, 128, 128), FrameworkPropertyMetadataOptions.AffectsRender));

        public Color LedOffColor
        {
            get => (Color)GetValue(LedOffColorProperty);
            set => SetValue(LedOffColorProperty, value);
        }

        public static readonly DependencyProperty LedSizeProperty =
            DependencyProperty.Register(nameof(LedSize), typeof(double), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double LedSize
        {
            get => (double)GetValue(LedSizeProperty);
            set => SetValue(LedSizeProperty, value);
        }

        public static readonly DependencyProperty LedPositionXProperty =
            DependencyProperty.Register(nameof(LedPositionX), typeof(double), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double LedPositionX
        {
            get => (double)GetValue(LedPositionXProperty);
            set => SetValue(LedPositionXProperty, value);
        }

        public static readonly DependencyProperty LedPositionYProperty =
            DependencyProperty.Register(nameof(LedPositionY), typeof(double), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double LedPositionY
        {
            get => (double)GetValue(LedPositionYProperty);
            set => SetValue(LedPositionYProperty, value);
        }

        public static readonly DependencyProperty ArrowDirectionProperty =
            DependencyProperty.Register(nameof(ArrowDirection), typeof(ArrowDirection), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(ArrowDirection.Down, FrameworkPropertyMetadataOptions.AffectsRender));

        public ArrowDirection ArrowDirection
        {
            get => (ArrowDirection)GetValue(ArrowDirectionProperty);
            set => SetValue(ArrowDirectionProperty, value);
        }

        public static readonly DependencyProperty GlowEffectEnabledProperty =
            DependencyProperty.Register(nameof(GlowEffectEnabled), typeof(bool), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public bool GlowEffectEnabled
        {
            get => (bool)GetValue(GlowEffectEnabledProperty);
            set => SetValue(GlowEffectEnabledProperty, value);
        }

        public static readonly DependencyProperty GradientBackgroundEnabledProperty =
            DependencyProperty.Register(nameof(GradientBackgroundEnabled), typeof(bool), typeof(PaintedArrowLedButton),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public bool GradientBackgroundEnabled
        {
            get => (bool)GetValue(GradientBackgroundEnabledProperty);
            set => SetValue(GradientBackgroundEnabledProperty, value);
        }

        private bool _isMouseOver;

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double borderWidth = 2;
            Rect outerRect = new Rect(borderWidth / 2, borderWidth / 2,
                                      ActualWidth - borderWidth, ActualHeight - borderWidth);

            if (GlowEffectEnabled && _isMouseOver && !IsPressed)
                DrawGlowEffect(dc, outerRect);

            DrawBackground(dc, outerRect);
            DrawBorder(dc, outerRect);

            if (LedEnabled)
                DrawLed(dc);

            DrawArrow(dc);
        }

        private void DrawGlowEffect(DrawingContext dc, Rect rect)
        {
            double radius = BorderRadius + 5;
            var glowRect = new Rect(rect.X - 5, rect.Y - 5, rect.Width + 10, rect.Height + 10);
            var gradient = new RadialGradientBrush(Colors.Transparent, Colors.Transparent)
            {
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(60, 100, 100, 180), 0.0),
                    new GradientStop(Color.FromArgb(30, 85, 85, 150), 0.7),
                    new GradientStop(Colors.Transparent, 1.0)
                },
                Center = new Point(0.5, 0.5),
                RadiusX = 0.8,
                RadiusY = 0.8
            };
            dc.DrawRoundedRectangle(gradient, null, glowRect, radius, radius);
        }

        private void DrawBackground(DrawingContext dc, Rect rect)
        {
            Brush backgroundBrush;
            if (GradientBackgroundEnabled)
            {
                Color start, mid, end;
                if (IsPressed)
                {
                    start = Color.FromRgb(75, 75, 115);
                    mid = Color.FromRgb(70, 70, 110);
                    end = Color.FromRgb(65, 65, 105);
                }
                else if (_isMouseOver)
                {
                    start = Color.FromRgb(105, 105, 152);
                    mid = Color.FromRgb(100, 100, 147);
                    end = Color.FromRgb(95, 95, 142);
                }
                else
                {
                    start = Color.FromRgb(90, 90, 132);
                    mid = Color.FromRgb(85, 85, 127);
                    end = Color.FromRgb(80, 80, 122);
                }
                var gradient = new LinearGradientBrush(start, end, 90);
                gradient.GradientStops = new GradientStopCollection
                {
                    new GradientStop(start, 0.0),
                    new GradientStop(mid, 0.5),
                    new GradientStop(end, 1.0)
                };
                backgroundBrush = gradient;
            }
            else
            {
                Color bgColor;
                if (IsPressed) bgColor = Color.FromRgb(70, 70, 110);
                else if (_isMouseOver) bgColor = Color.FromRgb(100, 100, 147);
                else bgColor = BackgroundColor;
                backgroundBrush = new SolidColorBrush(bgColor);
            }

            dc.DrawRoundedRectangle(backgroundBrush, null, rect, BorderRadius, BorderRadius);
        }

        private void DrawBorder(DrawingContext dc, Rect rect)
        {
            Color borderColor;
            double thickness = 2;
            if (_isMouseOver && !IsPressed)
                borderColor = Color.FromRgb(120, 120, 180);
            else
                borderColor = BorderColor;

            var pen = new Pen(new SolidColorBrush(borderColor), thickness);
            pen.DashStyle = DashStyles.Solid;
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;

            dc.DrawRoundedRectangle(null, pen, rect, BorderRadius, BorderRadius);
        }

        private void DrawLed(DrawingContext dc)
        {
            Color ledColor = LedState ? LedOnColor : LedOffColor;
            double radius = LedSize / 2;
            double x = LedPositionX;
            double y = LedPositionY;

            x = Math.Max(radius + 2, Math.Min(x, ActualWidth - radius - 2));
            y = Math.Max(radius + 2, Math.Min(y, ActualHeight - radius - 2));

            if (LedState)
            {
                var glowBrush = new RadialGradientBrush()
                {
                    Center = new Point(0.5, 0.5),
                    GradientOrigin = new Point(0.5, 0.5),
                    RadiusX = 1.0,
                    RadiusY = 1.0
                };
                glowBrush.GradientStops.Add(new GradientStop(ledColor, 0.0));
                glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, ledColor.R, ledColor.G, ledColor.B), 1.0));
                dc.DrawEllipse(glowBrush, null, new Point(x, y), radius * 1.2, radius * 1.2);
            }

            var radialGradient = new RadialGradientBrush()
            {
                Center = new Point(0.3, 0.3),
                GradientOrigin = new Point(0.3, 0.3),
                RadiusX = 0.8,
                RadiusY = 0.8,
                MappingMode = BrushMappingMode.RelativeToBoundingBox
            };
            radialGradient.GradientStops.Add(new GradientStop(Colors.White, 0.0));
            radialGradient.GradientStops.Add(new GradientStop(ledColor, 0.6));
            radialGradient.GradientStops.Add(new GradientStop(ledColor, 1.0));
            dc.DrawEllipse(radialGradient, null, new Point(x, y), radius, radius);

            double highlightRadius = radius * 0.3;
            double highlightX = x - radius * 0.25;
            double highlightY = y - radius * 0.25;
            var highlightBrush = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255));
            dc.DrawEllipse(highlightBrush, null, new Point(highlightX, highlightY), highlightRadius, highlightRadius);
        }

        private void DrawArrow(DrawingContext dc)
        {
            double arrowSize = Math.Min(ActualWidth, ActualHeight) * ArrowScale;
            double centerX = ActualWidth / 2;
            double centerY = ActualHeight / 2;

            PathGeometry geometry = CreateArrowGeometry(centerX, centerY, arrowSize, ArrowDirection);

            Color arrowColor;
            if (IsPressed)
                arrowColor = PressedArrowColor;
            else if (_isMouseOver)
                arrowColor = Color.FromRgb(240, 240, 255);
            else
                arrowColor = ArrowColor;

            var brush = new SolidColorBrush(arrowColor);
            dc.DrawGeometry(brush, new Pen(brush, 1), geometry);

            if (!IsPressed)
            {
                PathGeometry highlightGeo = CreateArrowGeometry(centerX, centerY, arrowSize * 0.7, ArrowDirection);
                var highlightBrush = new LinearGradientBrush(Colors.White, Color.FromArgb(80, 255, 255, 255), 90);
                highlightBrush.GradientStops = new GradientStopCollection
                {
                    new GradientStop(Colors.White, 0.0),
                    new GradientStop(Color.FromArgb(40, 255, 255, 255), 1.0)
                };
                dc.DrawGeometry(highlightBrush, null, highlightGeo);
            }
        }

        private PathGeometry CreateArrowGeometry(double centerX, double centerY, double size, ArrowDirection direction)
        {
            double rectHeight = size * 0.6;
            double rectWidth = size * 0.3;
            double triBase = size * 0.8;

            var points = new PointCollection
            {
                new Point(centerX - rectWidth / 2, centerY - size / 2),
                new Point(centerX + rectWidth / 2, centerY - size / 2),
                new Point(centerX + rectWidth / 2, centerY - size / 2 + rectHeight),
                new Point(centerX + triBase / 2, centerY - size / 2 + rectHeight),
                new Point(centerX, centerY + size / 2),
                new Point(centerX - triBase / 2, centerY - size / 2 + rectHeight),
                new Point(centerX - rectWidth / 2, centerY - size / 2 + rectHeight),
                new Point(centerX - rectWidth / 2, centerY - size / 2)
            };

            TransformGroup transform = new TransformGroup();
            transform.Children.Add(new TranslateTransform(-centerX, -centerY));
            switch (direction)
            {
                case ArrowDirection.Up:
                    transform.Children.Add(new RotateTransform(180));
                    break;
                case ArrowDirection.Left:
                    transform.Children.Add(new RotateTransform(90));
                    break;
                case ArrowDirection.Right:
                    transform.Children.Add(new RotateTransform(-90));
                    break;
            }
            transform.Children.Add(new TranslateTransform(centerX, centerY));

            var geometry = new PathGeometry();
            var figure = new PathFigure { StartPoint = points[0], IsClosed = true };
            for (int i = 1; i < points.Count; i++)
                figure.Segments.Add(new LineSegment(points[i], true));
            geometry.Figures.Add(figure);
            geometry.Transform = transform;
            return geometry;
        }
    }
}