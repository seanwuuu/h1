using Application.Main.ViewModels;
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
    /// MachineMotionMPGView.xaml 的交互逻辑
    /// </summary>
    public partial class MachineMotionMPGView : UserControl
    {
        public MachineMotionMPGView()
        {
            InitializeComponent();
            this.IsVisibleChanged += OnIsVisibleChanged;
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            var vm = DataContext as MachineMotionMPGViewModel;
            if (vm == null) return;
            if ((bool)e.NewValue)
                vm.OnViewVisible();
            else
                vm.OnViewHidden();
        }
    }
}
