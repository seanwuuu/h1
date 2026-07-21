using System;

namespace Application.Run.Operation.Device
{
    /// <summary>OperationFsm FailChain 通知 UI 弹窗的事件参数。</summary>
    public sealed class OperationFsmFailEventArgs : EventArgs
    {
        /// <summary>失败时主态名。</summary>
        public string MainState { get; }

        /// <summary>失败时子态名。</summary>
        public string SubState { get; }

        /// <summary>FailChain 详情（含门禁名与数值）。</summary>
        public string Message { get; }

        public OperationFsmFailEventArgs(string mainState, string subState, string message)
        {
            MainState = mainState ?? string.Empty;
            SubState = subState ?? string.Empty;
            Message = message ?? string.Empty;
        }
    }
}
