using Application.Run.Views;
using Logger;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Application.Run.ViewModels
{
    public class HoldProgressDialogViewModel : ReactiveObject, IDialogAware
    {
        private CancellationToken _externalToken;
        private Action _recordAction;
        private CancellationTokenSource _cts;
        private bool _isClosed;

        [Reactive] public double Progress { get; set; }
        [Reactive] public string StatusText { get; set; } = "按住 5 秒记录位置";

        public string Title => "记录位置";
        public event Action<IDialogResult> RequestClose;

        public void OnDialogOpened(IDialogParameters parameters)
        {
            // 设置窗口属性，确保可见（非模态）
            var dialogWindow = System.Windows.Application.Current.Windows
                .OfType<Window>()
                .FirstOrDefault(w => w.Content is HoldProgressDialogView);

            if (dialogWindow != null)
            {
                // 设置 Owner 为主窗口（如果存在）
                dialogWindow.Owner = System.Windows.Application.Current.MainWindow
                    ?? System.Windows.Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w != dialogWindow);

                // 强制置顶，确保不被其他窗口遮挡
                dialogWindow.Topmost = true;
            }

            if (parameters.TryGetValue("CancellationToken", out CancellationToken token))
                _externalToken = token;
            if (parameters.TryGetValue("RecordAction", out Action recordAction))
                _recordAction = recordAction;

            _cts = CancellationTokenSource.CreateLinkedTokenSource(_externalToken);

            _cts.Token.Register(() =>
            {
                if (!_isClosed)
                {
                    _isClosed = true;
                    RequestClose?.Invoke(new DialogResult(ButtonResult.Cancel));
                }
            });

            _ = RunTimerAsync(_cts.Token);
        }

        private async Task RunTimerAsync(CancellationToken token)
        {
            try
            {
                var startTime = DateTime.Now;
                while (!token.IsCancellationRequested && !_isClosed)
                {
                    var elapsed = (DateTime.Now - startTime).TotalSeconds;
                    if (elapsed >= 5.0)
                    {
                        Progress = 100;
                        StatusText = "Completed";
                        _recordAction?.Invoke();

                        await Task.Delay(500, token);
                        if (!_isClosed && !token.IsCancellationRequested)
                        {
                            _isClosed = true;
                            RequestClose?.Invoke(new DialogResult(ButtonResult.OK));
                        }
                        return;
                    }
                    Progress = (elapsed / 5.0) * 100;
                    StatusText = $"{(int)Progress}%";
                    await Task.Delay(100, token);
                }
            }
            catch (OperationCanceledException) { /* 由回调处理 */ }
            catch (Exception ex)
            {
                if (!_isClosed)
                {
                    _isClosed = true;
                    StatusText = "出错";
                    Logs.LogError($"[HoldProgressDialog] Error: {ex}");
                    RequestClose?.Invoke(new DialogResult(ButtonResult.Cancel));
                }
            }
        }

        public bool CanCloseDialog() => true;
        public void OnDialogClosed()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }
    }
}