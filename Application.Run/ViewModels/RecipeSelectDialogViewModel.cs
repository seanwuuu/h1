using Application.Recipe.Models;
using Application.Recipe.Services;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Windows;

namespace Application.Run.ViewModels
{
    /// <summary>选择配方组/配方名，供主流程弹窗 Download 导入。</summary>
    public class RecipeSelectDialogViewModel : ReactiveObject, IDialogAware
    {
        private readonly IRecipeService _recipeService;

        public string Title => "选择配方";

        public ObservableCollection<RecipeTreeNode> TreeRoots { get; } = new ObservableCollection<RecipeTreeNode>();

        [Reactive] public RecipeTreeNode SelectedNode { get; set; }

        [Reactive] public string StatusText { get; set; }

        public ReactiveCommand<Unit, Unit> ConfirmCommand { get; }
        public ReactiveCommand<Unit, Unit> CancelCommand { get; }

        public event Action<IDialogResult> RequestClose;

        public RecipeSelectDialogViewModel(IRecipeService recipeService)
        {
            _recipeService = recipeService ?? throw new ArgumentNullException(nameof(recipeService));

            var canConfirm = this.WhenAnyValue(x => x.SelectedNode)
                .Select(node => node?.NodeType == "Recipe");
            ConfirmCommand = ReactiveCommand.Create(Confirm, canConfirm);
            CancelCommand = ReactiveCommand.Create(() =>
                RequestClose?.Invoke(new DialogResult(ButtonResult.Cancel)));
        }

        public bool CanCloseDialog() => true;

        public void OnDialogClosed()
        {
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
            TreeRoots.Clear();
            foreach (var group in _recipeService.GetTreeData())
                TreeRoots.Add(group);

            StatusText = "请选择配方（组节点不可选）。";
        }

        private void Confirm()
        {
            if (SelectedNode?.NodeType != "Recipe")
            {
                MessageBox.Show("请选择具体配方，不能选分组。", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = new DialogResult(ButtonResult.OK);
            result.Parameters.Add("GroupName", SelectedNode.GroupName);
            result.Parameters.Add("RecipeName", SelectedNode.RecipeName);
            RequestClose?.Invoke(result);
        }
    }
}
