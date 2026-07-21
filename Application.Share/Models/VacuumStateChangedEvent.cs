using Prism.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Models
{
    public class VacuumStateChangedEvent : PubSubEvent<(int channel, bool isVacuumed)> 
    { 

    }
}
