using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Recipe.Models
{
    public class RecipeData
    {
        public ObservableCollection<RecipeGroup> Groups { get; set; } = new ObservableCollection<RecipeGroup>();
        public Rec RecipeTemplate { get; set; } = new Rec();
    }
}
