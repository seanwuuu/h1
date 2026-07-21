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
    public class RecipeGroup : ReactiveObject
    {
        [Reactive] public string Id { get; set; }
        [Reactive] public string Name { get; set; }
        [Reactive] public bool IsExpanded { get; set; } = true;

        public ObservableCollection<Rec> Recipes { get; } = new ObservableCollection<Rec>();
    }
}
