using Application.Share.Models;
using Logger;
using Prism.Events;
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
    /// MachineIOView.xaml 的交互逻辑
    /// </summary>
    public partial class MachineIOView : UserControl
    {
        private readonly IEventAggregator _eventAggregator;
        private bool _isActive = false;
        public MachineIOView(IEventAggregator eventAggregator)
        {
            InitializeComponent();
            _eventAggregator = eventAggregator;

            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
        }

        private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
        {
            if (!_isActive)
            {
                _isActive = true;
                _eventAggregator.GetEvent<MachineIOViewStateEvent>().Publish(true);
                Logs.LogInfo("MachineIOView: Entered");
            }
        }

        private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
        {
            if (_isActive)
            {
                _isActive = false;
                _eventAggregator.GetEvent<MachineIOViewStateEvent>().Publish(false);
                Logs.LogInfo("MachineIOView: Exited");
            }
        }
    }
}
