using Hardware.ControlCard.Base;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace Application.Main.ViewModels
{
    public class StatusDialogViewModel : ReactiveObject, IDialogAware
    {

        public IControlCard ControlCard { get; }

        [Reactive]
        public int SelectedTabIndex { get; set; } = 0;

        [Reactive]
        public string Title { get; set; } = "Status Monitor";

        [Reactive]
        public Brush MotionStatusColor { get; set; } = Brushes.Green;

        [Reactive]
        public Brush MachineStatusColor { get; set; } = Brushes.Green;

        [Reactive]
        public Brush SystemStatusColor { get; set; } = Brushes.Green;

        [Reactive]
        public Brush ErrorStatusColor { get; set; } = Brushes.Gray;

        [Reactive]
        public Brush HandlerStatusColor { get; set; } = Brushes.Gray;

        [ObservableAsProperty]
        public bool IsMotionPageSelected { get; } = false;

        [ObservableAsProperty]
        public bool IsMachinePageSelected { get; } = false;

        [ObservableAsProperty]
        public bool IsSystemPageSelected { get; } = false;

        [ObservableAsProperty]
        public bool IsErrorPageSelected { get; } = false;

        [ObservableAsProperty]
        public bool IsHandlerPageSelected { get; } = false;

        [Reactive]
        public bool HasErrors { get; set; } = false;

        [Reactive]
        public bool HasWarnings { get; set; } = false;

        [Reactive]
        public DateTime LastUpdated { get; set; } = DateTime.Now;

        public ICommand RefreshCommand { get; }
        public ICommand ResetCommand { get; }
        public ICommand CloseCommand { get; }
        public ICommand AcknowledgeErrorsCommand { get; }

        public event Action<IDialogResult> RequestClose;

        public StatusDialogViewModel(IControlCard controlCard)
        {
            ControlCard = controlCard;
            CloseCommand = ReactiveCommand.Create(OnCloseCommand);
        }

        private void OnCloseCommand()
        {
            RequestClose?.Invoke(new DialogResult(ButtonResult.Cancel));
        }

        public bool CanCloseDialog()
        {
            return true;
        }

        public void OnDialogClosed()
        {
  
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
       
        }
    }
}
