using Application.Recipe.Models;
using Application.Recipe.Services;
using Application.Run.Models;
using Application.Run.Operation.Device;
using Application.Run.Operation.WorkFlow;
using Application.Run.Services;
using Application.Share.Config;
using Application.Share.Login;
using Application.Share.Run.GlobalMode;
using Core.Models;
using Hardware.ControlCard.Base;
using Hardware.Inventer.Base;
using HRT.Bcl.StateMachine;
using Logger;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
    /// <summary>Operation FSM 主流程弹窗：配方编辑、运行监视与启停。</summary>
    public class OperationFsmRunViewModel : ReactiveObject, IDialogAware
    {
        private readonly OperationViewModel _operationViewModel;
        private readonly OperationDevice _operationDevice;
        private readonly IRecipeService _recipeService;
        private readonly IControlCard _controlCard;
        private readonly IInventerService _inventerService;
        private readonly ISystemConfigManager _systemConfigManager;
        private readonly IDialogService _dialogService;
        private readonly ISession _session;

        private RecipeParameter _editParameters;
        private OperationFsmSystemEditSnapshot _systemBaseline;
        private string _selectedGroupName;
        private string _selectedRecipeName;
        private IDisposable _telemetrySubscription;
        private EventHandler<State2DChangedEventArgs<string, string>> _fsmStateChangedHandler;
        private EventHandler<OperationFsmFailEventArgs> _fsmFailHandler;
        private EventHandler _measureAllocationChangedHandler;
        private double? _grind1StartZ;
        private double? _grind2StartZ;
        private double? _grind3StartZ;
        private bool _fsmFailDialogShown;
        private int _displayGrindStage;

        public string Title { get; set; } = "减薄主流程";

        [Reactive] public string CurrentDate { get; set; }
        [Reactive] public string ValidationMessage { get; set; }
        [Reactive] public string ValidationMessageInParens { get; set; }
        [Reactive] public string CurrentPhaseText { get; set; } = "空闲";
        [Reactive] public string CurrentPhaseTextInParens { get; set; } = "（空闲）";
        /// <summary>顶部：主轴下一目标位（随 FSM 与 StagePlans 刷新）。</summary>
        [Reactive] public string NextWheelTargetText { get; set; } = "下一目标位置：—";
        [Reactive] public string RecipeDisplayName { get; set; }

        [Reactive] public double WheelRpmActual { get; set; }
        [Reactive] public double TableRpmActual { get; set; }
        [Reactive] public double WheelOverloadPercent { get; set; }
        [Reactive] public double TableOverloadPercent { get; set; }
        [Reactive] public bool WheelOverloadAlertActive { get; set; }
        [Reactive] public bool TableOverloadAlertActive { get; set; }

        [Reactive] public double Grind1Progress { get; set; }
        [Reactive] public double Grind2Progress { get; set; }
        [Reactive] public double Grind3Progress { get; set; }
        [Reactive] public string Grind1CompleteText { get; set; } = string.Empty;
        [Reactive] public string Grind2CompleteText { get; set; } = string.Empty;
        [Reactive] public string Grind3CompleteText { get; set; } = string.Empty;
        [Reactive] public bool ShowGrindProgress { get; set; } = true;
        [Reactive] public string ActiveGrindLabel { get; set; } = "—";
        [Reactive] public double ActiveGrindProgress { get; set; }
        [Reactive] public string ActiveGrindCompleteText { get; set; } = string.Empty;

        [Reactive] public bool IsRunningSession { get; set; }
        [Reactive] public bool IsPausedSession { get; set; }
        [Reactive] public string PauseButtonText { get; set; } = "暂停";
        [Reactive] public bool CanEditSystemConfig { get; set; }

        public ObservableCollection<OperationFsmRecipeFieldRowViewModel> CommonParameterRows { get; } =
            new ObservableCollection<OperationFsmRecipeFieldRowViewModel>();

        public ObservableCollection<OperationFsmRecipeFieldRowViewModel> Grind1ParameterRows { get; } =
            new ObservableCollection<OperationFsmRecipeFieldRowViewModel>();

        public ObservableCollection<OperationFsmRecipeFieldRowViewModel> Grind2ParameterRows { get; } =
            new ObservableCollection<OperationFsmRecipeFieldRowViewModel>();

        public ObservableCollection<OperationFsmRecipeFieldRowViewModel> Grind3ParameterRows { get; } =
            new ObservableCollection<OperationFsmRecipeFieldRowViewModel>();

        public ObservableCollection<OperationFsmRecipeFieldRowViewModel> DressParameterRows { get; } =
            new ObservableCollection<OperationFsmRecipeFieldRowViewModel>();

        public ObservableCollection<OperationFsmRecipeFieldRowViewModel> AdvancedParameterRows { get; } =
            new ObservableCollection<OperationFsmRecipeFieldRowViewModel>();

        public ObservableCollection<OperationFsmSystemFieldRowViewModel> SystemParameterRows { get; } =
            new ObservableCollection<OperationFsmSystemFieldRowViewModel>();

        public ICommand SaveConfigCommand { get; }
        public ICommand SelectRecipeCommand { get; }
        public ICommand StartCommand { get; }
        public ICommand PauseCommand { get; }
        public ICommand StopCommand { get; }
        public ICommand CloseCommand { get; }

        public event Action<IDialogResult> RequestClose;

        public OperationFsmRunViewModel(
            OperationViewModel operationViewModel,
            OperationDevice operationDevice,
            IRecipeService recipeService,
            IControlCard controlCard,
            IInventerService inventerService,
            ISystemConfigManager systemConfigManager,
            IDialogService dialogService,
            ISession session)
        {
            _operationViewModel = operationViewModel;
            _operationDevice = operationDevice;
            _recipeService = recipeService;
            _controlCard = controlCard;
            _inventerService = inventerService;
            _systemConfigManager = systemConfigManager;
            _dialogService = dialogService;
            _session = session;

            CanEditSystemConfig = (_session?.CurrentUser?.Role ?? 0) > 2;

            CurrentDate = DateTime.Now.ToString("yyyy/MM/dd");

            var canSave = this.WhenAnyValue(x => x.IsRunningSession, x => x.IsPausedSession)
                .Select(tuple => !tuple.Item1 && !tuple.Item2);
            SaveConfigCommand = ReactiveCommand.CreateFromTask(SaveParametersAsync, canSave);

            SelectRecipeCommand = ReactiveCommand.Create(SelectRecipe, canSave);

            var canStart = Observable.Merge(
                    _operationViewModel.WhenAnyValue(x => x.CanStartFsm).Select(_ => Unit.Default),
                    this.WhenAnyValue(x => x.IsPausedSession).Select(_ => Unit.Default))
                .Select(_ => _operationViewModel.CanStartFsm || IsPausedSession);
            StartCommand = ReactiveCommand.CreateFromTask(StartOrResumeAsync, canStart);

            var canPause = this.WhenAnyValue(x => x.IsRunningSession);
            PauseCommand = ReactiveCommand.CreateFromTask(PauseAsync, canPause);

            var canStop = this.WhenAnyValue(x => x.IsRunningSession, x => x.IsPausedSession)
                .Select(tuple => tuple.Item1 || tuple.Item2);
            StopCommand = ReactiveCommand.CreateFromTask(StopAsync, canStop);

            CloseCommand = ReactiveCommand.Create(CloseDialog);

            _operationViewModel.WhenAnyValue(
                    x => x.IsFsmPaused,
                    x => x.PauseButtonText,
                    x => x.IsAutoRunning,
                    x => x.CurrentGlobalMode,
                    x => x.CanStartFsm)
                .Subscribe(_ =>
                {
                    SyncSessionFromOperation();
                    this.RaisePropertyChanged(nameof(IsPausedSession));
                });
        }

        public bool CanCloseDialog()
        {
            StopLiveTelemetry();
            UnsubscribeFsmEvents();
            return true;
        }

        public void OnDialogClosed()
        {
            StopLiveTelemetry();
            UnsubscribeFsmEvents();
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
            if (!_operationViewModel.UseOperationFsm)
            {
                MessageBox.Show("须先在软件配置中启用 Operation FSM 主链。", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                CloseDialog();
                return;
            }

            LoadParametersFromRecipe();
            LoadSystemParametersFromManager();
            RefreshValidation();
            SubscribeFsmEvents();
            StartLiveTelemetry();
            SyncSessionFromOperation();
            UpdateFsmPhaseDisplay();
        }

        private void LoadParametersFromRecipe()
        {
            if (CommonParameterRows.Count == 0)
            {
                InitRecipeRows(CommonParameterRows, OperationFsmRecipeFieldCatalog.CommonFields);
                InitRecipeRows(Grind1ParameterRows, OperationFsmRecipeFieldCatalog.Grind1Fields);
                InitRecipeRows(Grind2ParameterRows, OperationFsmRecipeFieldCatalog.Grind2Fields);
                InitRecipeRows(Grind3ParameterRows, OperationFsmRecipeFieldCatalog.Grind3Fields);
                InitRecipeRows(DressParameterRows, OperationFsmRecipeFieldCatalog.DressFields);
                InitRecipeRows(AdvancedParameterRows, OperationFsmRecipeFieldCatalog.AdvancedFields);
            }

            InitSelectedRecipeFromUsingRecipe();
            var source = _recipeService.UsingRecipe?.Parameters;
            _editParameters = source != null ? new RecipeParameter(source) : new RecipeParameter();
            UpdateRecipeDisplayName();
            RefreshParameterRowValues();
        }

        private static void InitRecipeRows(
            ObservableCollection<OperationFsmRecipeFieldRowViewModel> target,
            System.Collections.Generic.IReadOnlyList<OperationFsmRecipeFieldDescriptor> descriptors)
        {
            foreach (var descriptor in descriptors)
                target.Add(new OperationFsmRecipeFieldRowViewModel(descriptor, string.Empty));
        }

        private void ApplyAllRecipeRowsToParameters(
            RecipeParameter target,
            System.Collections.Generic.List<string> errors)
        {
            ApplyRowsToParameters(target, CommonParameterRows, errors);
            ApplyRowsToParameters(target, Grind1ParameterRows, errors);
            ApplyRowsToParameters(target, Grind2ParameterRows, errors);
            ApplyRowsToParameters(target, Grind3ParameterRows, errors);
            ApplyRowsToParameters(target, DressParameterRows, errors);
        }

        private void RefreshAllRecipeRowValues()
        {
            RefreshRows(CommonParameterRows);
            RefreshRows(Grind1ParameterRows);
            RefreshRows(Grind2ParameterRows);
            RefreshRows(Grind3ParameterRows);
            RefreshRows(DressParameterRows);
            RefreshRows(AdvancedParameterRows);
        }

        private void RefreshRows(ObservableCollection<OperationFsmRecipeFieldRowViewModel> rows)
        {
            foreach (var row in rows)
                row.Value = OperationFsmRecipeParameterMapper.ReadField(_editParameters, row.Descriptor);
        }

        private void LoadSystemParametersFromManager()
        {
            CanEditSystemConfig = (_session?.CurrentUser?.Role ?? 0) > 2;

            if (SystemParameterRows.Count == 0)
            {
                foreach (var descriptor in OperationFsmSystemFieldCatalog.Fields)
                {
                    SystemParameterRows.Add(new OperationFsmSystemFieldRowViewModel(
                        descriptor,
                        string.Empty,
                        !CanEditSystemConfig));
                }
            }
            else
            {
                foreach (var row in SystemParameterRows)
                    row.IsEditorReadOnly = !CanEditSystemConfig;
            }

            _systemBaseline = OperationFsmSystemEditSnapshot.FromManager(_systemConfigManager);
            RefreshSystemRowValues();
        }

        private void RefreshSystemRowValues()
        {
            if (_systemBaseline == null)
                _systemBaseline = OperationFsmSystemEditSnapshot.FromManager(_systemConfigManager);

            var snapshot = _systemBaseline.Clone();
            foreach (var row in SystemParameterRows)
                row.Value = OperationFsmSystemConfigMapper.ReadField(snapshot, row.Descriptor);
        }

        private void InitSelectedRecipeFromUsingRecipe()
        {
            if (TryParseRecipeFullName(_recipeService.UsingRecipe?.RecipeFullName, out var group, out var name))
            {
                _selectedGroupName = group;
                _selectedRecipeName = name;
            }
        }

        private void UpdateRecipeDisplayName()
        {
            RecipeDisplayName = string.IsNullOrEmpty(_selectedGroupName) || string.IsNullOrEmpty(_selectedRecipeName)
                ? "—"
                : $"{_selectedGroupName}/{_selectedRecipeName}";
        }

        private void RefreshParameterRowValues()
        {
            RefreshAllRecipeRowValues();
        }

        private static bool TryParseRecipeFullName(string fullName, out string groupName, out string recipeName)
        {
            groupName = null;
            recipeName = null;
            if (string.IsNullOrEmpty(fullName))
                return false;

            var slash = fullName.IndexOf('/');
            if (slash <= 0 || slash >= fullName.Length - 1)
                return false;

            groupName = fullName.Substring(0, slash);
            recipeName = fullName.Substring(slash + 1);
            return true;
        }

        private void SelectRecipe()
        {
            _dialogService.ShowDialog(Names.RecipeSelectDialogView, new DialogParameters(), async result =>
            {
                if (result.Result != ButtonResult.OK)
                    return;

                var groupName = result.Parameters.GetValue<string>("GroupName");
                var recipeName = result.Parameters.GetValue<string>("RecipeName");
                if (string.IsNullOrWhiteSpace(groupName) || string.IsNullOrWhiteSpace(recipeName))
                    return;

                await ImportRecipeAsync(groupName, recipeName);
            });
        }

        private async Task ImportRecipeAsync(string groupName, string recipeName)
        {
            var rec = await _recipeService.GetRecipeAsync(groupName, recipeName);
            if (rec?.Parameters == null)
            {
                MessageBox.Show(
                    $"读取配方失败：{groupName}/{recipeName}",
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            Application.Recipe.RecipeService.NormalizeWheelWearLimits(rec.Parameters);

            _selectedGroupName = groupName;
            _selectedRecipeName = recipeName;
            _editParameters = new RecipeParameter(rec.Parameters);
            UpdateRecipeDisplayName();
            RefreshParameterRowValues();

            var downloaded = await _recipeService.DownloadFromCurrentRecipeAsync(groupName, recipeName);
            if (!downloaded)
            {
                MessageBox.Show(
                    $"Download 到 UsingRecipe 失败：{groupName}/{recipeName}",
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _recipeService.UsingRecipe.Parameters.UpdateFrom(_editParameters);
            if (_operationViewModel.CurrentGlobalMode == GlobalMode.Idle)
                _operationDevice.RefreshPrmFromConfig();

            RefreshValidation();
            Logs.LogInfo($"[OperationFsmRun] 已导入并 Download 配方 {groupName}/{recipeName}");
        }

        private void RefreshValidation()
        {
            var errors = new System.Collections.Generic.List<string>();
            var hasRecipe = HasSelectedRecipe();

            if (hasRecipe)
            {
                var temp = new RecipeParameter(_editParameters);
                ApplyAllRecipeRowsToParameters(temp, errors);
                ApplyRowsToParameters(temp, AdvancedParameterRows, errors);

                if (errors.Count == 0 && temp.TotalGrindAmount <= temp.SecondWorkWear + temp.ThirdWorkWear)
                    errors.Add("总磨削量须大于二磨+三磨预留");

                if (errors.Count == 0)
                {
                    foreach (var speedField in new[]
                    {
                        ("一磨进给速度", temp.FirstFeedSpeed),
                        ("二磨进给速度", temp.SecondFeedSpeed),
                        ("三磨进给速度", temp.ThirdFeedSpeed),
                        ("退刀速度", temp.EscapeCutSpeed),
                        ("一磨安全速度", temp.FirstSafetyGapSpeed),
                        ("二磨安全速度", temp.SecondSafetyGapSpeed),
                        ("三磨安全速度", temp.ThirdSafetyGapSpeed)
                    })
                    {
                        if (speedField.Item2 <= 0)
                            errors.Add($"{speedField.Item1} 须大于 0");
                    }
                }
            }

            CollectSystemValidationErrors(errors);

            ValidationMessage = errors.FirstOrDefault();
            ValidationMessageInParens = string.IsNullOrEmpty(ValidationMessage)
                ? string.Empty
                : $"（{ValidationMessage}）";
        }

        private void CollectSystemValidationErrors(System.Collections.Generic.List<string> errors)
        {
            if (!TryBuildSystemSnapshotFromRows(out var systemSnapshot, out var systemError))
            {
                errors.Add(systemError);
                return;
            }

            ValidateSystemSnapshot(systemSnapshot, errors);
        }

        private static void ValidateSystemSnapshot(
            OperationFsmSystemEditSnapshot snapshot,
            System.Collections.Generic.List<string> errors)
        {
            if (snapshot.ZAxisTableTouchPosition <= 0)
                errors.Add("Z轴触台面位置 须大于 0");
            if (snapshot.DressTouchPosition <= 0)
                errors.Add("修刀触点(系统) 须大于 0");
            if (snapshot.DressWheelPosition <= 0)
                errors.Add("修刀 Wheel 位 须大于 0");
        }

        private bool TryBuildSystemSnapshotFromRows(out OperationFsmSystemEditSnapshot snapshot, out string error)
        {
            snapshot = _systemBaseline?.Clone() ?? OperationFsmSystemEditSnapshot.FromManager(_systemConfigManager);
            var errors = new System.Collections.Generic.List<string>();

            foreach (var row in SystemParameterRows)
            {
                if (!OperationFsmSystemConfigMapper.TryWriteField(snapshot, row.Descriptor, row.Value, out var rowError))
                    errors.Add(rowError);
            }

            if (errors.Count > 0)
            {
                error = errors[0];
                return false;
            }

            if (GetEffectiveDressTurnSpeed(snapshot) <= 0)
            {
                error = "修刀磨刀石有效转速须大于 0（填写 RPM 或配置轴卡 DressTurn RunSpeed）";
                return false;
            }

            error = null;
            return true;
        }

        private double GetEffectiveDressTurnSpeed(OperationFsmSystemEditSnapshot snapshot)
        {
            if (snapshot != null && snapshot.DressTurnSpeed > 0)
                return snapshot.DressTurnSpeed;

            return _systemConfigManager.ControlCardConfig?.ControlCardParameter?[AxisType.DressTurn]?.RunSpeed ?? 0;
        }

        private bool HasSystemChanges()
        {
            if (!TryBuildSystemSnapshotFromRows(out var built, out _))
                return false;

            var baseline = _systemBaseline ?? OperationFsmSystemEditSnapshot.FromManager(_systemConfigManager);
            return !baseline.ValueEquals(built);
        }

        private bool HasSelectedRecipe()
        {
            return !string.IsNullOrEmpty(_selectedGroupName) && !string.IsNullOrEmpty(_selectedRecipeName);
        }

        private bool ConfirmSystemChangesIfNeeded(bool forStart)
        {
            if (!HasSystemChanges())
                return true;

            if (!CanEditSystemConfig)
            {
                MessageBox.Show(
                    "系统标定已变更但当前账号无编辑权限，请工程师登录后保存。",
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            var action = forStart ? "开始" : "存储";
            var result = MessageBox.Show(
                $"机床标定（SystemConfig）有变更，{action} 将写入全局配置并影响后续所有配方。\n是否继续？",
                Title,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            return result == MessageBoxResult.Yes;
        }

        private static void ApplyRowsToParameters(
            RecipeParameter target,
            ObservableCollection<OperationFsmRecipeFieldRowViewModel> rows,
            System.Collections.Generic.List<string> errors)
        {
            foreach (var row in rows)
            {
                if (!OperationFsmRecipeParameterMapper.TryWriteField(target, row.Descriptor, row.Value, out var error))
                    errors.Add(error);
            }
        }

        private async Task SaveParametersAsync()
        {
            if (!await PersistAllAsync(showSuccessMessage: true, forStart: false))
                return;
        }

        /// <summary>将配方与系统标定写入 JSON；系统先于配方落盘。</summary>
        private async Task<bool> PersistAllAsync(bool showSuccessMessage, bool forStart)
        {
            if (forStart && !HasSelectedRecipe())
            {
                MessageBox.Show("请先选择配方。", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            RefreshValidation();
            if (!string.IsNullOrEmpty(ValidationMessage))
            {
                MessageBox.Show(ValidationMessage, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (!ConfirmSystemChangesIfNeeded(forStart))
                return false;

            if (!TryBuildSystemSnapshotFromRows(out var systemBuilt, out var systemBuildError))
            {
                MessageBox.Show(systemBuildError, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            var systemChanged = HasSystemChanges();
            if (systemChanged)
            {
                if (!PersistSystemConfig(systemBuilt, out var systemPersistError))
                {
                    MessageBox.Show(systemPersistError, Title, MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }
            }

            var hasRecipe = HasSelectedRecipe();
            if (hasRecipe)
            {
                if (!await PersistRecipeAsync(showSuccessMessage: showSuccessMessage && !systemChanged, forStart: forStart))
                    return false;
            }
            else if (forStart)
            {
                MessageBox.Show("请先选择配方。", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            RefreshValidation();

            if (showSuccessMessage)
            {
                var msg = hasRecipe
                    ? "存储成功：配方 JSON 与系统标定已更新。"
                    : "存储成功：系统标定已更新。";
                MessageBox.Show(msg, Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }

            return true;
        }

        private bool PersistSystemConfig(OperationFsmSystemEditSnapshot snapshot, out string error)
        {
            error = null;
            var before = OperationFsmSystemEditSnapshot.FromManager(_systemConfigManager);
            snapshot.ApplyToManager(_systemConfigManager);

            try
            {
                _systemConfigManager.Save();
            }
            catch (System.Exception ex)
            {
                error = $"写入 SystemConfig 失败: {ex.Message}";
                before.ApplyToManager(_systemConfigManager);
                Logs.LogError($"[OperationFsmRun] SystemConfig 写盘失败: {ex.Message}");
                return false;
            }

            _systemBaseline = snapshot.Clone();
            Logs.LogInfo(
                $"[OperationFsmRun] 已存储 SystemConfig Z触台 {before.ZAxisTableTouchPosition:F1}->{snapshot.ZAxisTableTouchPosition:F1} " +
                $"DressTouch {before.DressTouchPosition:F1}->{snapshot.DressTouchPosition:F1} " +
                $"DressWheel {before.DressWheelPosition:F1}->{snapshot.DressWheelPosition:F1} " +
                $"DressTurn {before.DressTurnSpeed:F1}->{snapshot.DressTurnSpeed:F1} effective={GetEffectiveDressTurnSpeed(snapshot):F0}");
            return true;
        }

        /// <summary>将表单写入选中配方 JSON，并同步 UsingRecipe 与 Prm。</summary>
        private async Task<bool> PersistRecipeAsync(bool showSuccessMessage, bool forStart)
        {
            if (!TryBuildParametersFromRows(out var built, out var buildError))
            {
                MessageBox.Show(buildError, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            foreach (var speedField in new[]
            {
                ("一磨进给速度", built.FirstFeedSpeed),
                ("二磨进给速度", built.SecondFeedSpeed),
                ("三磨进给速度", built.ThirdFeedSpeed),
                ("退刀速度", built.EscapeCutSpeed),
                ("一磨安全速度", built.FirstSafetyGapSpeed),
                ("二磨安全速度", built.SecondSafetyGapSpeed),
                ("三磨安全速度", built.ThirdSafetyGapSpeed)
            })
            {
                if (speedField.Item2 <= 0)
                {
                    MessageBox.Show($"{speedField.Item1} 须大于 0", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
            }

            if (built.TotalGrindAmount <= built.SecondWorkWear + built.ThirdWorkWear)
            {
                MessageBox.Show("总磨削量须大于二磨+三磨预留", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            _editParameters.UpdateFrom(built);

            var rec = await _recipeService.GetRecipeAsync(_selectedGroupName, _selectedRecipeName);
            if (rec == null)
            {
                MessageBox.Show("读取配方文件失败。", Title, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            rec.Parameters.UpdateFrom(_editParameters);
            var ok = await _recipeService.UpdateRecipeAsync(_selectedGroupName, _selectedRecipeName, rec);
            if (!ok)
            {
                MessageBox.Show("写入配方 JSON 失败。", Title, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            await _recipeService.DownloadFromCurrentRecipeAsync(_selectedGroupName, _selectedRecipeName);
            _recipeService.UsingRecipe.Parameters.UpdateFrom(_editParameters);

            if (_operationViewModel.CurrentGlobalMode == GlobalMode.Idle)
                _operationDevice.RefreshPrmFromConfig();

            Logs.LogInfo(
                $"[OperationFsmRun] 已存储 recipe={_selectedGroupName}/{_selectedRecipeName} " +
                $"TotalGrind={_editParameters.TotalGrindAmount:F1} Feed1={_editParameters.FirstFeedSpeed:F1}");

            if (forStart)
                Logs.LogInfo($"[OperationFsmRun] 开始：已落盘 JSON recipe={_selectedGroupName}/{_selectedRecipeName}");

            return true;
        }

        private async Task StartOrResumeAsync()
        {
            if (_operationViewModel.IsFsmPaused)
            {
                await _operationViewModel.ToggleFsmPauseAsync();
                SyncSessionFromOperation();
                return;
            }

            if (!await PersistAllAsync(showSuccessMessage: false, forStart: true))
                return;

            ResetGrindProgress();
            await _operationViewModel.StartFsmFromUiAsync();
            SyncSessionFromOperation();
        }

        private bool TryBuildParametersFromRows(out RecipeParameter parameters, out string error)
        {
            parameters = new RecipeParameter(_editParameters);
            var errors = new System.Collections.Generic.List<string>();
            ApplyAllRecipeRowsToParameters(parameters, errors);
            ApplyRowsToParameters(parameters, AdvancedParameterRows, errors);

            if (errors.Count > 0)
            {
                error = string.Join("\n", errors);
                return false;
            }

            if (parameters.TotalGrindAmount <= parameters.SecondWorkWear + parameters.ThirdWorkWear)
            {
                error = "总磨削量须大于二磨+三磨预留";
                return false;
            }

            error = null;
            return true;
        }

        private Task PauseAsync()
        {
            if (!IsRunningSession)
                return Task.CompletedTask;

            return _operationViewModel.ToggleFsmPauseAsync().ContinueWith(
                _ => RxApp.MainThreadScheduler.Schedule(SyncSessionFromOperation),
                TaskScheduler.Default);
        }

        private async Task StopAsync()
        {
            await _operationViewModel.StopFsmFromUiAsync();
            SyncSessionFromOperation();
        }

        private void CloseDialog()
        {
            StopLiveTelemetry();
            UnsubscribeFsmEvents();
            RequestClose?.Invoke(new DialogResult(ButtonResult.OK));
        }

        private void SyncSessionFromOperation()
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                var mode = _operationViewModel.CurrentGlobalMode;
                IsRunningSession = mode == GlobalMode.Auto
                    && _operationViewModel.IsAutoRunning
                    && !_operationViewModel.IsFsmPaused;
                IsPausedSession = mode == GlobalMode.Auto && _operationViewModel.IsFsmPaused;
                PauseButtonText = _operationViewModel.PauseButtonText;
                ShowGrindProgress = !_systemConfigManager.SoftwareConfig.IsHandwareDemoPlatForm;
            });
        }

        private void SubscribeFsmEvents()
        {
            UnsubscribeFsmEvents();
            var fsm = _operationDevice.Fsm;
            if (fsm == null)
                return;

            _fsmStateChangedHandler = (_, __) =>
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    UpdateFsmPhaseDisplay();
                    HandleGrindStateTransition();
                });
            fsm.OnStateChanged += _fsmStateChangedHandler;

            _fsmFailHandler = (_, e) =>
                RxApp.MainThreadScheduler.Schedule(() => OnFsmChainFailed(e));
            _operationDevice.FsmChainFailed += _fsmFailHandler;

            _measureAllocationChangedHandler = (_, __) =>
                RxApp.MainThreadScheduler.Schedule(UpdateNextWheelTargetDisplay);
            _operationDevice.MeasureAllocationChanged += _measureAllocationChangedHandler;
        }

        private void UnsubscribeFsmEvents()
        {
            if (_fsmStateChangedHandler != null && _operationDevice.Fsm != null)
                _operationDevice.Fsm.OnStateChanged -= _fsmStateChangedHandler;
            _fsmStateChangedHandler = null;

            if (_fsmFailHandler != null)
                _operationDevice.FsmChainFailed -= _fsmFailHandler;
            _fsmFailHandler = null;

            if (_measureAllocationChangedHandler != null)
                _operationDevice.MeasureAllocationChanged -= _measureAllocationChangedHandler;
            _measureAllocationChangedHandler = null;
        }

        private void OnFsmChainFailed(OperationFsmFailEventArgs e)
        {
            if (_fsmFailDialogShown)
                return;
            _fsmFailDialogShown = true;

            MessageBox.Show(
                $"位置：{e.MainState}.{e.SubState}\n详情：{e.Message}",
                "Operation 主链失败",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            SyncSessionFromOperation();
        }

        private void UpdateFsmPhaseDisplay()
        {
            var fsm = _operationDevice.Fsm;
            if (fsm == null)
            {
                CurrentPhaseText = "空闲";
                CurrentPhaseTextInParens = "（空闲）";
                NextWheelTargetText = "下一目标位置：—";
                return;
            }

            var text = OperationFsmStateDisplayMapper.Map(fsm.CurrentMainState, fsm.CurrentState);
            CurrentPhaseText = text;
            CurrentPhaseTextInParens = $"（{text}）";
            UpdateNextWheelTargetDisplay();
        }

        /// <summary>根据 FSM 阶段与 MeasureContext.StagePlans 刷新顶部下一目标位文案。</summary>
        private void UpdateNextWheelTargetDisplay()
        {
            var fsm = _operationDevice.Fsm;
            if (fsm == null)
            {
                NextWheelTargetText = "下一目标位置：—";
                return;
            }

            var stageLabel = OperationFsmStageMapper.MapToStageLabel(fsm.CurrentMainState, fsm.CurrentState);
            if (string.IsNullOrEmpty(stageLabel)
                || !OperationFsmStageMapper.TryResolveWheelTargetZ(
                    _operationDevice.MeasureContext,
                    _systemConfigManager.WheelAxisParams,
                    stageLabel,
                    out var zUm))
            {
                NextWheelTargetText = "下一目标位置：—";
                return;
            }

            var name = OperationFsmStageMapper.FormatStageDisplayName(stageLabel);
            NextWheelTargetText = $"下一目标位置：{name}【{zUm:F0}】";
        }

        private void HandleGrindStateTransition()
        {
            var fsm = _operationDevice.Fsm;
            if (fsm == null)
                return;

            var main = fsm.CurrentMainState;
            var sub = fsm.CurrentState;
            if (main == "1stGrind" && sub == "Wheel进给FirstZ")
            {
                _displayGrindStage = 1;
                _grind1StartZ = GetWheelPositionUm();
                Grind1Progress = 0;
                Grind1CompleteText = string.Empty;
            }
            else if (main == "2ndGrind" && sub == "进给")
            {
                _displayGrindStage = 2;
                _grind2StartZ = GetWheelPositionUm();
                Grind2Progress = 0;
                Grind2CompleteText = string.Empty;
            }
            else if (main == "3rdGrind" && sub == "进给")
            {
                _displayGrindStage = 3;
                _grind3StartZ = GetWheelPositionUm();
                Grind3Progress = 0;
                Grind3CompleteText = string.Empty;
            }
            else if (main == "1stGrind" && sub == "完成")
            {
                Grind1Progress = 100;
                Grind1CompleteText = "完成";
            }
            else if (main == "2ndGrind" && sub == "完成")
            {
                Grind2Progress = 100;
                Grind2CompleteText = "完成";
            }
            else if (main == "3rdGrind" && sub == "完成")
            {
                Grind3Progress = 100;
                Grind3CompleteText = "完成";
            }

            UpdateActiveGrindDisplay();
        }

        private void UpdateActiveGrindDisplay()
        {
            switch (_displayGrindStage)
            {
                case 1:
                    ActiveGrindLabel = "一磨";
                    ActiveGrindProgress = Grind1Progress;
                    ActiveGrindCompleteText = Grind1CompleteText;
                    break;
                case 2:
                    ActiveGrindLabel = "二磨";
                    ActiveGrindProgress = Grind2Progress;
                    ActiveGrindCompleteText = Grind2CompleteText;
                    break;
                case 3:
                    ActiveGrindLabel = "三磨";
                    ActiveGrindProgress = Grind3Progress;
                    ActiveGrindCompleteText = Grind3CompleteText;
                    break;
                default:
                    ActiveGrindLabel = "—";
                    ActiveGrindProgress = 0;
                    ActiveGrindCompleteText = string.Empty;
                    break;
            }
        }

        private void ResetGrindProgress()
        {
            _displayGrindStage = 0;
            _grind1StartZ = null;
            _grind2StartZ = null;
            _grind3StartZ = null;
            Grind1Progress = 0;
            Grind2Progress = 0;
            Grind3Progress = 0;
            Grind1CompleteText = string.Empty;
            Grind2CompleteText = string.Empty;
            Grind3CompleteText = string.Empty;
            _fsmFailDialogShown = false;
            UpdateActiveGrindDisplay();
            UpdateNextWheelTargetDisplay();
        }

        private void StartLiveTelemetry()
        {
            StopLiveTelemetry();
            _telemetrySubscription = Observable.Interval(TimeSpan.FromMilliseconds(200))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ =>
                {
                    UpdateLiveTelemetry();
                    UpdateGrindProgress();
                });
        }

        private void StopLiveTelemetry()
        {
            _telemetrySubscription?.Dispose();
            _telemetrySubscription = null;
        }

        private void UpdateLiveTelemetry()
        {
            if (!_controlCard.Initialized)
                return;

            if (IsPausedSession)
                return;

            WheelRpmActual = InventerFrequencyToWheelRpm(_inventerService.CurrentFrequency);

            if (_controlCard.ServoDatas.Count > (int)AxisType.Table)
            {
                TableRpmActual = _controlCard.ServoDatas[(int)AxisType.Table].ActualVelocity;
                TableOverloadPercent = _controlCard.ServoDatas[(int)AxisType.Table].ActualTorque;
            }

            WheelOverloadPercent = _inventerService.OutputTorque;
        }

        private void UpdateGrindProgress()
        {
            if (!ShowGrindProgress || IsPausedSession)
                return;

            var ctx = _operationDevice.MeasureContext;
            if (ctx == null || !ctx.PreallocationDone)
                return;

            var wheelPos = GetWheelPositionUm();
            UpdateSingleGrindProgress(1, _grind1StartZ, ctx.FirstZ, wheelPos, v => Grind1Progress = v);
            UpdateSingleGrindProgress(2, _grind2StartZ, ctx.SecondZ, wheelPos, v => Grind2Progress = v);
            UpdateSingleGrindProgress(3, _grind3StartZ, ctx.ThirdZ, wheelPos, v => Grind3Progress = v);
            UpdateActiveGrindDisplay();
        }

        private static void UpdateSingleGrindProgress(
            int stage,
            double? startZ,
            double targetZ,
            double wheelPos,
            Action<double> setter)
        {
            if (!startZ.HasValue || targetZ <= 0)
                return;

            var delta = targetZ - startZ.Value;
            if (Math.Abs(delta) < 0.001)
                return;

            var progress = (wheelPos - startZ.Value) / delta * 100.0;
            if (progress < 0)
                progress = 0;
            if (progress > 100)
                progress = 100;
            setter(progress);
        }

        private double GetWheelPositionUm()
        {
            return _controlCard.GetActualPosition((ushort)AxisType.Wheel);
        }

        private static double InventerFrequencyToWheelRpm(double frequencyHz)
        {
            return frequencyHz / 0.04;
        }
    }
}
