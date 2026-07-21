using Hardware.ControlCard.Base;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Main.ViewModels
{
    public class MachineIOFirstInputViewModel:ReactiveObject
    {
        public IControlCard ControlCard { get; }

        public MachineIOFirstInputViewModel(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }
    }
}
