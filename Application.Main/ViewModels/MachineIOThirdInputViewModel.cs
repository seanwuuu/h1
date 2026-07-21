using Hardware.ControlCard.Base;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Main.ViewModels
{
    public class MachineIOThirdInputViewModel:ReactiveObject
    {
        public IControlCard ControlCard { get; }

        public MachineIOThirdInputViewModel(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }
    }
}
