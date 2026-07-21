using Application.Share.Config;
using Hardware.ControlCard.Base;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Globalization;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Config.ViewModels
{
    public class ConfigOperationViewModel : ReactiveObject, IDisposable
    {
        private const int TableAxisIndex = (int)AxisType.Table;
        private const short HomedStateMachine = 4;

        private readonly ISystemConfigManager _systemConfigManager;
        private readonly IControlCard _controlCard;
        private readonly CompositeDisposable _disposables = new CompositeDisposable();

        [Reactive] public bool AutoCompensationWithGrinding { get; set; }
        [Reactive] public bool AutoCompensationWithDressing { get; set; }
        [Reactive] public string WheelZAxisSafetyLimitUm { get; set; }
        [Reactive] public string VacuumExhaustTimeMs { get; set; }
        [Reactive] public string VacuumCloseTimeMs { get; set; }
        [Reactive] public string VacuumOffPioDelayTimeMs { get; set; }
        [Reactive] public string HandlerLoadingPositionDeg { get; set; }
        [Reactive] public string HandlerUnloadingPositionDeg { get; set; }
        [Reactive] public string CurrentPositionDeg { get; set; }
        [Reactive] public bool IsTableHomed { get; set; }

        public ICommand ReloadCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand SetLoadingPositionCommand { get; }
        public ICommand SetUnloadingPositionCommand { get; }
        public ICommand MoveLoadingPositionCommand { get; }
        public ICommand MoveUnloadingPositionCommand { get; }

        public ConfigOperationViewModel(
           ISystemConfigManager systemConfigManager,
           IControlCard controlCard)
        {
            _systemConfigManager = systemConfigManager;
            _controlCard = controlCard;

            ReloadCommand = ReactiveCommand.Create(OnReload);
            SaveCommand = ReactiveCommand.Create(OnSave);
            SetLoadingPositionCommand = ReactiveCommand.Create(OnSetLoadingPosition);
            SetUnloadingPositionCommand = ReactiveCommand.Create(OnSetUnloadingPosition);
            MoveLoadingPositionCommand = ReactiveCommand.CreateFromTask(() => OnMovePositionAsync(true));
            MoveUnloadingPositionCommand = ReactiveCommand.CreateFromTask(() => OnMovePositionAsync(false));

            LoadFromConfig();
            RefreshTableStatus();

            Observable.Interval(TimeSpan.FromMilliseconds(333))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ => RefreshTableStatus())
                .DisposeWith(_disposables);
        }

        private void OnReload()
        {
            _systemConfigManager.Load();
            LoadFromConfig();
            RefreshTableStatus();
            Logs.LogInfo("[ConfigOperation] 已从配置文件重新加载");
        }

        private void OnSave()
        {
            var op = _systemConfigManager.OperationConfig;
            op.AutoCompensationWithGrinding = AutoCompensationWithGrinding;
            op.AutoCompensationWithDressing = AutoCompensationWithDressing;

            if (double.TryParse(WheelZAxisSafetyLimitUm, NumberStyles.Float, CultureInfo.InvariantCulture, out var safetyLimit))
                op.WheelZAxisSafetyLimitUm = safetyLimit;
            if (int.TryParse(VacuumExhaustTimeMs, out var exhaustMs))
                op.VacuumExhaustTimeMs = exhaustMs;
            if (int.TryParse(VacuumCloseTimeMs, out var closeMs))
                op.VacuumCloseTimeMs = closeMs;
            if (int.TryParse(VacuumOffPioDelayTimeMs, out var delayMs))
                op.VacuumOffPioDelayTimeMs = delayMs;
            if (double.TryParse(HandlerLoadingPositionDeg, NumberStyles.Float, CultureInfo.InvariantCulture, out var loadPos))
                op.HandlerLoadingPositionDeg = loadPos;
            if (double.TryParse(HandlerUnloadingPositionDeg, NumberStyles.Float, CultureInfo.InvariantCulture, out var unloadPos))
                op.HandlerUnloadingPositionDeg = unloadPos;

            _systemConfigManager.Save();
            Logs.LogInfo("[ConfigOperation] 操作参数已保存");
        }

        private void LoadFromConfig()
        {
            var op = _systemConfigManager.OperationConfig;
            AutoCompensationWithGrinding = op.AutoCompensationWithGrinding;
            AutoCompensationWithDressing = op.AutoCompensationWithDressing;
            WheelZAxisSafetyLimitUm = op.WheelZAxisSafetyLimitUm.ToString(CultureInfo.InvariantCulture);
            VacuumExhaustTimeMs = op.VacuumExhaustTimeMs.ToString(CultureInfo.InvariantCulture);
            VacuumCloseTimeMs = op.VacuumCloseTimeMs.ToString(CultureInfo.InvariantCulture);
            VacuumOffPioDelayTimeMs = op.VacuumOffPioDelayTimeMs.ToString(CultureInfo.InvariantCulture);
            HandlerLoadingPositionDeg = op.HandlerLoadingPositionDeg.ToString("F3", CultureInfo.InvariantCulture);
            HandlerUnloadingPositionDeg = op.HandlerUnloadingPositionDeg.ToString("F3", CultureInfo.InvariantCulture);
        }

        private void OnSetLoadingPosition()
        {
            var pos = _controlCard.GetActualPosition(TableAxisIndex);
            HandlerLoadingPositionDeg = pos.ToString("F3", CultureInfo.InvariantCulture);
            Logs.LogInfo($"[ConfigOperation] 已记录上料位: {HandlerLoadingPositionDeg}");
        }

        private void OnSetUnloadingPosition()
        {
            var pos = _controlCard.GetActualPosition(TableAxisIndex);
            HandlerUnloadingPositionDeg = pos.ToString("F3", CultureInfo.InvariantCulture);
            Logs.LogInfo($"[ConfigOperation] 已记录下料位: {HandlerUnloadingPositionDeg}");
        }

        private async Task OnMovePositionAsync(bool isLoading)
        {
            var text = isLoading ? HandlerLoadingPositionDeg : HandlerUnloadingPositionDeg;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
            {
                Logs.LogError("[ConfigOperation] 目标位置格式无效");
                return;
            }

            var speed = _systemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table]?.RunSpeed ?? 10;
            _controlCard.SetSpeed(AxisType.Table, speed);
            var ok = await _controlCard.MoveAbsoluteAsync(AxisType.Table, target, CancellationToken.None);
            Logs.LogInfo(ok
                ? $"[ConfigOperation] 转台已移动到{(isLoading ? "上料" : "下料")}位 {target:F3}"
                : $"[ConfigOperation] 转台移动到{(isLoading ? "上料" : "下料")}位失败");
        }

        private void RefreshTableStatus()
        {
            if (!_controlCard.Initialized)
            {
                CurrentPositionDeg = "—";
                IsTableHomed = false;
                return;
            }

            var pos = _controlCard.GetActualPosition(TableAxisIndex);
            CurrentPositionDeg = pos.ToString("F3", CultureInfo.InvariantCulture);
            IsTableHomed = _controlCard.GetMachinbeState(AxisType.Table) == HomedStateMachine;
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
