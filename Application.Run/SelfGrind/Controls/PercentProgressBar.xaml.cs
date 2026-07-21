using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;


namespace Application.Run.SelfGrind.Controls
{  
   public partial class PercentProgressBar : UserControl
        {
            public static readonly DependencyProperty PercentProperty =
                DependencyProperty.Register(
                    nameof(Percent),
                    typeof(double),
                    typeof(PercentProgressBar),
                    new PropertyMetadata(0d, OnPercentChanged));

            public static readonly DependencyProperty CompleteTextProperty =
                DependencyProperty.Register(
                    nameof(CompleteText),
                    typeof(string),
                    typeof(PercentProgressBar),
                    new PropertyMetadata("Complete!", OnVisualChanged));

            public static readonly DependencyProperty NormalFillProperty =
                DependencyProperty.Register(
                    nameof(NormalFill),
                    typeof(Brush),
                    typeof(PercentProgressBar),
                    new PropertyMetadata(Brushes.SteelBlue, OnVisualChanged));

            public static readonly DependencyProperty CompleteFillProperty =
                DependencyProperty.Register(
                    nameof(CompleteFill),
                    typeof(Brush),
                    typeof(PercentProgressBar),
                    new PropertyMetadata(Brushes.Green, OnVisualChanged));

            public double Percent
            {
                get => (double)GetValue(PercentProperty);
                set => SetValue(PercentProperty, value);
            }

            public string CompleteText
            {
                get => (string)GetValue(CompleteTextProperty);
                set => SetValue(CompleteTextProperty, value);
            }

            public Brush NormalFill
            {
                get => (Brush)GetValue(NormalFillProperty);
                set => SetValue(NormalFillProperty, value);
            }

            public Brush CompleteFill
            {
                get => (Brush)GetValue(CompleteFillProperty);
                set => SetValue(CompleteFillProperty, value);
            }

            public PercentProgressBar()
            {
                InitializeComponent();
                RootGrid.SizeChanged += (_, __) => UpdateFill();
            }

            private static void OnPercentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            {
                ((PercentProgressBar)d).UpdateFill();
            }

            private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            {
                ((PercentProgressBar)d).UpdateFill();
            }

            private void UpdateFill()
            {
                var clamped = Percent < 0 ? 0 : Percent > 100 ? 100 : Percent;
                var isComplete = clamped >= 100d;

                FillBorder.Background = isComplete ? CompleteFill : NormalFill;
                PercentText.FontWeight = isComplete ? FontWeights.Bold : FontWeights.Normal;
                PercentText.Text = isComplete && !string.IsNullOrWhiteSpace(CompleteText)
                    ? CompleteText
                    : $"{clamped:F0}%";
                FillBorder.Width = RootGrid.ActualWidth * clamped / 100d;
            }
        }

 }

