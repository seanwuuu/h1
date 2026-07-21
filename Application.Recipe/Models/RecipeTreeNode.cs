using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Recipe.Models
{
    public class RecipeTreeNode : ReactiveObject
    {
        [Reactive] public string Name { get; set; }
        [Reactive] public string Icon { get; set; }
        [Reactive] public bool IsExpanded { get; set; }
        [Reactive] public bool IsSelected { get; set; }

        public string NodeType { get; set; } // "Group" 或 "Recipe"
        public string FullPath { get; set; }
        public string GroupName { get; set; }
        public string RecipeName { get; set; }

        public ObservableCollection<RecipeTreeNode> Children { get; } = new ObservableCollection<RecipeTreeNode>();
    }

}
