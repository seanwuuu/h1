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
    [Table("HistoryAlarms")]
    public class HistoryAlarmRecord : ReactiveObject
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Reactive] public int RecordId { get; set; }

        [Reactive] public int AlarmId { get; set; }

        [Reactive] public string Name { get; set; }

        [Reactive] public string Cause { get; set; }

        [Reactive] public string Solution { get; set; }

        [Reactive] public string Source { get; set; }

        [Reactive] public AlarmLevel Level { get; set; }

        [Reactive] public DateTime OccurrenceTime { get; set; }

        [Reactive] public DateTime? ResolveTime { get; set; }

        [Reactive] public double Value { get; set; }
    }
}
