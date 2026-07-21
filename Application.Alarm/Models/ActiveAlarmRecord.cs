using Core.Enum;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Alarm.Models
{
    [Table("ActiveAlarms")]
    public class ActiveAlarmRecord : ReactiveObject
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        [Reactive] public int AlarmId { get; set; }

        [Reactive] public string Name { get; set; }

        [Reactive] public string Cause { get; set; }

        [Reactive] public string Solution { get; set; }

        [Reactive] public string Source { get; set; }

        [Reactive] public AlarmLevel Level { get; set; }

        [Reactive] public DateTime OccurrenceTime { get; set; }

        [Reactive] public double Value { get; set; }
    }
}
