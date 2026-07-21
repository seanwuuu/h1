using Hardware.ControlCard.Base;
using Hardware.Inventer.Base;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Run.ViewModels
{
    public class WarmUpDialogViewModel : ReactiveObject, IDialogAware
    {
        public IControlCard ControlCard { get; }
        public IInventerService InventerService { get; }
        [Reactive] public int WheelRPM { get; set; } = 2000;
        [Reactive] public int TableRPM { get; set; } = 100;
        [Reactive] public int DressRPM { get; set; } = 100;
        [Reactive] public int WarmUpMinutes { get; set; } = 20;
        [Reactive] public string RemainingTime { get; private set; } = "20:00";
        [Reactive] public double ProgressValue { get; private set; } = 0;
        [Reactive] public bool IsRunning { get; private set; } = false;

        [Reactive] public bool IsCompleted { get; private set; } = false;

        public ReactiveCommand<Unit, Unit> StartCommand { get; }
        public ReactiveCommand<Unit, Unit> CloseCommand { get; }

        private CancellationTokenSource _cts;
        private IDisposable _timerSubscription;

        public WarmUpDialogViewModel(IControlCard controlCard,
                                     IInventerService inventerService)
        {
            ControlCard = controlCard;
            InventerService = inventerService;
            StartCommand = ReactiveCommand.CreateFromTask(OnStartAsync);
            CloseCommand = ReactiveCommand.Create(() => RequestClose?.Invoke(new DialogResult()));
        }

        private async Task OnStartAsync()
        {
            if (IsRunning) return;

            IsRunning = true;
            _cts = new CancellationTokenSource();

            int totalSeconds = WarmUpMinutes * 60;
            int elapsedSeconds = 0;

            UpdateRemainingTime(totalSeconds);
            ProgressValue = 0;

            int speed = TableRPM > 0 ? TableRPM : 100;
            ControlCard.SetSpeed(AxisType.Table, speed);
            await ControlCard.MoveContinueAsync(AxisType.Table, MoveDirection.正向);

            speed = DressRPM > 0 ? DressRPM : 100;
            ControlCard.SetSpeed(AxisType.DressTurn, speed);
            await ControlCard.MoveContinueAsync(AxisType.DressTurn, MoveDirection.正向);

            speed = WheelRPM > 0 ? WheelRPM : 1000;
            await InventerService.SetRPMAsync(speed);
            await InventerService.RunForwardAsync();

            var observable = Observable.Interval(TimeSpan.FromSeconds(1))
                .TakeWhile(_ => elapsedSeconds < totalSeconds)
                .ObserveOn(RxApp.MainThreadScheduler);

            _timerSubscription = observable.Subscribe(
                 _ =>
                {
                    elapsedSeconds++;
                    int remaining = totalSeconds - elapsedSeconds;
                    UpdateRemainingTime(remaining);
                    ProgressValue = (double)elapsedSeconds / totalSeconds * 100;

                    if (remaining <= 0)
                    {
                        // 倒计时结束
                      
                        _timerSubscription?.Dispose();
                        _timerSubscription = null;
                        IsRunning = false;
                    }
                },
                error => { },
                () =>
                {
                
                    IsRunning = false;
                });

            try
            {
             
                await Task.Delay(TimeSpan.FromSeconds(totalSeconds), _cts.Token);
            }
            catch (OperationCanceledException)
            {
                // 取消时恢复显示剩余时间
                int remaining = totalSeconds - elapsedSeconds;
                if (remaining > 0)
                {
                    UpdateRemainingTime(remaining);
                }
            }
            finally
            {
                if (!_cts.Token.IsCancellationRequested)
                {
                    // 正常完成
                    await ControlCard.StopAxisAsync(AxisType.Table);
                    await ControlCard.StopAxisAsync(AxisType.DressTurn);
                    await InventerService.DecelerationStopAsync();
                    RemainingTime = "Completed";
                    IsCompleted = true;
                }
                IsRunning = false;
                _timerSubscription?.Dispose();
            }
        }

        private void UpdateRemainingTime(int seconds)
        {
            if (seconds <= 0)
            {
                RemainingTime = "00:00 Completed";
                IsCompleted = true;
            }
            else
            {
                var ts = TimeSpan.FromSeconds(seconds);
                RemainingTime = $"{ts.Minutes:D2}:{ts.Seconds:D2}";
                IsCompleted = false;
            }
        }

   
        public string Title => "Warming Up";
        public event Action<IDialogResult> RequestClose;

        public bool CanCloseDialog() => true;

        public void OnDialogClosed()
        {
        
            _timerSubscription?.Dispose();
            _cts?.Cancel();
            _cts?.Dispose();
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
           
            if (parameters.ContainsKey("warmUpMinutes"))
                WarmUpMinutes = parameters.GetValue<int>("warmUpMinutes");
            if (parameters.ContainsKey("wheelRPM"))
                WheelRPM = parameters.GetValue<int>("wheelRPM");
            if (parameters.ContainsKey("tableRPM"))
                TableRPM = parameters.GetValue<int>("tableRPM");
            if (parameters.ContainsKey("dressRPM"))
                DressRPM = parameters.GetValue<int>("dressRPM");
        }
    }
}
