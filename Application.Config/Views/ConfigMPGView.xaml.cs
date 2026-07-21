using Application.Config.ViewModels;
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

namespace Application.Config.Views
{
    /// <summary>
    /// ConfigMPGView.xaml 的交互逻辑
    /// </summary>
    public partial class ConfigMPGView : UserControl
    {
        public ConfigMPGView()
        {
            InitializeComponent();
            this.IsVisibleChanged += OnIsVisibleChanged;
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            var vm = DataContext as ConfigMPGViewModel;
            if (vm == null) return;
            if ((bool)e.NewValue)
                vm.OnViewVisible();
            else
                vm.OnViewHidden();
        }
    }
}
