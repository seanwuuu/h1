using Application.Share.Config;
using Application.Share.Services;
using Hardware.ControlCard.Base;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Config.ViewModels
{
   public class ConfigAxisViewModel : ReactiveObject
    {
        public ICommand MoveAbsoluteCommand { get; }
        public ICommand AxisJogPlusCommand { get; }
        public ICommand AxisJogMinusCommand { get; }
        public ICommand AxisRecoverCommand { get; }
        public ICommand AxisStopCommand { get; }
        public ICommand AxisResetCommand { get; }
        public ICommand AxisEnableCommand { get; }
        public ISystemConfigManager SystemConfigManager { get; }

        private readonly Dictionary<ConfigButtonType, SimpleButtonController> _configControllers;

        public ICommand DressTurnPostivePressCommand => _configControllers[ConfigButtonType.DressTurnPostive].PressCommand;
        public ICommand DressTurnPostiveReleaseCommand => _configControllers[ConfigButtonType.DressTurnPostive].ReleaseCommand;
        public ICommand DressTurnNegtivePressCommand => _configControllers[ConfigButtonType.DressTurnNegtive].PressCommand;
        public ICommand DressTurnNegtiveReleaseCommand => _configControllers[ConfigButtonType.DressTurnNegtive].ReleaseCommand;
        public ICommand TableTurnPositivePressCommand => _configControllers[ConfigButtonType.TableTurnPositive].PressCommand;
        public ICommand TableTurnPositiveReleaseCommand => _configControllers[ConfigButtonType.TableTurnPositive].ReleaseCommand;
        public ICommand TableTurnNegativePressCommand => _configControllers[ConfigButtonType.TableTurnNegative].PressCommand;
        public ICommand TableTurnNegativeReleaseCommand => _configControllers[ConfigButtonType.TableTurnNegative].ReleaseCommand;

        public ICommand OMMUpPressCommand => _configControllers[ConfigButtonType.OMMUp].PressCommand;
        public ICommand OMMUpReleaseCommand => _configControllers[ConfigButtonType.OMMUp].ReleaseCommand;
        public ICommand OMMDownPressCommand => _configControllers[ConfigButtonType.OMMDown].PressCommand;
        public ICommand OMMDownReleaseCommand => _configControllers[ConfigButtonType.OMMDown].ReleaseCommand;

        public ICommand InnerWaterDoorUpPressCommand => _configControllers[ConfigButtonType.InnerWaterDoorUp].PressCommand;
        public ICommand InnerWaterDoorUpReleaseCommand => _configControllers[ConfigButtonType.InnerWaterDoorUp].ReleaseCommand;
        public ICommand InnerWaterDoorDownPressCommand => _configControllers[ConfigButtonType.InnerWaterDoorDown].PressCommand;
        public ICommand InnerWaterDoorDownReleaseCommand => _configControllers[ConfigButtonType.InnerWaterDoorDown].ReleaseCommand;

        public ICommand DressUpPressCommand => _configControllers[ConfigButtonType.DressUp].PressCommand;
        public ICommand DressUpReleaseCommand => _configControllers[ConfigButtonType.DressUp].ReleaseCommand;
        public ICommand DressDownPressCommand => _configControllers[ConfigButtonType.DressDown].PressCommand;
        public ICommand DressDownReleaseCommand => _configControllers[ConfigButtonType.DressDown].ReleaseCommand;

        public ICommand OutterDoorUpPressCommand => _configControllers[ConfigButtonType.OutterDoorUp].PressCommand;
        public ICommand OutterDoorUpReleaseCommand => _configControllers[ConfigButtonType.OutterDoorUp].ReleaseCommand;
        public ICommand OutterDoorDownPressCommand => _configControllers[ConfigButtonType.OutterDoorDown].PressCommand;
        public ICommand OutterDoorDownReleaseCommand => _configControllers[ConfigButtonType.OutterDoorDown].ReleaseCommand;

        public ICommand WheelUpPressCommand => _configControllers[ConfigButtonType.WheelUp].PressCommand;
        public ICommand WheelUpReleaseCommand => _configControllers[ConfigButtonType.WheelUp].ReleaseCommand;
        public ICommand WheelDownPressCommand => _configControllers[ConfigButtonType.WheelDown].PressCommand;
        public ICommand WheelDownReleaseCommand => _configControllers[ConfigButtonType.WheelDown].ReleaseCommand;

        public IControlCard ControlCard { get;  }

        public ConfigAxisViewModel(ISystemConfigManager systemConfigManager,
           IControlCard controlCard)
        {
            SystemConfigManager = systemConfigManager;
            ControlCard = controlCard;
            MoveAbsoluteCommand = ReactiveCommand.CreateFromTask<TextBox>(OnMoveAbsoluteCommand);
            AxisJogPlusCommand = ReactiveCommand.CreateFromTask<AxisType>(OnAxisJogPlusCommand);
            AxisJogMinusCommand = ReactiveCommand.CreateFromTask<AxisType>(OnAxisJogMinusCommand);
            AxisRecoverCommand = ReactiveCommand.CreateFromTask<AxisType>(OnAxisRecoverCommand);
            AxisStopCommand = ReactiveCommand.CreateFromTask<AxisType>(OnAxisStopCommand);
            AxisResetCommand = ReactiveCommand.CreateFromTask<AxisType>(OnAxisResetCommand);
            AxisEnableCommand = ReactiveCommand.Create<AxisType>(OnAxisEnableCommand);

            _configControllers = new Dictionary<ConfigButtonType, SimpleButtonController>();

            // 修整轮正向点动 (DressTurnPostive)
            _configControllers[ConfigButtonType.DressTurnPostive] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.DressTurnPostive, AxisType.DressTurn, MoveDirection.正向);

            // 修整轮负向点动 (DressTurnNegtive)
            _configControllers[ConfigButtonType.DressTurnNegtive] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.DressTurnNegtive, AxisType.DressTurn, MoveDirection.负向);

            // 转台正向点动 (TableTurnPositive)
            _configControllers[ConfigButtonType.TableTurnPositive] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.TableTurnPositive, AxisType.Table, MoveDirection.正向);

            // 转台负向点动 (TableTurnNegative)
            _configControllers[ConfigButtonType.TableTurnNegative] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.TableTurnNegative, AxisType.Table, MoveDirection.负向);

            _configControllers[ConfigButtonType.OMMUp] = new SimpleButtonController(
          controlCard, systemConfigManager,
          ConfigButtonType.OMMUp, AxisType.OMM, MoveDirection.负向);

            _configControllers[ConfigButtonType.OMMDown] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.OMMDown, AxisType.OMM, MoveDirection.正向);

            _configControllers[ConfigButtonType.InnerWaterDoorUp] = new SimpleButtonController(
          controlCard, systemConfigManager,
          ConfigButtonType.InnerWaterDoorUp, AxisType.InnerWaterDoor, MoveDirection.负向);

            _configControllers[ConfigButtonType.InnerWaterDoorDown] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.InnerWaterDoorDown, AxisType.InnerWaterDoor, MoveDirection.正向);

            _configControllers[ConfigButtonType.DressUp] = new SimpleButtonController(
           controlCard, systemConfigManager,
           ConfigButtonType.DressUp, AxisType.Dress, MoveDirection.正向);

            _configControllers[ConfigButtonType.DressDown] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.DressDown, AxisType.Dress, MoveDirection.负向);

            _configControllers[ConfigButtonType.OutterDoorUp] = new SimpleButtonController(
            controlCard, systemConfigManager,
            ConfigButtonType.OutterDoorUp, AxisType.OutterDoor, MoveDirection.负向);

            _configControllers[ConfigButtonType.OutterDoorDown] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.OutterDoorDown, AxisType.OutterDoor, MoveDirection.正向);

            _configControllers[ConfigButtonType.WheelUp] = new SimpleButtonController(
           controlCard, systemConfigManager,
           ConfigButtonType.WheelUp, AxisType.Wheel, MoveDirection.负向);

            _configControllers[ConfigButtonType.WheelDown] = new SimpleButtonController(
                controlCard, systemConfigManager,
                ConfigButtonType.WheelDown, AxisType.Wheel, MoveDirection.正向);
        }

        private void OnAxisEnableCommand(AxisType axis)
        {
            ControlCard.AxisEnable(axis);//轴使能，自动取反
        }
        private async Task OnAxisResetCommand(AxisType axis)
        {
            await Task.Run(() => ControlCard.AxisResume(axis));
      

        }
        private async Task OnAxisStopCommand(AxisType axis)
        {
            await ControlCard.StopAxisAsync(axis);//轴停止
        }
        private async Task OnAxisRecoverCommand(AxisType axis)
        {
            await ControlCard.MoveToZeroAsync(axis);//回到原点，即复位
        }
        private async Task OnAxisJogMinusCommand(AxisType axis)
        {
            await ControlCard.MoveRelativeAsync(axis, -SystemConfigManager.SoftwareConfig.AxisMoveStepMM);//后退
        }
        private async Task OnAxisJogPlusCommand(AxisType axis)
        {

            var dis = SystemConfigManager.SoftwareConfig.AxisMoveStepMM;
            await ControlCard.MoveRelativeAsync(axis,dis);//前进
        }
        private async Task OnMoveAbsoluteCommand(TextBox textbox)
        {
            if (textbox != null && !string.IsNullOrEmpty(textbox.Text))
            {
                var axis = (AxisType)textbox.Tag;
                var result = double.TryParse(textbox.Text, out var instance);
                if (result)
                {
                    await ControlCard.MoveAbsoluteAsync(axis, instance);
                }
            }
        }

       
    }
}
