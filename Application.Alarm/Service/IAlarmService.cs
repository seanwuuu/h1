using Application.Alarm.Enum;
using Application.Alarm.Models;
using Core.Enum;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Alarm.Service
{
    public interface IAlarmService
    {
        ObservableCollection<ActiveAlarmRecord> ActiveAlarms { get; }
        ObservableCollection<HistoryAlarmRecord> HistoryAlarms { get; }

        Task InitializeAsync();
        Task<bool> TriggerAlarmAsync(int alarmId, double value);
        Task<bool> ResolveAlarmAsync(int alarmId);
        Task ClearHistoryAlarmsAsync();
        ActiveAlarmRecord GetActiveAlarm(int alarmId);
    }
}
