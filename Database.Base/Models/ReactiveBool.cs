using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Database.Base.Models
{
    public class ReactiveBool : ReactiveObject
    {
        [Reactive] public bool Value { get; set; }
    }
}
