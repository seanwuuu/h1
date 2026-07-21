using Application.Recipe.Models;
using Application.Run.ViewModels;
using System.Windows.Controls;

namespace Application.Run.Views
{
    /// <summary>配方选择对话框。</summary>
    public partial class RecipeSelectDialogView : UserControl
    {
        public RecipeSelectDialogView()
        {
            InitializeComponent();
        }

        private void TreeView_OnSelectedItemChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<object> e)
        {
            if (DataContext is RecipeSelectDialogViewModel vm && e.NewValue is RecipeTreeNode node)
                vm.SelectedNode = node;
        }
    }
}
