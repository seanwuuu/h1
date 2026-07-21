using ControlzEx.Standard;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    public class ShutdownDialogViewModel : ReactiveObject, IDialogAware
    {

        [Reactive]
        public bool MoveAxisToOrigin { get; set; }


        public string Title { get; set; } = "ShutdownDialog";

        public event Action<IDialogResult> RequestClose;

        public ICommand CancelCommand { get; }

        public ICommand LogOffCommand  { get; }

        public ICommand ExitProgramCommand { get; }

        public ShutdownDialogViewModel()
        {
            CancelCommand = ReactiveCommand.Create(OnCancelCommand);

            ExitProgramCommand = ReactiveCommand.Create(OnExitProgramCommand);

            LogOffCommand = ReactiveCommand.Create(OnLogOffCommand);
        }

        private void OnLogOffCommand()
        {
            var result = new DialogResult();

            result.Parameters.Add("SelectedAction", "LogOff");
            result.Parameters.Add("MoveAxisToOrigin", MoveAxisToOrigin);

            RequestClose?.Invoke(result);
        }

        private void OnExitProgramCommand()
        {
            var result = new DialogResult();

            result.Parameters.Add( "SelectedAction", "ExitProgram");
            result.Parameters.Add("MoveAxisToOrigin", MoveAxisToOrigin);
          
            RequestClose?.Invoke(result);
        }

        private void OnCancelCommand()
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
