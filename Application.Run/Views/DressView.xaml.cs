using Application.Run.ViewModels;
using Prism.Services.Dialogs;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Run.Views
{
    public partial class DressView : UserControl
    {
        public DressView()
        {
            InitializeComponent();
        }

        private bool _isHolding = false;
        private Button _currentButton;

        private void SetButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var button = sender as Button;
            if (button == null) return;

            e.Handled = true;

            _isHolding = true;
            _currentButton = button;

            button.CaptureMouse();
            button.LostMouseCapture += SetButton_LostMouseCapture;

            if (DataContext is DressViewModel vm)
            {
                vm.StartHold();
            }
        }

        private void SetButton_LostMouseCapture(object sender, MouseEventArgs e)
        {
            var button = sender as Button;
            if (button == null) return;

            button.LostMouseCapture -= SetButton_LostMouseCapture;

            if (_isHolding)
            {
                _isHolding = false;
                button.ReleaseMouseCapture();

                if (DataContext is DressViewModel vm)
                {
                    vm.EndHold();
                }
            }
        }
    }
}