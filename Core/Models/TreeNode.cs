using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models
{
    public class TreeNode : ReactiveObject
    {
        [Reactive] public string Name { get; set; }
        [Reactive] public bool IsExpanded { get; set; } = true; // 默认展开
        [Reactive] public string Icon { get; set; }           // 图标标识（如 Material 图标名称）
        public ObservableCollection<TreeNode> Children { get; } = new ObservableCollection<TreeNode>();
    }
}
