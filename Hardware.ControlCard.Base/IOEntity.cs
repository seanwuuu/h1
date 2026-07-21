using Database.Base.Models;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public class IOEntity : ReactiveObject
    {
        public ObservableCollection<ReactiveBool> INCollection { get; } = new ObservableCollection<ReactiveBool>();

        public ObservableCollection<ReactiveBool> OUTCollection { get; } = new ObservableCollection<ReactiveBool>();

        public ObservableCollection<AnalogChannelData> AnalogInputs { get; } = new ObservableCollection<AnalogChannelData>();
  
        public IOEntity()
        {
            for (int i = 0; i < 96; i++)
            {

                INCollection.Add(new ReactiveBool());
                OUTCollection.Add(new ReactiveBool());

            }

            for (int i = 0; i < 4; i++)
            {
                AnalogInputs.Add(new AnalogChannelData());
            }

             // 为 INCollection 提供基于 DI 枚举的索引器
       
        }

        // 为 INCollection 提供基于 DI 枚举的索引器
        public ReactiveBool this[DI input]
        {
            get => INCollection[(int)input];
            set => INCollection[(int)input] = value;
        }


        // 为 OUTCollection 提供基于 DO 枚举的索引器
        public ReactiveBool this[DO output]
        {
            get => OUTCollection[(int)output];
            set => OUTCollection[(int)output] = value;
        }
    }
}
