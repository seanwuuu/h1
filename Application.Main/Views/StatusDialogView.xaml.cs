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

namespace Application.Main.Views
{
    /// <summary>
    /// StatusDialogView.xaml 的交互逻辑
    /// </summary>
    public partial class StatusDialogView : UserControl
    {
        public StatusDialogView()
        {
            InitializeComponent();
            InitializeComponent();
            this.Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // 获取父级窗口
            var window = Window.GetWindow(this);
            if (window != null)
            {
                window.WindowStyle = WindowStyle.None;

                window.Background = System.Windows.Media.Brushes.Transparent;
                window.ResizeMode = ResizeMode.NoResize;

                // 确保窗口居中
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
        }
    }
}
