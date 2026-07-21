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

namespace Application.Run.Views
{
    /// <summary>
    /// HoldProgressDialogView.xaml 的交互逻辑
    /// </summary>
    public partial class HoldProgressDialogView : UserControl
    {
        public HoldProgressDialogView()
        {
            InitializeComponent();
            // 在对话框加载完成后注册鼠标松开事件
            this.Loaded += HoldProgressDialogView_Loaded;
        }

        private void HoldProgressDialogView_Loaded(object sender, RoutedEventArgs e)
        {
            // 在对话框加载完成后，注册自身的 PreviewMouseUp 事件
            this.PreviewMouseUp += HoldProgressDialogView_PreviewMouseUp;
        }

        private void HoldProgressDialogView_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            // 移除事件，防止重复触发
            this.PreviewMouseUp -= HoldProgressDialogView_PreviewMouseUp;

            // 获取宿主窗口并关闭
            var window = Window.GetWindow(this);
            window?.Close();
        }
    }
}
