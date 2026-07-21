using Application.Share.Models;
using Application.Share.Params;
using Logger;
using Prism.Events;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
    public class SelfDressDialogViewModel : ReactiveObject, IDialogAware, IDisposable
    {
        private readonly IEventAggregator _eventAggregator;
        private Func<DressCompositeStepParameters> _getParams;   // 在 OnDialogOpened 中赋值
        private CancellationTokenSource _cts;

        // 进度相关属性
        [Reactive] public bool IsDressing { get; set; }
        [Reactive] public double ProgressValue { get; set; }
        [Reactive] public string ProgressText { get; set; } = "0%";
        [Reactive] public string StatusText { get; set; } = "就绪";

        // 命令
        public ICommand StartDressCommand { get; }
        public ICommand StopDressCommand { get; }
        public ICommand CloseDialogCommand { get; }

        // IDialogAware 实现
        public string Title => "一键修刀";
        public event Action<IDialogResult> RequestClose;

        // 构造函数：只接收依赖注入的服务，不接收业务数据
        public SelfDressDialogViewModel(IEventAggregator eventAggregator)
        {
            _eventAggregator = eventAggregator;

            var canStart = this.WhenAnyValue(x => x.IsDressing)
                               .Select(isDressing => !isDressing);
            var canStop = this.WhenAnyValue(x => x.IsDressing)
                              .Select(isDressing => isDressing);

            StartDressCommand = ReactiveCommand.CreateFromTask(StartDressAsync, canStart);
            StopDressCommand = ReactiveCommand.Create(StopDress, canStop);
            CloseDialogCommand = ReactiveCommand.Create(CloseDialog);
        }

        // 从对话框参数中获取委托
        public void OnDialogOpened(IDialogParameters parameters)
        {
            if (parameters.ContainsKey("GetParams"))
            {
                _getParams = parameters.GetValue<Func<DressCompositeStepParameters>>("GetParams");
            }
            else
            {
                Logs.LogError("[SelfDressDialog] 未收到 GetParams 参数，无法构建修刀参数");
            }
        }

        public bool CanCloseDialog()
        {
            // 允许随时关闭
            return true;
        }

        public void OnDialogClosed()
        {
            Dispose();
        }

        private async Task StartDressAsync()
        {
            // 确保参数已初始化
            if (_getParams == null)
            {
                Logs.LogError("[SelfDressDialog] _getParams 为空，无法启动修刀");
                StatusText = "参数未初始化";
                return;
            }

            _cts = new CancellationTokenSource();
            IsDressing = true;
            StatusText = "运行中…";
            ProgressValue = 0;
            ProgressText = "0%";

            try
            {
                var parameters = _getParams();
                parameters.CancellationToken = _cts.Token;

                // 进度回调（在 UI 线程更新）
                parameters.OnProgress = (stepName, progress) =>
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        ProgressValue = progress;
                        ProgressText = $"{progress:F1}%";
                        StatusText = stepName;
                    });
                };

                // 完成回调
                var tcs = new TaskCompletionSource<bool>();
                parameters.OnCompleted = (success) =>
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (success)
                        {
                            StatusText = "已完成";
                            ProgressValue = 100;
                            ProgressText = "100%";
                        }
                        else
                        {
                            StatusText = "失败";
                        }
                        IsDressing = false;
                        tcs.SetResult(success);
                    });
                };

                // 发布修刀事件
                _eventAggregator.GetEvent<DressCompositeStepRequestEvent>().Publish(parameters);

                // 等待修刀完成
                await tcs.Task;
            }
            catch (OperationCanceledException)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    StatusText = "已停止";
                    IsDressing = false;
                });
            }
            catch (Exception ex)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    StatusText = $"错误: {ex.Message}";
                    IsDressing = false;
                });
                Logs.LogError($"[SelfDressDialog] 修刀执行异常: {ex}");
            }
        }

        private void StopDress()
        {
            _cts?.Cancel();
        }

        private void CloseDialog()
        {
            RequestClose?.Invoke(new DialogResult(ButtonResult.OK));
        }

        public void Dispose()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }
    }
}