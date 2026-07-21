using Application.Recipe.Models;
using Application.Recipe.Services;
using Application.Run.Services;
using Application.Share.Config;
using Core.Models;
using Hardware.ControlCard.Base;
using Logger;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;


namespace Application.Run.ViewModels
{
    public class RecipeViewModel : ReactiveObject, IDisposable
    {


        #region Set按钮相关
        private CancellationTokenSource _holdCts;
        private DateTime _holdStartTime;
        private bool _isDialogOpen;   // 标记对话框是否打开，避免重复
        private bool _isLoading;
        private readonly ISystemConfigManager _systemConfigManager;

        [Reactive] public double ZAxisTableTouchPosition { get; set; } = 80826;

        // 长按命令
        public ICommand StartHoldCommand { get; }
        public ICommand EndHoldCommand { get; }
        #endregion

        public IControlCard ControlCard { get; }

        private readonly IRecipeService _recipeService;

        private readonly IVirtualKeyboardService KeyboardService;

        private readonly CompositeDisposable _disposables = new CompositeDisposable();

        public RecipeParameter UsingRecipeParameter => _recipeService.UsingRecipe.Parameters;

        [Reactive]
        public string UsingRecipeFullName { get; set; }

        public ObservableCollection<RecipeTreeNode> TreeRoots { get; } = new ObservableCollection<RecipeTreeNode>();

        [Reactive] public RecipeTreeNode SelectedNode { get; set; }
        [Reactive] public Rec CurrentRecipe { get; set; }
        [Reactive] public string NewRecipeName { get; set; }
        [Reactive] public string NewGroupName { get; set; }
        [Reactive] public string CopyRecipeName { get; set; }
        [Reactive] public bool IsBusy { get; set; }
        [Reactive] public string ErrorMessage { get; set; }
        [Reactive] public bool HasError { get; set; }

        public ReactiveCommand<Unit, Unit> LoadCommand { get; }
        public ReactiveCommand<Unit, Unit> RefreshCommand { get; }
        public ReactiveCommand<Unit, Unit> NewRecipeCommand { get; }
        public ReactiveCommand<Unit, Unit> CopyRecipeCommand { get; }
        public ReactiveCommand<Unit, Unit> DeleteRecipeCommand { get; }
        public ReactiveCommand<Unit, Unit> NewGroupCommand { get; }
        public ReactiveCommand<Unit, Unit> DeleteGroupCommand { get; }
        public ReactiveCommand<Unit, Unit> SaveRecipeCommand { get; }
        public ReactiveCommand<Unit, Unit> ResetWheelWearCommand { get; }

        // ========== 新增：Upload/Download 命令 ==========
        public ReactiveCommand<Unit, Unit> UploadCommand { get; }
        public ReactiveCommand<Unit, Unit> DownloadCommand { get; }

        public ICommand ShowKeyboardCommand { get; }

        private readonly IDialogService _dialogService;

        public RecipeViewModel(IRecipeService recipeService,
                                IControlCard controlCard,
                                IDialogService dialogService,
                                ISystemConfigManager systemConfigManager,
                                IVirtualKeyboardService keyboardService)
        {
            _recipeService = recipeService;
            KeyboardService = keyboardService;
            _dialogService = dialogService;
            ControlCard = controlCard;
            _systemConfigManager = systemConfigManager;
            LoadCommand = ReactiveCommand.CreateFromTask(LoadAsync);
            RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
            NewRecipeCommand = ReactiveCommand.CreateFromTask(NewRecipeAsync);
            CopyRecipeCommand = ReactiveCommand.CreateFromTask(CopyRecipeAsync);
            DeleteRecipeCommand = ReactiveCommand.CreateFromTask(DeleteRecipeAsync);
            NewGroupCommand = ReactiveCommand.CreateFromTask(NewGroupAsync);
            DeleteGroupCommand = ReactiveCommand.CreateFromTask(DeleteGroupAsync);
            SaveRecipeCommand = ReactiveCommand.CreateFromTask(SaveRecipeAsync);
            ResetWheelWearCommand = ReactiveCommand.CreateFromTask(ResetWheelWearAsync);
          
            UploadCommand = ReactiveCommand.CreateFromTask(UploadAsync);
            DownloadCommand = ReactiveCommand.CreateFromTask(DownloadAsync);

            // 监听服务参数变化并通知UI
            this.WhenAnyValue(x => x._recipeService.UsingRecipe.Parameters)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(UsingRecipeParameter)))
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x._recipeService.UsingRecipe.RecipeFullName)
                .Subscribe(fullName =>
                {
                    UsingRecipeFullName = fullName ?? "";
                })
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.ZAxisTableTouchPosition)
            .Skip(1) // 跳过初始值，避免在设置初始值时触发
            .Subscribe(value =>
            {
                _systemConfigManager.SoftwareConfig.Z_AxisTableTouchPosition = value;
                Logs.LogInfo($"[Recipe] ZAxisTableTouchPosition updated to {value}");
            });

            // 异常处理
            var commands = new[] { LoadCommand, RefreshCommand, NewRecipeCommand, CopyRecipeCommand,
                                   DeleteRecipeCommand, NewGroupCommand, DeleteGroupCommand, SaveRecipeCommand };
            foreach (var cmd in commands)
            {
                cmd.ThrownExceptions
                    .ObserveOn(RxApp.MainThreadScheduler)
                    .Subscribe(ex =>
                    {
                        ErrorMessage = ex.Message;
                        HasError = true;
                        Observable.Timer(TimeSpan.FromSeconds(5))
                            .Subscribe(_ => { HasError = false; ErrorMessage = null; })
                            .DisposeWith(_disposables);
                    })
                    .DisposeWith(_disposables);
            }

            // 选中节点变化时加载配方；await 后必须回 UI 线程赋值，避免工控机 Recipe ID/参数空白
            this.WhenAnyValue(x => x.SelectedNode)
                .Where(node => node?.NodeType == "Recipe")
                .Subscribe(async node =>
                {
                    if (node == null)
                    {
                        await InvokeOnUiAsync(() => CurrentRecipe = null);
                        return;
                    }

                    await InvokeOnUiAsync(() => IsBusy = true);
                    try
                    {
                        Logs.LogInfo($"[Recipe] 点选配方: Group={node.GroupName}, Name={node.RecipeName}, FullPath={node.FullPath}");
                        var recipe = await _recipeService.GetRecipeAsync(node.GroupName, node.RecipeName);
                        await InvokeOnUiAsync(() => ApplyLoadedRecipe(recipe));
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"[Recipe] 点选加载异常: {ex}");
                    }
                    finally
                    {
                        await InvokeOnUiAsync(() => IsBusy = false);
                    }
                })
                .DisposeWith(_disposables);

            LoadCommand.Execute().Subscribe();

            ShowKeyboardCommand = ReactiveCommand.Create<TextBox>(tb => KeyboardService.Show(tb));

            StartHoldCommand = ReactiveCommand.Create(StartHold);

            EndHoldCommand = ReactiveCommand.Create(EndHold);

            LoadConfig();

            this.WhenAnyValue(x => x.ZAxisTableTouchPosition)
           .Skip(1)
           .Subscribe( value =>
           {
               if (_isLoading) return; // 加载时跳过保存

               _systemConfigManager.SoftwareConfig.Z_AxisTableTouchPosition = value;
                _systemConfigManager.Save();
               Logs.LogInfo($"[SelfDress] ZAxisTableTouchPosition saved: {value}");
           });


        }

        private void LoadConfig()
        {
            _isLoading = true;
            ZAxisTableTouchPosition = _systemConfigManager.SoftwareConfig.Z_AxisTableTouchPosition;
            _isLoading = false;
        }


        private IObservable<bool> CanExecuteNewRecipe =>
            this.WhenAnyValue(x => x.SelectedNode, x => x.NewRecipeName,
                (node, name) => node?.NodeType == "Group" && !string.IsNullOrWhiteSpace(name));

        private IObservable<bool> CanExecuteCopyRecipe =>
            this.WhenAnyValue(x => x.SelectedNode, x => x.CopyRecipeName,
                (node, name) => node?.NodeType == "Recipe" && !string.IsNullOrWhiteSpace(name));

        private IObservable<bool> CanExecuteDeleteRecipe =>
            this.WhenAnyValue(x => x.SelectedNode,
                node => node?.NodeType == "Recipe");

        private IObservable<bool> CanExecuteNewGroup =>
            this.WhenAnyValue(x => x.NewGroupName,
                name => !string.IsNullOrWhiteSpace(name));

        private IObservable<bool> CanExecuteDeleteGroup =>
            this.WhenAnyValue(x => x.SelectedNode,
                node => node?.NodeType == "Group");

        private IObservable<bool> CanExecuteSaveRecipe =>
            this.WhenAnyValue(x => x.CurrentRecipe, x => x.SelectedNode,
                (recipe, node) => recipe != null && node?.NodeType == "Recipe");

        private async Task LoadAsync()
        {
            IsBusy = true;
            try
            {
                await _recipeService.LoadAsync();
                BuildTree();
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RefreshAsync()
        {
            await LoadAsync();
        }

  
        private void BuildTree()
        {
            var groups = _recipeService.GetTreeData();
            TreeRoots.Clear();
            foreach (var group in groups)
            {
                TreeRoots.Add(group);
            }
        }

        private async Task NewRecipeAsync()
        {
            if (SelectedNode?.NodeType != "Group" || string.IsNullOrWhiteSpace(NewRecipeName)) return;

            IsBusy = true;
            try
            {
                var newRecipe = await _recipeService.CreateRecipeAsync(SelectedNode.Name, NewRecipeName);
                if (newRecipe != null)
                {
                    BuildTree();
                    NewRecipeName = null;
                }
                else
                {
                    ErrorMessage = "配方已存在";
                    HasError = true;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task CopyRecipeAsync()
        {
            if (SelectedNode?.NodeType != "Recipe" || string.IsNullOrWhiteSpace(CopyRecipeName)) return;

            IsBusy = true;
            try
            {
                var success = await _recipeService.CopyRecipeAsync(
                    SelectedNode.GroupName, SelectedNode.RecipeName,
                    SelectedNode.GroupName, CopyRecipeName);
                if (success)
                {
                    BuildTree();
                    CopyRecipeName = null;
                }
                else
                {
                    ErrorMessage = "复制失败，配方可能已存在";
                    HasError = true;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task DeleteRecipeAsync()
        {
            if (SelectedNode?.NodeType != "Recipe") return;

            IsBusy = true;
            try
            {
                await _recipeService.DeleteRecipeAsync(SelectedNode.GroupName, SelectedNode.RecipeName);
                BuildTree();
                if (CurrentRecipe?.Name == SelectedNode.RecipeName)
                {
                    CurrentRecipe = null;
                }
                SelectedNode = null;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task NewGroupAsync()
        {
            if (string.IsNullOrWhiteSpace(NewGroupName)) return;

            IsBusy = true;
            try
            {
                var success = await _recipeService.CreateGroupAsync(NewGroupName);
                if (success)
                {
                    BuildTree();
                    NewGroupName = null;
                }
                else
                {
                    ErrorMessage = "分组已存在";
                    HasError = true;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task DeleteGroupAsync()
        {
            if (SelectedNode?.NodeType != "Group") return;

            IsBusy = true;
            try
            {
                await _recipeService.DeleteGroupAsync(SelectedNode.Name);
                BuildTree();
                SelectedNode = null;
                CurrentRecipe = null;
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>将读盘结果写到 CurrentRecipe（须在 UI 线程调用）。</summary>
        private void ApplyLoadedRecipe(Rec recipe)
        {
            if (recipe != null)
            {
                CurrentRecipe = new Rec
                {
                    Id = recipe.Id,
                    Name = recipe.Name,
                    Description = recipe.Description,
                    CreateTime = recipe.CreateTime,
                    ModifyTime = recipe.ModifyTime,
                    RecipeFullName = recipe.RecipeFullName,
                    Parameters = new RecipeParameter(recipe.Parameters)
                };
                Application.Recipe.RecipeService.NormalizeWheelWearLimits(CurrentRecipe.Parameters);
                Logs.LogInfo($"[Recipe] CurrentRecipe 已赋值: FullName={CurrentRecipe.RecipeFullName}, TotalGrindAmount={CurrentRecipe.Parameters?.TotalGrindAmount}");
            }
            else
            {
                var keepName = CurrentRecipe?.RecipeFullName ?? "null";
                Logs.LogWarning($"[Recipe] GetRecipe 返回 null，CurrentRecipe 保持不变(现={keepName})");
            }
        }

        /// <summary>在 UI 线程执行动作，保证 WPF 绑定能刷新。</summary>
        private static Task InvokeOnUiAsync(Action action)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                action();
                return Task.CompletedTask;
            }

            return dispatcher.InvokeAsync(action).Task;
        }

        private async Task SaveRecipeAsync()
        {
            if (CurrentRecipe == null || SelectedNode?.NodeType != "Recipe") return;

            IsBusy = true;
            try
            {
                var success = await _recipeService.UpdateRecipeAsync(
                    SelectedNode.GroupName, SelectedNode.RecipeName, CurrentRecipe);
                if (success)
                {
                    ErrorMessage = "保存成功";
                    HasError = true;
                    Observable.Timer(TimeSpan.FromSeconds(2))
                        .Subscribe(_ => { HasError = false; ErrorMessage = null; })
                        .DisposeWith(_disposables);
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        // ========== 新增：Upload - 将 UsingRecipeParameter 上传到选中的配方 ==========
        private async Task UploadAsync()
        {
            if (SelectedNode?.NodeType != "Recipe") return;

            IsBusy = true;
            try
            {
                var success = await _recipeService.UploadToCurrentRecipeAsync(SelectedNode.GroupName, SelectedNode.RecipeName);
                if (success)
                {
                    ErrorMessage = "上传成功";
                    HasError = true;
                    Observable.Timer(TimeSpan.FromSeconds(2))
                        .Subscribe(_ => { HasError = false; ErrorMessage = null; })
                        .DisposeWith(_disposables);

                    // 刷新当前显示的配方
                    var updatedRecipe = await _recipeService.GetRecipeAsync(SelectedNode.GroupName, SelectedNode.RecipeName);
                    if (updatedRecipe != null)
                    {
                        CurrentRecipe.Parameters = new RecipeParameter(updatedRecipe.Parameters); 
;
                    }
                }
                else
                {
                    ErrorMessage = "上传失败";
                    HasError = true;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        // ========== 新增：Download - 将选中配方的参数下载到 UsingRecipeParameter ==========
        private async Task DownloadAsync()
        {
            if (SelectedNode?.NodeType != "Recipe") return;

            IsBusy = true;
            try
            {
                var success = await _recipeService.DownloadFromCurrentRecipeAsync(SelectedNode.GroupName, SelectedNode.RecipeName);
                if (success)
                {
                    Application.Recipe.RecipeService.NormalizeWheelWearLimits(_recipeService.UsingRecipe?.Parameters);
                    TryShowWheelWearLimitAlert(_recipeService.UsingRecipe?.Parameters);
                    ErrorMessage = "下载成功";
                    HasError = true;
                    Observable.Timer(TimeSpan.FromSeconds(2))
                        .Subscribe(_ => { HasError = false; ErrorMessage = null; })
                        .DisposeWith(_disposables);
                }
                else
                {
                    ErrorMessage = "下载失败";
                    HasError = true;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>换砂轮：清零配方累计磨损并写 JSON。</summary>
        private async Task ResetWheelWearAsync()
        {
            if (MessageBox.Show(
                    "确认已更换砂轮并清零累计磨损？",
                    "换砂轮清零",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            if (CurrentRecipe?.Parameters != null)
                CurrentRecipe.Parameters.WheelWearAccumulated = 0;
            if (_recipeService.UsingRecipe?.Parameters != null)
                _recipeService.UsingRecipe.Parameters.WheelWearAccumulated = 0;

            var saved = false;
            if (CurrentRecipe != null && SelectedNode?.NodeType == "Recipe")
            {
                saved = await _recipeService.UpdateRecipeAsync(
                    SelectedNode.GroupName, SelectedNode.RecipeName, CurrentRecipe);
            }
            else if (!string.IsNullOrWhiteSpace(_recipeService.UsingRecipe?.RecipeFullName))
            {
                var fullName = _recipeService.UsingRecipe.RecipeFullName;
                var slash = fullName.IndexOf('/');
                if (slash > 0 && slash < fullName.Length - 1)
                {
                    saved = await _recipeService.UpdateRecipeAsync(
                        fullName.Substring(0, slash),
                        fullName.Substring(slash + 1),
                        _recipeService.UsingRecipe);
                }
            }

            ErrorMessage = saved ? "砂轮累计磨损已清零" : "清零失败或未选中配方";
            HasError = true;
        }

        private static void TryShowWheelWearLimitAlert(RecipeParameter parameters)
        {
            if (parameters == null || parameters.WheelWearMaxLimit <= 0)
                return;
            if (parameters.WheelWearAccumulated < parameters.WheelWearMaxLimit)
                return;

            MessageBox.Show(
                $"砂轮累计磨损 {parameters.WheelWearAccumulated:F1}μm 已达上限 {parameters.WheelWearMaxLimit:F1}μm，请更换砂轮并在配方页清零。",
                "砂轮磨损提醒",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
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
              
               ZAxisTableTouchPosition = ControlCard.GetActualPosition((ushort)AxisType.Wheel);

            }));

            // 使用非模态显示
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

        public void EndHold()
        {
            if ((DateTime.Now - _holdStartTime).TotalMilliseconds < 200)
                return;

            if (_holdCts != null)
            {
                _holdCts.Cancel();
            }
        }

        public void ForceCloseHoldDialog()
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
                    // 如果是 Prism 的 DialogWindow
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
        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}