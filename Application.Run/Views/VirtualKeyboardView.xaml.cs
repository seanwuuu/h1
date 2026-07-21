using Application.Run.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Application.Run.Views
{
    /// <summary>
    /// VirtualKeyboardView.xaml 的交互逻辑
    /// </summary>
    public partial class VirtualKeyboard : UserControl
    {
        public VirtualKeyboardViewModel ViewModel { get; }

        public VirtualKeyboard()
        {
            InitializeComponent();
            ViewModel = new VirtualKeyboardViewModel();
            this.DataContext = ViewModel;
        }
    }

}