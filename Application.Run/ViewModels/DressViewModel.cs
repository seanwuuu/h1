using Application.Run.SelfGrind.Models;
using Application.Run.Services;
using Application.Share.Config;
using Application.Share.Models;
using Application.Share.Params;
using Hardware.ControlCard.Base;
using Hardware.Inventer.Base;
using Logger;
using Prism.Events;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
    public class DressViewModel : ReactiveObject, IDisposable
    {
       
       
        public IInventerService InventerService { get; }

        [Reactive]
        public int SpindleRpm { get; set; }


        [Reactive]
        public int SpindleLoad { get; set; }

        #region 一键修刀相关属性
        [Reactive] public double WheelSafePos { get; set; } = 0;
        [Reactive] public double WheelRapidSpeed { get; set; } = 3000;
        [Reactive] public double DressRapidSpeed { get; set; } = 1000;
        [Reactive] public double DressWear { get; set; } = 300;
        [Reactive] public double DressFeedSpeed { get; set; } = 1;
        [Reactive] public double SafetyGap { get; set; } = 20;
        [Reactive] public double WheelRPM { get; set; } = 50;
        [Reactive] public double DressRPM { get; set; } = 30;
        [Reactive] public double LimitWheelZPos { get; set; }
        [Reactive] public double WorkRPM { get; set; } = 20;
        [Reactive] public int SparkOutTime { get; set; } = 5;
        [Reactive] public bool HomingAfterDressing { get; set; } = true;
        [Reactive] public double Dress2StepSpeedPercent { get; set; }
        [Reactive] public double Dress2StepSpeedUmPerSec { get; set; }
        [Reactive] public double WheelTouchPosition { get; set; } = 20000;
        [Reactive] public double DressTouchPosition { get; set; } = 10000;
        #endregion

        #region Set按钮相关
            private CancellationTokenSource _holdCts;
            private DateTime _holdStartTime;
            private bool _isDialogOpen;   // 标记对话框是否打开，避免重复

        // 长按命令
        public ICommand StartHoldCommand { get; }
            public ICommand EndHoldCommand { get; }
        #endregion

        // 命令（仅保留有效命令）
        public ICommand ShowDressDialogCommand { get; }    
        public ICommand SaveConfigCommand { get; }
        public ICommand ReLoadCommand { get; }


        private readonly ISelfDressConfigService DressConfigService;
        private readonly IDialogService _dialogService;

        public string Title { get; set; } = "修刀";

        public IEventAggregator EventAggregator { get; }

        [Reactive] public int DressTurnRpm { get; set; }
        [Reactive] public double DressTurnLoad { get; set; }
        [Reactive] public SpeedLevel CurrentSpeedLevel { get; set; } = SpeedLevel.Low;

        public IControlCard ControlCard { get; }
        public ISystemConfigManager SystemConfigManager { get; }
        private readonly IVirtualKeyboardService KeyboardService;

        public ICommand MoveToOriginCommand { get; }
        public ICommand SetJogLowSpeedCommand { get; }
        public ICommand SetJogMiddleSpeedCommand { get; }
        public ICommand SetJogHighSpeedCommand { get; }
        public ICommand ShowKeyboardCommand { get; }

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

        public DressViewModel(
            IControlCard controlCard,
            ISystemConfigManager systemConfigManager,
            IEventAggregator eventAggregator,
            ISelfDressConfigService dressConfigService,
            IDialogService dialogService,
            IInventerService inventerService,
            IVirtualKeyboardService keyboardService)
        {
            ControlCard = controlCard;
            SystemConfigManager = systemConfigManager;
            KeyboardService = keyboardService;
            EventAggregator = eventAggregator;
            DressConfigService = dressConfigService;
            _dialogService = dialogService;
            InventerService = inventerService;

            // 命令初始化
            SetJogLowSpeedCommand = ReactiveCommand.Create(() => CurrentSpeedLevel = SpeedLevel.Low);
            SetJogMiddleSpeedCommand = ReactiveCommand.Create(() => CurrentSpeedLevel = SpeedLevel.Middle);
            SetJogHighSpeedCommand = ReactiveCommand.Create(() => CurrentSpeedLevel = SpeedLevel.High);

            _controllers = new Dictionary<ManualButtonType, ButtonController>
            {
                [ManualButtonType.WheelUp] = new ButtonController(controlCard, systemConfigManager,
                    () => CurrentSpeedLevel, ManualButtonType.WheelUp, AxisType.Wheel, MoveDirection.负向),
                [ManualButtonType.WheelDown] = new ButtonController(controlCard, systemConfigManager,
                    () => CurrentSpeedLevel, ManualButtonType.WheelDown, AxisType.Wheel, MoveDirection.正向),
                [ManualButtonType.OMMUp] = new ButtonController(controlCard, systemConfigManager,
                    () => CurrentSpeedLevel, ManualButtonType.OMMUp, AxisType.OMM, MoveDirection.负向),
                [ManualButtonType.OMMDown] = new ButtonController(controlCard, systemConfigManager,
                    () => CurrentSpeedLevel, ManualButtonType.OMMDown, AxisType.OMM, MoveDirection.正向),
                [ManualButtonType.DressUp] = new ButtonController(controlCard, systemConfigManager,
                    () => CurrentSpeedLevel, ManualButtonType.DressUp, AxisType.Dress, MoveDirection.正向),
                [ManualButtonType.DressDown] = new ButtonController(controlCard, systemConfigManager,
                    () => CurrentSpeedLevel, ManualButtonType.DressDown, AxisType.Dress, MoveDirection.负向)
            };

            ShowKeyboardCommand = ReactiveCommand.Create<TextBox>(tb => keyboardService.Show(tb));
         
            MoveToOriginCommand = ReactiveCommand.CreateFromTask<AxisType>(OnMoveToOriginCommand);

   
            ShowDressDialogCommand = ReactiveCommand.Create(ShowDressDialog);

            SaveConfigCommand = ReactiveCommand.CreateFromTask(SaveConfigAsync);

            ReLoadCommand = ReactiveCommand.CreateFromTask(InitializeAsync);

            _ = InitializeAsync();

            Observable.Interval(TimeSpan.FromMilliseconds(500))
           .Subscribe(_ => SpindleRpm = InventerService.CurrentRPM);

            Observable.Interval(TimeSpan.FromMilliseconds(500))
               .Subscribe(_ => SpindleLoad = (int)InventerService.OutputTorque);

            Observable.Interval(TimeSpan.FromMilliseconds(100))
               .Subscribe(_ => DressTurnRpm =(int) ControlCard.ServoDatas[(int)AxisType.DressTurn].DisplayVelocity);

            Observable.Interval(TimeSpan.FromMilliseconds(100))
               .Subscribe(_ => DressTurnLoad = (int)ControlCard.ServoDatas[(int)AxisType.DressTurn].DisplayTorque);

            StartHoldCommand = ReactiveCommand.Create(StartHold);
            EndHoldCommand = ReactiveCommand.Create(EndHold);
        }


        public void StartHold()
        {
            if (_isDialogOpen) return;

            _holdStartTime = DateTime.Now;
            _isDialogOpen = true;
            _holdCts = new CancellationTokenSource();

            var parameters = new DialogParameters();
            parameters.Add("CancellationToken", _holdCts.Token);
            parameters.Add("RecordAction", new Action(() =>
            {
              
                WheelTouchPosition = ControlCard.GetActualPosition((ushort)AxisType.Wheel);
                DressTouchPosition = ControlCard.GetActualPosition((ushort)AxisType.Dress);
            }));

            _dialogService.Show(
                nameof(Views.HoldProgressDialogView),
                parameters,
                result =>
                {
                    _holdCts?.Dispose();
                    _holdCts = null;
                    _isDialogOpen = false;
                });
        }

        public  void EndHold()
        {
            if ((DateTime.Now - _holdStartTime).TotalMilliseconds < 200)
                return;

            if (_holdCts != null)
            {
                _holdCts.Cancel();
            }
        }

        public  void ForceCloseHoldDialog()
        {
            try
            {
                foreach (Window win in System.Windows.Application.Current.Windows)
                {
                    if (win.Content is Views.HoldProgressDialogView)
                    {
                        win.DialogResult = false;
                        win.Close();
                        Logs.LogInfo("[DressViewModel] Force closed dialog by Content.");
                        break;
                    }
                 
                    if (win is Prism.Services.Dialogs.DialogWindow dialogWin &&
                        dialogWin.Content is Views.HoldProgressDialogView)
                    {
                        dialogWin.DialogResult = false;
                        dialogWin.Close();
                        Logs.LogInfo("[DressViewModel] Force closed Prism DialogWindow.");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"[DressViewModel] ForceCloseHoldDialog error: {ex}");
            }
        }


        #region 显示修刀进度对话框
        private void ShowDressDialog()
        {
            var parameters = new DialogParameters();
            parameters.Add("GetParams", new Func<DressCompositeStepParameters>(BuildParametersFromUI));

            _dialogService.ShowDialog(
                nameof(Views.SelfDressDialogView),
                parameters,
                result =>
                {
                    // 可选：处理关闭后的逻辑
                }
            );
        }
        #endregion

        #region 配置加载与保存
        private async Task InitializeAsync()
        {
            try
            {
                var config = await DressConfigService.LoadAsync().ConfigureAwait(false);
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    ApplyConfig(config);
                    Logs.LogInfo("[SelfDress] UI initialized successfully.");
                });
            }
            catch (Exception ex)
            {
                Logs.LogError($"[SelfDress] InitializeAsync failed: {ex}");
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    MessageBox.Show($"加载修刀配置失败：{ex.Message}", "初始化错误", MessageBoxButton.OK, MessageBoxImage.Error);
                });
            }
        }

        private void ApplyConfig(DressCompositeStepParameters config)
        {
            if (config == null) return;

            WheelRPM = config.WheelSpeed;
            DressRPM = config.DressTurnSpeed;
            WheelTouchPosition = config.WheelTouchPosition;
            DressFeedSpeed = config.DressSpeed;
            DressTouchPosition = config.DressTouchPosition;
            DressWear = config.DressWear;
            DressRapidSpeed = config.DressRapidSpeed;
            WheelRapidSpeed = config.WheelRapidSpeed;
            SafetyGap = config.SafetyGap;
            SparkOutTime = config.SparkOutTime;
            WheelSafePos = config.WheelBackPosition;
        }

        private async Task SaveConfigAsync()
        {
            try
            {
                var config = BuildParametersFromUI();
                await DressConfigService.SaveAsync(config);
                Logs.LogInfo("[SelfDress] 修刀配置已保存.");
                ShowMessage("修刀配置保存成功！", "提示", MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Logs.LogError($"[SelfDress] 保存配置失败: {ex}");
                ShowMessage($"保存修刀配置失败：{ex.Message}", "保存错误", MessageBoxImage.Error);
            }
        }

        private void ShowMessage(string content, string title, MessageBoxImage icon)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
                MessageBox.Show(content, title, MessageBoxButton.OK, icon));
        }
        #endregion

        #region 轴移动相关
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
                case AxisType.Wheel: return config.WheelAxisParams.等待位;
                case AxisType.Table: return config.TableAxisParams.等待位;
                case AxisType.Dress: return config.DressAxisParams?.等待位 ?? 0;
                case AxisType.OMM: return config.OMMAxisParams?.等待位 ?? 0;
                case AxisType.OutterDoor: return config.OutterDoorAxisParams.等待位;
                case AxisType.InnerWaterDoor: return config.InnerWaterDoorAxisParams.等待位;
                case AxisType.DressTurn: return 0;
                default:
                    Logs.LogWarning($"未知轴类型: {axis}，默认移动到0");
                    return 0;
            }
        }
        #endregion

        #region 构建参数
        private DressCompositeStepParameters BuildParametersFromUI()
        {
            return new DressCompositeStepParameters
            {
                WheelSpeed = WheelRPM,
                DressTurnSpeed = DressRPM,
                WheelTouchPosition = WheelTouchPosition,
                DressRapidSpeed = DressRapidSpeed,
                WheelRapidSpeed = WheelRapidSpeed,
                DressSpeed = DressFeedSpeed,
                DressTouchPosition = DressTouchPosition,
                DressWear = DressWear,
                SafetyGap = SafetyGap,
                SparkOutTime = SparkOutTime,
                WheelBackPosition = WheelSafePos,
                OnCompleted = (success) =>
                {
                    Logs.LogInfo($"修刀执行完成: {(success ? "成功" : "失败")}");
                },
                OnProgress = (stepName, progress) =>
                {
                    Logs.LogInfo($"修刀进度: {stepName} - {progress:F1}%");
                }
            };
        }
        #endregion

        public void Dispose()
        {
            foreach (var controller in _controllers.Values)
                controller.Dispose();
        }
    }
}