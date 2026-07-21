using Application.Run.Services;
using Hardware.Inventer.Base;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    public class MachineCommInventerViewModel:ReactiveObject,IDisposable

    {
        public IInventerService InventerService {  get; }

        private readonly IVirtualKeyboardService KeyboardService;

        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        [Reactive]
        public double SetFrequency { get; set; } = 50.0;

        [Reactive]
        public uint SetAcceTime { get; set; } = 20;

        [Reactive]
        public uint SetDeceTime { get; set; } = 20;

       
        [Reactive]
        public double CurrentFrequency { get; set; }

        [Reactive]
        public double OutputTorque { get; set; }


        [Reactive]
        public double OutputCurrent { get; set; }

        [Reactive]
        public uint FaultCode { get; set; }

        [Reactive] 
        public DriveStatus DriveStatus { get; set; }


        public ICommand LoadedCommand { get; }
        public ICommand RunForwardCommand { get; }
        public ICommand RunReverseCommand { get; }
        public ICommand JogForwardCommand { get; }
        public ICommand JogReverseCommand { get; }
        public ICommand DecelerationStopCommand { get; }
        public ICommand FreeStopCommand { get; }
        public ICommand FaultResetCommand { get; }
        public ICommand SetFrequencyCommand { get; }

        public ICommand SetAcceTimeCommand { get; }


        public ICommand SetDeceTimeCommand { get; }


        public ICommand ShowKeyboardCommand { get; }

        public MachineCommInventerViewModel(IInventerService inventerService, IVirtualKeyboardService keyboardService)
        {
            InventerService = inventerService;

            KeyboardService = keyboardService;
            LoadedCommand = ReactiveCommand.CreateFromTask(LoadedAsync);
            RunForwardCommand = ReactiveCommand.CreateFromTask(RunForwardAsync);
            RunReverseCommand = ReactiveCommand.CreateFromTask(RunReverseAsync);
            JogForwardCommand = ReactiveCommand.CreateFromTask(JogForwardAsync);
            JogReverseCommand = ReactiveCommand.CreateFromTask(JogReverseAsync);
            DecelerationStopCommand = ReactiveCommand.CreateFromTask(DecelerationStopAsync);
            FreeStopCommand = ReactiveCommand.CreateFromTask(FreeStopAsync);
            FaultResetCommand = ReactiveCommand.CreateFromTask(FaultResetAsync);
            SetFrequencyCommand = ReactiveCommand.CreateFromTask(SetFrequencyAsync);
            SetAcceTimeCommand = ReactiveCommand.CreateFromTask(SetAcceTimeAsync);
            SetDeceTimeCommand = ReactiveCommand.CreateFromTask(SetDeceTimeAsync);
          
            ShowKeyboardCommand = ReactiveCommand.Create<TextBox>(tb => keyboardService.Show(tb));

           
       
            Observable.Interval(TimeSpan.FromMilliseconds(100))
           .ObserveOn(RxApp.MainThreadScheduler)
           .Subscribe(_ =>
           {
               CurrentFrequency = InventerService.CurrentFrequency;
               OutputTorque = InventerService.OutputTorque;
               OutputCurrent = InventerService.OutputCurrent;
               FaultCode = InventerService.FaultCode;
              
           })
           .DisposeWith(_disposables);
        }

        private async Task LoadedAsync()
        {
            //SetAcceTime = await InventerService.ReadAcceTimeAsync();
            ;
            //SetDeceTime = await InventerService.ReadDeceTimeAsync();
            await Task.Delay(1);
        }

        private async Task SetAcceTimeAsync()
        {
            bool success = await InventerService.SetAcceTimeAsync(SetAcceTime);
            Logs.LogInfo(success ? $"加速时间设置成功" : $"加速时间设置失败");
        }

        private async Task SetDeceTimeAsync()
        {
            bool success = await InventerService.SetDeceTimeAsync(SetDeceTime);
            Logs.LogInfo(success ? $"减速时间设置成功" : $"减速时间设置失败");
        }

      
        private async Task RunForwardAsync()
        {
        
            bool success = await  InventerService.RunForwardAsync();
            Logs.LogInfo(success ? "正转运行命令执行成功" : "正转运行命令执行失败");
        }

        private async Task RunReverseAsync()
        {
          
            bool success = await  InventerService.RunReverseAsync();
            Logs.LogInfo(success ? "反转运行命令执行成功" : "反转运行命令执行失败");
        }

        private async Task JogForwardAsync()
        {
    
            bool success = await  InventerService.JogForwardAsync();
            Logs.LogInfo(success ? "正转点动命令执行成功" : "正转点动命令执行失败");
        }

        private async Task JogReverseAsync()
        {
     
            bool success = await  InventerService.JogReverseAsync();
            Logs.LogInfo(success ? "反转点动命令执行成功" : "反转点动命令执行失败");
        }

        private async Task DecelerationStopAsync()
        {
    
            bool success = await  InventerService.DecelerationStopAsync();
            Logs.LogInfo(success ? "减速停机命令执行成功" : "减速停机命令执行失败");
        }

        private async Task FreeStopAsync()
        {
      
            bool success = await  InventerService.FreeStopAsync();
            Logs.LogInfo(success ? "自由停机命令执行成功" : "自由停机命令执行失败");
        }

        private async Task FaultResetAsync()
        {
          
            bool success = await  InventerService.FaultResetAsync();
            Logs.LogInfo(success ? "故障复位命令执行成功" : "故障复位命令执行失败");
        }

        private async Task SetFrequencyAsync()
        {
           
            bool success = await InventerService.SetFrequencyAsync(SetFrequency);
            Logs.LogInfo(success ? $"频率设置成功" : $"频率设置失败");
        }

        public void Dispose()
        {
            _disposables.Dispose();

        }
    }
}
