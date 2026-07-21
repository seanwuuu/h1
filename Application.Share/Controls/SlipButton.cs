using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Input;

namespace Application.Share.Controls
{
    public class SlipButton : ToggleButton
    {
        static SlipButton()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(SlipButton),
                new FrameworkPropertyMetadata(typeof(SlipButton)));
        }

        public SlipButton()
        {
            // 默认尺寸
            Width = 120;
            Height = 50;

            // 鼠标事件
            MouseEnter += (s, e) => { _isMouseOver = true; InvalidateVisual(); };
            MouseLeave += (s, e) => { _isMouseOver = false; InvalidateVisual(); };
            MouseLeftButtonDown += (s, e) => { _isPressed = true; InvalidateVisual(); };
            MouseLeftButtonUp += (s, e) => { _isPressed = false; InvalidateVisual(); };

            // 光标
            Cursor = Cursors.Hand;

            // 默认值
            SetCurrentValue(CheckedBackgroundProperty, Color.FromRgb(52, 199, 89));
            SetCurrentValue(UncheckedBackgroundProperty, Color.FromRgb(224, 224, 224));
            SetCurrentValue(CheckedTextColorProperty, Colors.White);
            SetCurrentValue(UncheckedTextColorProperty, Colors.Black);
            SetCurrentValue(LabelTextProperty, "Vacuum");
            SetCurrentValue(LabelColorProperty, Color.FromRgb(51, 51, 51));
            SetCurrentValue(LabelFontSizeProperty, 16.0);
            SetCurrentValue(LabelFontWeightProperty, FontWeights.Bold);
            SetCurrentValue(SwitchFontSizeProperty, 12.0);
            SetCurrentValue(SwitchFontWeightProperty, FontWeights.Bold);
            SetCurrentValue(SwitchFontFamilyProperty, new FontFamily("Segoe UI"));
            SetCurrentValue(TextVisibleProperty, true);
            SetCurrentValue(OnTextProperty, "ON");
            SetCurrentValue(OffTextProperty, "OFF");
            SetCurrentValue(SliderSizeProperty, 24.0);
            SetCurrentValue(SliderMarginProperty, 4.0);
            SetCurrentValue(LabelMarginBottomProperty, 8.0);
            SetCurrentValue(SwitchAreaTopMarginProperty, 5.0);

            // 订阅状态变化事件
            Checked += (s, e) => StartAnimation();
            Unchecked += (s, e) => StartAnimation();
        }

        // ========== 依赖属性 ==========

        public static readonly DependencyProperty CheckedBackgroundProperty =
            DependencyProperty.Register(nameof(CheckedBackground), typeof(Color), typeof(SlipButton),
                new FrameworkPropertyMetadata(Colors.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color CheckedBackground
        {
            get => (Color)GetValue(CheckedBackgroundProperty);
            set => SetValue(CheckedBackgroundProperty, value);
        }

        public static readonly DependencyProperty UncheckedBackgroundProperty =
            DependencyProperty.Register(nameof(UncheckedBackground), typeof(Color), typeof(SlipButton),
                new FrameworkPropertyMetadata(Colors.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color UncheckedBackground
        {
            get => (Color)GetValue(UncheckedBackgroundProperty);
            set => SetValue(UncheckedBackgroundProperty, value);
        }

        public static readonly DependencyProperty CheckedTextColorProperty =
            DependencyProperty.Register(nameof(CheckedTextColor), typeof(Color), typeof(SlipButton),
                new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color CheckedTextColor
        {
            get => (Color)GetValue(CheckedTextColorProperty);
            set => SetValue(CheckedTextColorProperty, value);
        }

        public static readonly DependencyProperty UncheckedTextColorProperty =
            DependencyProperty.Register(nameof(UncheckedTextColor), typeof(Color), typeof(SlipButton),
                new FrameworkPropertyMetadata(Colors.Black, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color UncheckedTextColor
        {
            get => (Color)GetValue(UncheckedTextColorProperty);
            set => SetValue(UncheckedTextColorProperty, value);
        }

        public static readonly DependencyProperty LabelTextProperty =
            DependencyProperty.Register(nameof(LabelText), typeof(string), typeof(SlipButton),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

        public string LabelText
        {
            get => (string)GetValue(LabelTextProperty);
            set => SetValue(LabelTextProperty, value);
        }

        public static readonly DependencyProperty LabelColorProperty =
            DependencyProperty.Register(nameof(LabelColor), typeof(Color), typeof(SlipButton),
                new FrameworkPropertyMetadata(Colors.Black, FrameworkPropertyMetadataOptions.AffectsRender));

        public Color LabelColor
        {
            get => (Color)GetValue(LabelColorProperty);
            set => SetValue(LabelColorProperty, value);
        }

        public static readonly DependencyProperty LabelFontSizeProperty =
            DependencyProperty.Register(nameof(LabelFontSize), typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double LabelFontSize
        {
            get => (double)GetValue(LabelFontSizeProperty);
            set => SetValue(LabelFontSizeProperty, value);
        }

        public static readonly DependencyProperty LabelFontWeightProperty =
            DependencyProperty.Register(nameof(LabelFontWeight), typeof(FontWeight), typeof(SlipButton),
                new FrameworkPropertyMetadata(FontWeights.Normal, FrameworkPropertyMetadataOptions.AffectsRender));

        public FontWeight LabelFontWeight
        {
            get => (FontWeight)GetValue(LabelFontWeightProperty);
            set => SetValue(LabelFontWeightProperty, value);
        }

        public static readonly DependencyProperty SwitchFontSizeProperty =
            DependencyProperty.Register(nameof(SwitchFontSize), typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double SwitchFontSize
        {
            get => (double)GetValue(SwitchFontSizeProperty);
            set => SetValue(SwitchFontSizeProperty, value);
        }

        public static readonly DependencyProperty SwitchFontWeightProperty =
            DependencyProperty.Register(nameof(SwitchFontWeight), typeof(FontWeight), typeof(SlipButton),
                new FrameworkPropertyMetadata(FontWeights.Bold, FrameworkPropertyMetadataOptions.AffectsRender));

        public FontWeight SwitchFontWeight
        {
            get => (FontWeight)GetValue(SwitchFontWeightProperty);
            set => SetValue(SwitchFontWeightProperty, value);
        }

        public static readonly DependencyProperty SwitchFontFamilyProperty =
            DependencyProperty.Register(nameof(SwitchFontFamily), typeof(FontFamily), typeof(SlipButton),
                new FrameworkPropertyMetadata(new FontFamily("Segoe UI"), FrameworkPropertyMetadataOptions.AffectsRender));

        public FontFamily SwitchFontFamily
        {
            get => (FontFamily)GetValue(SwitchFontFamilyProperty);
            set => SetValue(SwitchFontFamilyProperty, value);
        }

        public static readonly DependencyProperty TextVisibleProperty =
            DependencyProperty.Register(nameof(TextVisible), typeof(bool), typeof(SlipButton),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public bool TextVisible
        {
            get => (bool)GetValue(TextVisibleProperty);
            set => SetValue(TextVisibleProperty, value);
        }

        public static readonly DependencyProperty OnTextProperty =
            DependencyProperty.Register(nameof(OnText), typeof(string), typeof(SlipButton),
                new FrameworkPropertyMetadata("ON", FrameworkPropertyMetadataOptions.AffectsRender));

        public string OnText
        {
            get => (string)GetValue(OnTextProperty);
            set => SetValue(OnTextProperty, value);
        }

        public static readonly DependencyProperty OffTextProperty =
            DependencyProperty.Register(nameof(OffText), typeof(string), typeof(SlipButton),
                new FrameworkPropertyMetadata("OFF", FrameworkPropertyMetadataOptions.AffectsRender));

        public string OffText
        {
            get => (string)GetValue(OffTextProperty);
            set => SetValue(OffTextProperty, value);
        }

        public static readonly DependencyProperty SliderSizeProperty =
            DependencyProperty.Register(nameof(SliderSize), typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, OnSliderSizeChanged));

        public double SliderSize
        {
            get => (double)GetValue(SliderSizeProperty);
            set => SetValue(SliderSizeProperty, value);
        }

        private static void OnSliderSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SlipButton)d).UpdateSliderOffset();
        }

        public static readonly DependencyProperty SliderMarginProperty =
            DependencyProperty.Register(nameof(SliderMargin), typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(4.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, OnSliderMarginChanged));

        public double SliderMargin
        {
            get => (double)GetValue(SliderMarginProperty);
            set => SetValue(SliderMarginProperty, value);
        }

        private static void OnSliderMarginChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SlipButton)d).UpdateSliderOffset();
        }

        public static readonly DependencyProperty LabelMarginBottomProperty =
            DependencyProperty.Register(nameof(LabelMarginBottom), typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double LabelMarginBottom
        {
            get => (double)GetValue(LabelMarginBottomProperty);
            set => SetValue(LabelMarginBottomProperty, value);
        }

        public static readonly DependencyProperty SwitchAreaTopMarginProperty =
            DependencyProperty.Register(nameof(SwitchAreaTopMargin), typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(5.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double SwitchAreaTopMargin
        {
            get => (double)GetValue(SwitchAreaTopMarginProperty);
            set => SetValue(SwitchAreaTopMarginProperty, value);
        }

        // 内部动画使用的偏移量
        private static readonly DependencyProperty SliderOffsetProperty =
            DependencyProperty.Register("SliderOffset", typeof(double), typeof(SlipButton),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, OnSliderOffsetChanged));

        private double SliderOffset
        {
            get => (double)GetValue(SliderOffsetProperty);
            set => SetValue(SliderOffsetProperty, value);
        }

        private static void OnSliderOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((SlipButton)d).InvalidateVisual();
        }

        // 状态变量
        private bool _isMouseOver;
        private bool _isPressed;
        private DoubleAnimation _offsetAnimation;

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateSliderOffset();
        }

        private void UpdateSliderOffset()
        {
            if (ActualWidth == 0) return;
            double trackWidth = ActualWidth - 2 * SliderMargin;
            double sliderSize = SliderSize;
            if (trackWidth <= sliderSize) return;

            double target = (IsChecked == true) ? trackWidth - sliderSize : 0;
            SliderOffset = target;
        }

        private void StartAnimation()
        {
            if (ActualWidth == 0) return;
            double trackWidth = ActualWidth - 2 * SliderMargin;
            double sliderSize = SliderSize;
            if (trackWidth <= sliderSize) return;

            double from = SliderOffset;
            double to = (IsChecked == true) ? trackWidth - sliderSize : 0;

            if (_offsetAnimation != null)
            {
                _offsetAnimation.Completed -= OnAnimationCompleted;
                _offsetAnimation = null;
            }

            _offsetAnimation = new DoubleAnimation(from, to, new Duration(TimeSpan.FromMilliseconds(120)))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            _offsetAnimation.Completed += OnAnimationCompleted;
            BeginAnimation(SliderOffsetProperty, _offsetAnimation);
        }

        private void OnAnimationCompleted(object sender, EventArgs e)
        {
            _offsetAnimation = null;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (ActualWidth == 0 || ActualHeight == 0) return;

            // 计算布局
            double labelHeight = 0;
            if (!string.IsNullOrEmpty(LabelText))
            {
                var labelTypeface = new Typeface(SwitchFontFamily, FontStyles.Normal, LabelFontWeight, FontStretches.Normal);
                var labelFt = new FormattedText(LabelText, System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, labelTypeface, LabelFontSize, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                labelHeight = labelFt.Height + LabelMarginBottom;
            }

            double switchAreaTop = SwitchAreaTopMargin;
            double switchAreaHeight = ActualHeight - switchAreaTop - labelHeight;
            if (switchAreaHeight < SliderSize) switchAreaHeight = SliderSize;

            double trackTop = switchAreaTop + (switchAreaHeight - SliderSize) / 2;
            double trackLeft = SliderMargin;
            double trackWidth = ActualWidth - 2 * SliderMargin;
            double trackHeight = SliderSize;

            // 绘制轨道背景
            Brush trackBrush = new SolidColorBrush(UncheckedBackground);
            if (IsChecked == true && IsEnabled)
                trackBrush = new SolidColorBrush(CheckedBackground);
            else if (_isMouseOver && IsChecked != true)
                trackBrush = new SolidColorBrush(Lighten(UncheckedBackground, 0.1));

            dc.DrawRoundedRectangle(trackBrush, null, new Rect(trackLeft, trackTop, trackWidth, trackHeight), trackHeight / 2, trackHeight / 2);

            // 绘制滑块
            double sliderLeft = trackLeft + SliderOffset;
            var sliderBrush = new SolidColorBrush(Colors.White);
            if (_isPressed)
                sliderBrush = new SolidColorBrush(Color.FromRgb(220, 220, 220));
            else if (_isMouseOver)
                sliderBrush = new SolidColorBrush(Color.FromRgb(250, 250, 250));

            // 简单阴影：先绘制一个半透明的黑色圆形作为阴影，再绘制滑块
            var shadowBrush = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0));
            dc.DrawEllipse(shadowBrush, null, new Point(sliderLeft + SliderSize / 2 + 1, trackTop + SliderSize / 2 + 1), SliderSize / 2, SliderSize / 2);
            dc.DrawEllipse(sliderBrush, new Pen(Brushes.Gray, 0.5), new Point(sliderLeft + SliderSize / 2, trackTop + SliderSize / 2), SliderSize / 2, SliderSize / 2);

            // 绘制开关文字
            if (TextVisible)
            {
                var textTypeface = new Typeface(SwitchFontFamily, FontStyles.Normal, SwitchFontWeight, FontStretches.Normal);
                string text = (IsChecked == true) ? OnText : OffText;
                var ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, textTypeface, SwitchFontSize, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                ft.MaxTextWidth = trackWidth;
                ft.MaxTextHeight = trackHeight;

                // 文字颜色根据状态变化
                var textColor = (IsChecked == true) ? CheckedTextColor : UncheckedTextColor;
                ft.SetForegroundBrush(new SolidColorBrush(textColor));

                double textX = trackLeft + (trackWidth - ft.Width) / 2;
                double textY = trackTop + (trackHeight - ft.Height) / 2;
                dc.DrawText(ft, new Point(textX, textY));
            }

            // 绘制下方标签文字
            if (!string.IsNullOrEmpty(LabelText))
            {
                var labelTypeface = new Typeface(SwitchFontFamily, FontStyles.Normal, LabelFontWeight, FontStretches.Normal);
                var labelFt = new FormattedText(LabelText, System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, labelTypeface, LabelFontSize, new SolidColorBrush(LabelColor), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                double labelX = (ActualWidth - labelFt.Width) / 2;
                double labelY = ActualHeight - labelFt.Height - LabelMarginBottom / 2;
                dc.DrawText(labelFt, new Point(labelX, labelY));
            }
        }

        private static Color Lighten(Color color, double amount)
        {
            return Color.FromArgb(color.A,
                (byte)Math.Min(255, color.R + (255 - color.R) * amount),
                (byte)Math.Min(255, color.G + (255 - color.G) * amount),
                (byte)Math.Min(255, color.B + (255 - color.B) * amount));
        }
    }
}
