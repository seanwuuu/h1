using Hardware.ControlCard.Base;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Main.ViewModels
{
    public class MachineDeviceAnalogViewModel:ReactiveObject
    {
        public IControlCard ControlCard { get; }

        public List<int> Channels { get; } = new List<int> { 0, 1, 2, 3 };

        // 每行选中的通道
        [Reactive] public int SelectedChannel1 { get; set; } = 0;
        [Reactive] public int SelectedChannel2 { get; set; } = 1;
        [Reactive] public int SelectedChannel3 { get; set; } = 2;
        [Reactive] public int SelectedChannel4 { get; set; } = 3;

        public MachineDeviceAnalogViewModel(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }
    }
}
