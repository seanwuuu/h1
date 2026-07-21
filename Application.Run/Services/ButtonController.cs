using Application.Share.Config;
using Hardware.ControlCard.Base;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Run.Services
{
    public class ButtonController : ReactiveObject, IDisposable
    {
        private readonly IControlCard _controlCard;
        private readonly ISystemConfigManager _systemConfigManager;
        private readonly Func<SpeedLevel> _getCurrentSpeedLevel; 
        private readonly ManualButtonType _buttonId;
        private readonly AxisType _axis;
        private readonly MoveDirection _direction;
        private CancellationTokenSource _cts;
        private readonly object _lock = new object();

        [Reactive]
        public bool IsPressed { get; private set; }

        public ICommand PressCommand { get; }
        public ICommand ReleaseCommand { get; }

        public ButtonController(
            IControlCard controlCard,
            ISystemConfigManager systemConfigManager,
            Func<SpeedLevel> getCurrentSpeedLevel,
            ManualButtonType buttonId,
            AxisType axis,
            MoveDirection direction)
        {
            _controlCard = controlCard;
            _systemConfigManager = systemConfigManager;
            _getCurrentSpeedLevel = getCurrentSpeedLevel;
            _buttonId = buttonId;
            _axis = axis;
            _direction = direction;

            PressCommand = ReactiveCommand.CreateFromTask(OnPressAsync);
            ReleaseCommand = ReactiveCommand.Create(OnRelease);
        }

        private async Task OnPressAsync()
        {
            lock (_lock)
            {
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = new CancellationTokenSource();
            }

            IsPressed = true;

         
            int speedValue = GetSpeedValueForCurrentLevel();
            _controlCard.SetSpeed(_axis, speedValue);

            await _controlCard.MoveContinueAsync(_axis, _direction);
            Logs.LogInfo($"{_buttonId} 按下，轴 {_axis} 以速度 {speedValue} 开始运动，方向 {_direction}");

            var token = _cts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(15000, token); // 超时15秒
                    if (IsPressed)
                    {
                        await _controlCard.StopAxisAsync(_axis, StopMode.紧急停止);
                        Logs.LogError($"{_buttonId} 运动超时未抬起，强制停止轴 {_axis}！");
                    }
                }
                catch (OperationCanceledException) { /* 正常取消 */ }
            }, token);
        }

        private int GetSpeedValueForCurrentLevel()
        {
            var param = _systemConfigManager.ControlCardConfig.ControlCardParameter[_axis];
            if (param == null)
            {
                Logs.LogError($"未找到轴 {_axis} 的配置参数，使用默认速度 0");
                return 0;
            }

            switch (_getCurrentSpeedLevel())
            {
                case SpeedLevel.Low:
                    return (int)param.JogLowSpeed;
                case SpeedLevel.Middle:
                    return (int)param.JogMiddleSpeed;
                case SpeedLevel.High:
                    return (int)param.JogHighSpeed;
                default:
                    return (int)param.JogLowSpeed;
            }
        }

        private void OnRelease()
        {
            lock (_lock)
            {
                _cts?.Cancel();
            }
            IsPressed = false;
            _controlCard.StopAxisAsync(_axis);
            Logs.LogInfo($"{_buttonId} 抬起，停止轴 {_axis}");
        }

        public void Dispose()
        {
            lock (_lock)
            {
                _cts?.Dispose();
            }
        }
    }
}