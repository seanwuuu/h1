using Hardware.ControlCard.Base;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Main.ViewModels
{
    public class MachineIOSecondInputViewModel:ReactiveObject
    {
        public IControlCard ControlCard { get; }

        public MachineIOSecondInputViewModel(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }
    }
}
