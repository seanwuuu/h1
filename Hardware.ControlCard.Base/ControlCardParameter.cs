using Core.Enum;
using Core.Helpers;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public class ControlCardParameter
    {
        public ObservableCollection<AxisParameter> AxisParameters { get; set; } =
            
            new ObservableCollection<AxisParameter>();

        public AxisParameter this[AxisType axisType]
        {
            get
            {
                return AxisParameters.FirstOrDefault(p => p.AxisType == axisType);
            }
        }




    }
}

      
              
      
     