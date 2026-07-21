using Hardware.ModbusTcp.Base;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.ViewModels
{
    public class CIMViewModel:ReactiveObject
    {
        private readonly IModbusTcpService MTcpService;

        public CIMViewModel(IModbusTcpService mtcpService)
        {
            MTcpService = mtcpService ?? throw new ArgumentNullException(nameof(mtcpService));
        }
    }
}
