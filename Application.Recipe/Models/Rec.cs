using Newtonsoft.Json;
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
    [JsonObject(MemberSerialization.OptIn)]
    public class Rec : ReactiveObject
    {
        [JsonProperty]
        [Reactive] public string Id { get; set; }

        [JsonProperty]
        [Reactive] public string Name { get; set; }

        [JsonProperty]
        [Reactive] public string RecipeFullName { get; set; }

        [JsonProperty]
        [Reactive] public string Description { get; set; }

        [JsonProperty]
        [Reactive] public DateTime CreateTime { get; set; }

        [JsonProperty]
        [Reactive] public DateTime ModifyTime { get; set; }

        [JsonProperty]
        [Reactive] public RecipeParameter Parameters { get; set; } = new RecipeParameter();
    }
}
