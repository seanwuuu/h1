using Application.Run.Services;
using Application.Share.Config;
using Application.Share.Models;
using Core.Models;
using Hardware.ControlCard.Base;
using Hardware.Inventer.Base;
using Logger;
using Prism.Events;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
    public class ManualViewModel:ReactiveObject, IDisposable
    {
        public IControlCard ControlCard { get; }
        public IInventerService InventerService { get; }
        public IEventAggregator EventAggregator { get; }

        private readonly IDialogService _dialogService;

        private readonly IVirtualKeyboardService KeyboardService;

        #region SpinDressTurn相关

        [Reactive]
        public int DressTurnRpm { get; set; }

        [Reactive]
        public double DressTurnLoad { get; set; }

        public ICommand DressTurnCommand { get; }


        [Reactive]
        public bool IsDressTurnSpinning { get; set; }


        private bool IsDressTurnCommandExecuting;

        [Reactive]
        public int DressTurnInputRpm { get; set; } = 100;


        #endregion

        #region SpinTable相关

        [Reactive]
        public int TableRpm { get; set; }

        [Reactive]
        public double TableLoad { get; set; }

        public ICommand SpinTableCommand { get; }

        public ICommand TableServeOffCommand { get; }

        public ICommand TablePrevTurnCommand { get; }
 
        public ICommand TableNextTurnCommand { get; }

        public ICommand TableHomeTurnCommand { get; }


        [Reactive]
        public bool IsTableSpinning { get; set; }


        private bool IsSpinTableCommandExecuting;


        private bool IsTablePrevTurnCommandExecuting;

        private bool IsTableNextTurnCommandExecuting;

        private bool IsTableHomeTurnCommandExecuting;

        [Reactive]
        public bool IsTablePrevTurning { get; set; }

        [Reactive]
        public bool IsTableNextTurning { get; set; }


        [Reactive]
        public int TableTurnRpm { get; set; } = 100;

        [Reactive]
        public bool IsTableHomeTurning { get; set; }



        #endregion

        #region SpinWheel相关

        [Reactive]
        public int WheelRpm { get; set; }

        [Reactive]
        public double WheelLoad { get; set; }

        [Reactive]
        public int SpindleRpm { get; set; } = 1000;

        [Reactive]
        public bool IsWheelSpinning { get; set; }

        public ICommand SpinWheelCommand { get; }


        private bool IsSpinWheelCommandExecuting;


        #endregion

        #region OutterDoor相关
        public ICommand OutterDoorCommand { get; }
        [Reactive] 
        public bool IsOutterDoorOpened { get; set; }  

        [Reactive]
        public bool IsOutterDoorClosed { get; set; }

        #endregion

        #region InnerDoor相关
        public ICommand InnerDoorCommand { get; }
        [Reactive]
        public bool IsInnerDoorOpened { get; set; }

        [Reactive]
        public bool IsInnerDoorClosed { get; set; }

        #endregion

        #region 真空相关
        public ReactiveCommand<Unit, Unit> Vacuum1Command { get; }
        public ReactiveCommand<Unit, Unit> Vacuum2Command { get; }
        public ReactiveCommand<Unit, Unit> Vacuum3Command { get; }

        [Reactive] public bool IsChannel1Vacuumed { get; set; } = false;
        [Reactive] public bool IsChannel2Vacuumed { get; set; } = false;
        [Reactive] public bool IsChannel3Vacuumed { get; set; } = false;

        private IDisposable VacuumStateSubscription;

        #endregion

        #region 切换面板相关
        [Reactive] public bool IsFirstPanelVisible { get; set; } = true;
        [Reactive] public bool IsSecondPanelVisible { get; set; }

        [Reactive] public string PanelButtonText { get; set; }

        public ICommand PanelToggleCommand { get; }


        #endregion

        #region DressCoolant相关

        [Reactive] public bool IsDressCoolantOn { get; set; } = false;

        public ReactiveCommand<Unit, Unit> DressCoolantCommand { get; }

        #endregion

        #region ClearWater相关

        [Reactive] public bool IsClearWaterOn { get; set; } = false;

        public ReactiveCommand<Unit, Unit> ClearWaterCommand { get; }

        #endregion

        #region Coolant相关

        [Reactive] public bool IsCoolantOn { get; set; } = false;

        public ReactiveCommand<Unit, Unit> CoolantCommand { get; }

        #endregion

        #region AirDamper相关

        [Reactive] public bool IsAirDamperOn { get; set; } = false;

        public ReactiveCommand<Unit, Unit> AirDamperCommand { get; }

        #endregion

        #region LeadScrew相关

        [Reactive] public bool IsLeadScrew { get; set; } = false;

        public ReactiveCommand<Unit, Unit> LeadScrewCommand { get; }

        #endregion

        public ICommand MoveToOriginCommand { get; }
        public ICommand AllMoveToOriginCommand { get; }

        [Reactive]
        public SpeedLevel CurrentSpeedLevel { get; set; } = SpeedLevel.Low;

        public ISystemConfigManager SystemConfigManager { get; }

        public ICommand SetJogLowSpeedCommand { get; }
        public ICommand SetJogMiddleSpeedCommand { get; }
        public ICommand SetJogHighSpeedCommand { get; }

        private readonly Dictionary<ManualButtonType, ButtonController> _controllers;

        public ICommand WheelUpPressCommand => _controllers[ManualButtonType.WheelUp].PressCommand;
        public ICommand WheelUpReleaseCommand => _controllers[ManualButtonType.WheelUp].ReleaseCommand;
        public ICommand WheelDownPressCommand => _controllers[ManualButtonType.WheelDown].PressCommand;
        public ICommand WheelDownReleaseCommand => _controllers[ManualButtonType.WheelDown].ReleaseCommand;
        public ICommand DressUpPressCommand => _controllers[ManualButtonType.DressUp].PressCommand;
        public ICommand DressUpReleaseCommand => _controllers[ManualButtonType.DressUp].ReleaseCommand;
        public ICommand DressDownPressCommand => _controllers[ManualButtonType.DressDown].PressCommand;
        public ICommand DressDownReleaseCommand => _controllers[ManualButtonType.DressDown].ReleaseCommand;
        public ICommand OMMUpPressCommand => _controllers[ManualButtonType.OMMUp].PressCommand;
        public ICommand OMMUpReleaseCommand => _controllers[ManualButtonType.OMMUp].ReleaseCommand;
        public ICommand OMMDownPressCommand => _controllers[ManualButtonType.OMMDown].PressCommand;
        public ICommand OMMDownReleaseCommand => _controllers[ManualButtonType.OMMDown].ReleaseCommand;

        public ICommand ShowKeyboardCommand { get; }

        public ICommand OpenSelfGrindCommand { get; }


        public ReactiveCommand<Unit, Unit> OpenWarmUpDialogCommand { get; }

        public ManualViewModel(IControlCard controlCard,
                               IInventerService inventerService,
                               IEventAggregator eventAggregator,
                               IDialogService dialogService,
                               IVirtualKeyboardService keyboardService,
                               ISystemConfigManager systemConfigManager)
        {
            ControlCard = controlCard;
            InventerService = inventerService;
            SystemConfigManager = systemConfigManager;
            EventAggregator = eventAggregator;
            _dialogService = dialogService;
            KeyboardService = keyboardService;

            SetJogLowSpeedCommand = ReactiveCommand.Create(() => CurrentSpeedLevel = SpeedLevel.Low);
            SetJogMiddleSpeedCommand = ReactiveCommand.Create(() => CurrentSpeedLevel = SpeedLevel.Middle);
            SetJogHighSpeedCommand = ReactiveCommand.Create(() => CurrentSpeedLevel = SpeedLevel.High);


            MoveToOriginCommand = ReactiveCommand.CreateFromTask<AxisType>(OnMoveToOriginCommand);

            AllMoveToOriginCommand = ReactiveCommand.CreateFromTask(OnAllMoveToOriginCommand);

            Observable.Interval(TimeSpan.FromMilliseconds(500))
              .Subscribe(_ => WheelRpm = InventerService.CurrentRPM);

            Observable.Interval(TimeSpan.FromMilliseconds(500))
                .Subscribe(_ => WheelLoad = InventerService.OutputTorque);

            Observable.Interval(TimeSpan.FromMilliseconds(500))
               .Subscribe(_ => TableRpm = (int)(ControlCard.ServoDatas[(ushort)AxisType.Table].ActualVelocity));

            Observable.Interval(TimeSpan.FromMilliseconds(500))
             .Subscribe(_ => TableLoad = (int)(ControlCard.ServoDatas[(ushort)AxisType.Table].ActualTorque));

            Observable.Interval(TimeSpan.FromMilliseconds(500))
              .Subscribe(_ => DressTurnRpm = (int)(ControlCard.ServoDatas[(ushort)AxisType.DressTurn].ActualVelocity));

            Observable.Interval(TimeSpan.FromMilliseconds(500))
             .Subscribe(_ => DressTurnLoad = (int)(ControlCard.ServoDatas[(ushort)AxisType.DressTurn].ActualTorque));

            Observable.Interval(TimeSpan.FromMilliseconds(500))
              .Subscribe(_ => UpdateOutterDoorPositionStatus());

            Observable.Interval(TimeSpan.FromMilliseconds(500))
             .Subscribe(_ => UpdateInnerDoorPositionStatus());


            _controllers = new Dictionary<ManualButtonType, ButtonController>();

            _controllers[ManualButtonType.WheelUp] = new ButtonController(
                controlCard, systemConfigManager,
                () => CurrentSpeedLevel,
                ManualButtonType.WheelUp, AxisType.Wheel, MoveDirection.负向);

            _controllers[ManualButtonType.WheelDown] = new ButtonController(
                controlCard, systemConfigManager,
                () => CurrentSpeedLevel,
                ManualButtonType.WheelDown, AxisType.Wheel, MoveDirection.正向);

            _controllers[ManualButtonType.OMMUp] = new ButtonController(
                controlCard, systemConfigManager,
                () => CurrentSpeedLevel,
                ManualButtonType.OMMUp, AxisType.OMM, MoveDirection.负向);

            _controllers[ManualButtonType.OMMDown] = new ButtonController(
                controlCard, systemConfigManager,
                () => CurrentSpeedLevel,
                ManualButtonType.OMMDown, AxisType.OMM, MoveDirection.正向);

            _controllers[ManualButtonType.DressUp] = new ButtonController(
                controlCard, systemConfigManager,
                () => CurrentSpeedLevel,
                ManualButtonType.DressUp, AxisType.Dress, MoveDirection.正向);

            _controllers[ManualButtonType.DressDown] = new ButtonController(
                controlCard, systemConfigManager,
                () => CurrentSpeedLevel,
                ManualButtonType.DressDown, AxisType.Dress, MoveDirection.负向);

            SpinWheelCommand = ReactiveCommand.CreateFromTask(ExecuteSpinWheelAsync);

            SpinTableCommand = ReactiveCommand.CreateFromTask(ExecuteSpinTableAsync);

            TableServeOffCommand = ReactiveCommand.Create(OnTableServeOffCommand);

            DressTurnCommand = ReactiveCommand.CreateFromTask(ExecuteDressTurnCommandAsync);

            TablePrevTurnCommand = ReactiveCommand.CreateFromTask(TablePrevTurnCommandAsync);

            TableNextTurnCommand = ReactiveCommand.CreateFromTask(TableNextTurnCommandAsync);

            TableHomeTurnCommand = ReactiveCommand.CreateFromTask(TableHomeTurnCommandAsync);

            OutterDoorCommand = ReactiveCommand.CreateFromTask<string>(OnOutterDoorMoveAsync);

            InnerDoorCommand = ReactiveCommand.CreateFromTask<string>(OnInnerDoorMoveAsync);

            IsOutterDoorClosed = true;

            PanelButtonText = "Utility(1)";

            this.WhenAnyValue(x => x.IsFirstPanelVisible)
                 .Subscribe(isFirst =>
                 {
                     IsSecondPanelVisible = !isFirst;
                     PanelButtonText = isFirst ? "Utility(1)" : "Utility(2)";
                 });

            PanelToggleCommand = ReactiveCommand.Create(() =>
            {
                IsFirstPanelVisible = !IsFirstPanelVisible;
            });

            VacuumStateSubscription = EventAggregator.GetEvent<VacuumStateChangedEvent>()
                .Subscribe(state =>
                {
                   
                    (int channel, bool isVacuumed) = state;

                    switch (channel)
                    {
                        case 1: IsChannel1Vacuumed = isVacuumed; break;
                        case 2: IsChannel2Vacuumed = isVacuumed; break;
                        case 3: IsChannel3Vacuumed = isVacuumed; break;
                        default: break;
                    }
                });


            Vacuum1Command = ReactiveCommand.Create(() => ExecuteVacuum(1));
            Vacuum2Command = ReactiveCommand.Create(() => ExecuteVacuum(2));
            Vacuum3Command = ReactiveCommand.Create(() => ExecuteVacuum(3));

            DressCoolantCommand = ReactiveCommand.Create(() =>
            {
                if (IsDressCoolantOn)
                {
                    EventAggregator.GetEvent<DressCoolantStartRequestEvent>().Publish();
                }
                else
                {
                    EventAggregator.GetEvent<DressCoolantStopRequestEvent>().Publish();
                }
            });

            ClearWaterCommand = ReactiveCommand.Create(() =>
            {
                if (IsClearWaterOn)
                {
                    EventAggregator.GetEvent<ClearWaterStartRequestEvent>().Publish();
                }
                else
                {
                    EventAggregator.GetEvent<ClearWaterStopRequestEvent>().Publish();
                }
            });

            CoolantCommand = ReactiveCommand.Create(() =>
            {
                if (IsCoolantOn)
                {
                    EventAggregator.GetEvent<CoolantStartRequestEvent>().Publish();
                }
                else
                {
                    EventAggregator.GetEvent<CoolantStopRequestEvent>().Publish();
                }
            });

            AirDamperCommand = ReactiveCommand.Create(() =>
            {
                if (IsAirDamperOn)
                {
                    EventAggregator.GetEvent<AirDamperStartRequestEvent>().Publish();
                }
                else
                {
                    EventAggregator.GetEvent<AirDamperStopRequestEvent>().Publish();
                }
            });

            //LeadScrewCommand = ReactiveCommand.Create(() =>
            //{
            //    ControlCard.leadscrew_comp(IsLeadScrew);
            //});



            OpenWarmUpDialogCommand = ReactiveCommand.Create(() =>
            {
                var parameters = new DialogParameters(); // 如果需要传递参数
                _dialogService.ShowDialog("WarmUpDialogView", parameters, result =>
                {
                    // 这里是对话框关闭后的回调
                    if (result.Result == ButtonResult.OK)
                    {
                        // 处理用户点击 OK 后的逻辑
                    }
                });
            });

            OpenSelfGrindCommand = ReactiveCommand.Create(() =>
               _dialogService.ShowDialog(Names.SelfGrindView));

            ShowKeyboardCommand = ReactiveCommand.Create<TextBox>(tb => KeyboardService.Show(tb));
        }

        private async Task OnMoveToOriginCommand(AxisType axis)
        {
            try
            {
                double targetPos = GetAxisWaitPosition(axis);

                Logs.LogInfo($"轴 {axis} 移动到等待位: {targetPos}");
                await ControlCard.MoveAbsoluteAsync(axis, targetPos);

                
            }
            catch (Exception ex)
            {
                Logs.LogError($"轴 {axis} 移动到等待位失败: {ex.Message}");
                await ControlCard.StopAxisAsync(axis);
            }
        }

        private double GetAxisWaitPosition(AxisType axis)
        {
            var config = SystemConfigManager;

            switch (axis)
            {
                case AxisType.Wheel:
                    return config.WheelAxisParams.等待位;
                case AxisType.Table:
                    return config.TableAxisParams.等待位;
                case AxisType.Dress:
                    return config.DressAxisParams?.等待位 ?? 0;
                case AxisType.OMM:
                    return config.OMMAxisParams?.等待位 ?? 0;
                case AxisType.OutterDoor:
                    return config.OutterDoorAxisParams.等待位;
                case AxisType.InnerWaterDoor:
                    return config.InnerWaterDoorAxisParams.等待位;
                case AxisType.DressTurn:
                    return 0;
                default:
                    Logs.LogWarning($"未知轴类型: {axis}，默认移动到0");
                    return 0;
            }

           

        }
        private async Task OnAllMoveToOriginCommand()
        {
            try
            {
               
                var allAxes = Enum.GetValues(typeof(AxisType)).Cast<AxisType>();

             
                var axesToMove = new List<AxisType>();

           
                foreach (var axis in allAxes)
                {
                    double targetPos = GetAxisWaitPosition(axis);
                   
                    axesToMove.Add(axis);
                }

                if (axesToMove.Count == 0)
                {
                    Logs.LogWarning("没有找到任何可移动的轴");
                    return;
                }

                Logs.LogInfo($"开始将所有轴移动到等待位，共 {axesToMove.Count} 个轴");

             
                var moveTasks = axesToMove.Select(async axis =>
                {
                    try
                    {
                        double targetPos = GetAxisWaitPosition(axis);
                        Logs.LogInfo($"轴 {axis} 开始移动到等待位: {targetPos}");
                        await ControlCard.MoveAbsoluteAsync(axis, targetPos);
                        Logs.LogInfo($"轴 {axis} 已到达等待位");
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"轴 {axis} 移动到等待位失败: {ex.Message}");
                       
                        try
                        {
                            await ControlCard.StopAxisAsync(axis);
                        }
                        catch (Exception stopEx)
                        {
                            Logs.LogError($"停止轴 {axis} 失败: {stopEx.Message}");
                        }
                    }
                });

             
                await Task.WhenAll(moveTasks);

                Logs.LogInfo("所有轴移动到等待位完成");
            }
            catch (Exception ex)
            {
                Logs.LogError($"批量移动轴到等待位时发生异常: {ex.Message}");
              
                try
                {
                    var allAxes = Enum.GetValues(typeof(AxisType)).Cast<AxisType>();
                    var stopTasks = allAxes.Select(axis => ControlCard.StopAxisAsync(axis));
                    await Task.WhenAll(stopTasks);
                }
                catch (Exception stopEx)
                {
                    Logs.LogError($"批量停止轴时发生异常: {stopEx.Message}");
                }
            }
        }

        private async Task ExecuteSpinWheelAsync()
        {
            // 防重入：
            if (IsSpinWheelCommandExecuting) return;
            IsSpinWheelCommandExecuting = true;

            try
            {
                if (IsWheelSpinning)
                {
                   
                    await InventerService.DecelerationStopAsync();
                    IsWheelSpinning = false;
                }
                else
                {
                    // 未转动 -> 执行启动
                   int speed = SpindleRpm > 0 ? SpindleRpm : 1000;
                   await InventerService.SetRPMAsync(speed);
                   await InventerService.RunForwardAsync();
                   IsWheelSpinning = true;
                }
            }
            catch (Exception)
            {
                // 异常回滚：确保状态与实际一致
                if (IsWheelSpinning)
                {
                    await InventerService.FreeStopAsync();
                    IsWheelSpinning = false;
                }
            }
            finally
            {
                IsSpinWheelCommandExecuting = false;
            }
        }

        private async Task ExecuteSpinTableAsync()
        {
         
            if (IsSpinTableCommandExecuting) return;
            IsSpinTableCommandExecuting = true;

            try
            {
                if (IsTableSpinning)
                {

                    await ControlCard.StopAxisAsync(AxisType.Table);
                    IsTableSpinning = false;
                }
                else
                {
                    // 未转动 -> 执行启动
                    int speed = TableTurnRpm > 0 ? TableTurnRpm : 100;
                    ControlCard.SetSpeed(AxisType.Table, speed);
                    await ControlCard.MoveContinueAsync(AxisType.Table,MoveDirection.正向);
             
                    IsTableSpinning = true;
                }
            }
            catch (Exception)
            {
          
                if (IsTableSpinning)
                {
                    await ControlCard.StopAxisAsync(AxisType.Table);
                    IsTableSpinning = false;
                }
            }
            finally
            {
                IsSpinTableCommandExecuting = false;
            }
        }

        private async Task ExecuteDressTurnCommandAsync()
        {

            if (IsDressTurnCommandExecuting) return;
            IsDressTurnCommandExecuting = true;

            try
            {
                if (IsDressTurnSpinning)
                {
                    await ControlCard.StopAxisAsync(AxisType.DressTurn);
                    IsDressTurnSpinning = false;
                }
                else
                {                
                    int speed = DressTurnInputRpm > 0 ? DressTurnInputRpm : 100;
                    ControlCard.SetSpeed(AxisType.DressTurn, speed);
                    await ControlCard.MoveContinueAsync(AxisType.DressTurn, MoveDirection.正向);
                    IsDressTurnSpinning = true;
                }
            }
            catch (Exception)
            {

                if (IsDressTurnSpinning)
                {
                    await ControlCard.StopAxisAsync(AxisType.Table);
                    IsDressTurnSpinning = false;
                }
            }
            finally
            {
                IsDressTurnCommandExecuting = false;
            }
        }
        private async Task TableNextTurnCommandAsync()
        {
            if (IsTableNextTurnCommandExecuting) return;
            IsTableNextTurnCommandExecuting = true;

            try
            {
                var param = SystemConfigManager.TableAxisParams;
                double[] positions =
                {
                    param.等待位,
                    param.壹号正角度,
                    param.壹号负角度,
                    param.贰号正角度,
                    param.贰号负角度,
                    param.叁号正角度,
                    param.叁号负角度
                 };

                double currentPos = ControlCard.GetActualPosition((ushort)AxisType.Table);

              
                int currentIndex = FindNearestIndex(positions, currentPos);

               
                int nextIndex = (currentIndex + 1) % positions.Length;
                double targetPos = positions[nextIndex];

                int speed = GetCurrentJogSpeedForTable();

                ControlCard.SetSpeed(AxisType.Table, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Table, targetPos);

                IsTableNextTurning = true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"手动界面点击TableNext执行失败，原因为{ex}");
                await ControlCard.StopAxisAsync(AxisType.Table);
                IsTableNextTurning = false;
            }
            finally
            {
                IsTableNextTurnCommandExecuting = false;
            }
        }

        private int GetCurrentJogSpeedForTable()
        {
            var tableParam = SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table];
            if (tableParam == null)
            {
                Logs.LogError($"未找到 Table 轴的配置参数，使用默认速度 100");
                return 100;
            }

            switch (CurrentSpeedLevel)
            {
                case SpeedLevel.Low:
                    return (int)tableParam.JogLowSpeed;
                case SpeedLevel.Middle:
                    return (int)tableParam.JogMiddleSpeed;
                case SpeedLevel.High:
                    return (int)tableParam.JogHighSpeed;
                default:
                    return (int)tableParam.JogLowSpeed;
            }
        }

        private int FindNearestIndex(double[] positions, double currentPos)
        {
            int nearest = 0;
            double minDiff = Math.Abs(positions[0] - currentPos);
            for (int i = 1; i < positions.Length; i++)
            {
                double diff = Math.Abs(positions[i] - currentPos);
                if (diff < minDiff)
                {
                    minDiff = diff;
                    nearest = i;
                }
            }
            return nearest;
        }

        private async Task TablePrevTurnCommandAsync()
        {
            if (IsTablePrevTurnCommandExecuting) return;
            IsTablePrevTurnCommandExecuting = true;

            try
            {
 
                var param = SystemConfigManager.TableAxisParams;
                double[] positions =
                {
                    param.等待位,
                    param.壹号正角度,
                    param.壹号负角度,
                    param.贰号正角度,
                    param.贰号负角度,
                    param.叁号正角度,
                    param.叁号负角度
        };

               
                double currentPos = ControlCard.GetActualPosition((ushort)AxisType.Table);

             
                int currentIndex = FindNearestIndex(positions, currentPos);

             
                int prevIndex = (currentIndex - 1 + positions.Length) % positions.Length;
                double targetPos = positions[prevIndex];

                int speed = GetCurrentJogSpeedForTable();
                ControlCard.SetSpeed(AxisType.Table, speed);

                await ControlCard.MoveAbsoluteAsync(AxisType.Table, targetPos);

                IsTablePrevTurning = true; 
            }
            catch (Exception ex)
            {
                Logs.LogError($"手动界面点击TablePrev执行失败，原因为{ex}");
                await ControlCard.StopAxisAsync(AxisType.Table);
                IsTablePrevTurning = false;
            }
            finally
            {
                IsTablePrevTurnCommandExecuting = false;
            }
        }

        private async Task TableHomeTurnCommandAsync()
        {
            if (IsTableHomeTurnCommandExecuting) return;
            IsTableHomeTurnCommandExecuting = true;

            try
            {

                double targetPos = SystemConfigManager.TableAxisParams.等待位;
                          
                int speed = GetCurrentJogSpeedForTable();
                ControlCard.SetSpeed(AxisType.Table, speed);

                await ControlCard.MoveAbsoluteAsync(AxisType.Table, targetPos);

                IsTableHomeTurning = true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"手动界面点击TableHome执行失败，原因为{ex}");
                await ControlCard.StopAxisAsync(AxisType.Table);
                IsTableHomeTurning = false;
            }
            finally
            {
                IsTableHomeTurnCommandExecuting = false;
            }
        }


        private void OnTableServeOffCommand()
        {
            try
            {
                if (!ControlCard.ServoDatas[(ushort)AxisType.Table].IsServoOn)
                {
                    return;
                }
                else
                {
                   ControlCard.AxisEnable(AxisType.Table,false);
                   Logs.LogInfo("手动界面上转台失能按钮被点击");
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"转台失能失败，原因为{ex}");
              
            }
        }

        private async Task OnOutterDoorMoveAsync(string parameter)
        {
            try
            {
                double targetPos = 0;

                if (parameter == "Up")
                {
                    targetPos = SystemConfigManager.OutterDoorAxisParams.等待位;
                }
                else if (parameter == "Down")
                {
                    targetPos = SystemConfigManager.OutterDoorAxisParams.工作位;
                }
                else
                {
                    Logs.LogError($"无效的外门移动参数: {parameter}");
                    return;
                }

                double speed = SystemConfigManager.OutterDoorAxisParams.速度;
                ControlCard.SetSpeed(AxisType.OutterDoor, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.OutterDoor, targetPos);

                if (parameter == "Up")
                {
                    IsOutterDoorOpened = true;
                    IsOutterDoorClosed = false;
                }
                else if (parameter == "Down")
                {
                    IsOutterDoorOpened = false;
                    IsOutterDoorClosed = true;
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"外门移动失败，参数={parameter}，异常={ex}");
                await ControlCard.StopAxisAsync(AxisType.OutterDoor);
               
            }
        }

        private async Task OnInnerDoorMoveAsync(string parameter)
        {
            try
            {
                double targetPos = 0;

                if (parameter == "Up")
                {
                    targetPos = SystemConfigManager.InnerWaterDoorAxisParams.等待位;
                }
                else if (parameter == "Down")
                {
                    targetPos = SystemConfigManager.InnerWaterDoorAxisParams.工作位;
                }
                else
                {
                    Logs.LogError($"无效的外门移动参数: {parameter}");
                    return;
                }

                double speed = SystemConfigManager.InnerWaterDoorAxisParams.速度;
                ControlCard.SetSpeed(AxisType.InnerWaterDoor, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.InnerWaterDoor, targetPos);

                if (parameter == "Up")
                {
                    IsInnerDoorOpened = true;
                    IsInnerDoorClosed = false;
                }
                else if (parameter == "Down")
                {
                    IsInnerDoorOpened = false;
                    IsInnerDoorClosed = true;
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"外门移动失败，参数={parameter}，异常={ex}");
                await ControlCard.StopAxisAsync(AxisType.InnerWaterDoor);

            }
        }

        private void UpdateOutterDoorPositionStatus()
        {
            double currentPos = ControlCard.GetActualPosition((ushort)AxisType.OutterDoor);
            double waitPos = SystemConfigManager.OutterDoorAxisParams.等待位;
            double workPos = SystemConfigManager.OutterDoorAxisParams.工作位;
            const double tolerance = 0.5; // 

            IsOutterDoorOpened = Math.Abs(currentPos - waitPos) < tolerance;
            IsOutterDoorClosed = Math.Abs(currentPos - workPos) < tolerance;
        }

        private void UpdateInnerDoorPositionStatus()
        {
            double currentPos = ControlCard.GetActualPosition((ushort)AxisType.InnerWaterDoor);
            double waitPos = SystemConfigManager.InnerWaterDoorAxisParams.等待位;
            double workPos = SystemConfigManager.InnerWaterDoorAxisParams.工作位;
            const double tolerance = 0.5; // 

            IsInnerDoorOpened = Math.Abs(currentPos - waitPos) < tolerance;
            IsInnerDoorClosed = Math.Abs(currentPos - workPos) < tolerance;
        }



        private void ExecuteVacuum(int channel)
        {
            bool isVacuumed = false;
            switch (channel)
            {
                case 1: isVacuumed = IsChannel1Vacuumed; break;
                case 2: isVacuumed = IsChannel2Vacuumed; break;
                case 3: isVacuumed = IsChannel3Vacuumed; break;
            }

            if (isVacuumed)
            {
                // 已真空 → 破真空
                EventAggregator.GetEvent<VacuumBreakRequestEvent>().Publish(channel);
            }
            else
            {
                // 未真空 → 抽真空
                EventAggregator.GetEvent<VacuumStartRequestEvent>().Publish(channel);
            }
     
        }


        public void Dispose()
        {
            foreach (var controller in _controllers.Values)
                controller.Dispose();

            VacuumStateSubscription?.Dispose();
        }
    }
}
