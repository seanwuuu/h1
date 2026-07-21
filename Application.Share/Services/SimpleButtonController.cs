using Application.Share.Config;
using Hardware.ControlCard.Base;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Share.Services
{
    public class SimpleButtonController : ReactiveObject
    {
        private readonly IControlCard _controlCard;
        private readonly ISystemConfigManager _systemConfigManager;
        private readonly ConfigButtonType _buttonId;
        private readonly AxisType _axis;
        private readonly MoveDirection _direction;
        private readonly int _speed;

        [Reactive]
        public bool IsPressed { get; private set; }

        public ICommand PressCommand { get; }
        public ICommand ReleaseCommand { get; }

        public SimpleButtonController(
            IControlCard controlCard,
            ISystemConfigManager systemConfigManager,
            ConfigButtonType buttonId,
            AxisType axis,
            MoveDirection direction,
            int speed = 100)
        {
            _controlCard = controlCard;
            _systemConfigManager = systemConfigManager;
            _buttonId = buttonId;
            _axis = axis;
            _direction = direction;
            _speed = speed;

            PressCommand = ReactiveCommand.CreateFromTask(OnPressAsync);
            ReleaseCommand = ReactiveCommand.Create(OnRelease);
        }

        private async Task OnPressAsync()
        {
            IsPressed = true;

            int speedValue = GetSpeedFromConfig();

            _controlCard.SetSpeed(_axis, speedValue);
            await _controlCard.MoveContinueAsync(_axis, _direction);

            Logs.LogInfo($"{_buttonId} 按下，轴 {_axis} 以速度 {speedValue} 开始运动，方向 {_direction}");
        }

        private int GetSpeedFromConfig()
        {
            var param = _systemConfigManager.ControlCardConfig.ControlCardParameter[_axis];
            if (param == null)
            {
                Logs.LogError($"未找到轴 {_axis} 的配置参数，使用默认速度 {_speed}");
                return _speed;
            }

            return (int)param.RunSpeed;
        }

        private void OnRelease()
        {
            IsPressed = false;
            _controlCard.StopAxisAsync(_axis);
            Logs.LogInfo($"{_buttonId} 抬起，停止轴 {_axis}");
        }
    }
}
