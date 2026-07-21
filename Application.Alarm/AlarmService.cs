using Application.Alarm.Data;
using Application.Alarm.Enum;
using Application.Alarm.Models;
using Application.Alarm.Service;
using Core.Enum;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Data.Entity;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Reactive.Concurrency;
using System.Threading.Tasks;

namespace Application.Alarm
{
    public class AlarmService : ReactiveObject, IAlarmService
    {
        private readonly object _lock = new object();
        private bool _isInitialized = false;

        [Reactive] public ObservableCollection<ActiveAlarmRecord> ActiveAlarms { get; private set; }
        [Reactive] public ObservableCollection<HistoryAlarmRecord> HistoryAlarms { get; private set; }

        public AlarmService()
        {
            ActiveAlarms = new ObservableCollection<ActiveAlarmRecord>();
            HistoryAlarms = new ObservableCollection<HistoryAlarmRecord>();
        }

        public async Task InitializeAsync()
        {
            if (_isInitialized) return;

            await Task.Run(() =>
            {
                lock (_lock)
                {
                    if (_isInitialized) return;

                    // 确保数据库文件存在
                    var dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AlarmData.db");
                    if (!File.Exists(dbPath))
                    {
                        SQLiteConnection.CreateFile(dbPath);
                    }

                    // 创建表（如果不存在）
                    using (var connection = new SQLiteConnection($"Data Source={dbPath};Version=3;"))
                    {
                        connection.Open();

                        string createActiveAlarmsTable = @"
                    CREATE TABLE IF NOT EXISTS ActiveAlarms (
                        AlarmId INTEGER PRIMARY KEY,
                        Name TEXT NOT NULL,
                        Cause TEXT,
                        Solution TEXT,
                        Source TEXT,
                        Level INTEGER,
                        OccurrenceTime TEXT,
                        Value REAL
                    )";

                        string createHistoryAlarmsTable = @"
                    CREATE TABLE IF NOT EXISTS HistoryAlarms (
                        RecordId INTEGER PRIMARY KEY AUTOINCREMENT,
                        AlarmId INTEGER NOT NULL,
                        Name TEXT NOT NULL,
                        Cause TEXT,
                        Solution TEXT,
                        Source TEXT,
                        Level INTEGER,
                        OccurrenceTime TEXT,
                        ResolveTime TEXT,
                        Value REAL
                    )";

                        using (var cmd = new SQLiteCommand(createActiveAlarmsTable, connection))
                        {
                            cmd.ExecuteNonQuery();
                        }
                        using (var cmd = new SQLiteCommand(createHistoryAlarmsTable, connection))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }

                    // 使用 EF 操作数据
                    using (var db = new AlarmDbContext())
                    {
                        if (!db.ActiveAlarms.Any())
                        {
                            AlarmDataInitializer.InitializeActiveAlarms(db);
                        }
                        LoadAlarmData(db);
                    }

                    _isInitialized = true;
                }
            });
        }

        // ========== 修改点：使用 RxApp.MainThreadScheduler ==========
        private void ExecuteOnUI(Action action)
        {
            RxApp.MainThreadScheduler.Schedule(action);
        }

        private void LoadAlarmData(AlarmDbContext db)
        {
            // 使用 RxApp.MainThreadScheduler 在 UI 线程执行
            ExecuteOnUI(() =>
            {
                ActiveAlarms.Clear();
                HistoryAlarms.Clear();
            });

            // 只加载已触发的活跃报警（OccurrenceTime != DateTime.MinValue）
            var activeRecords = db.ActiveAlarms
                .Where(x => x.OccurrenceTime != DateTime.MinValue)
                .OrderBy(x => x.AlarmId)
                .ToList();

            var historyRecords = db.HistoryAlarms
                .OrderByDescending(x => x.RecordId)
                .ToList();

            ExecuteOnUI(() =>
            {
                foreach (var alarm in activeRecords)
                {
                    ActiveAlarms.Add(alarm);
                }
                foreach (var alarm in historyRecords)
                {
                    HistoryAlarms.Add(alarm);
                }
            });
        }

        public async Task<bool> TriggerAlarmAsync(int alarmId, double value)
        {
            return await Task.Run(() =>
            {
                lock (_lock)
                {
                    using (var db = new AlarmDbContext())
                    {
                        var activeAlarm = db.ActiveAlarms.FirstOrDefault(x => x.AlarmId == alarmId);
                        if (activeAlarm == null) return false;

                        activeAlarm.OccurrenceTime = DateTime.Now;
                        activeAlarm.Value = value;

                        db.Entry(activeAlarm).State = EntityState.Modified;
                        db.SaveChanges();

                        ExecuteOnUI(() =>
                        {
                          
                            var existingAlarm = ActiveAlarms.FirstOrDefault(x => x.AlarmId == alarmId);
                            if (existingAlarm != null)
                            {
                                // 更新现有记录
                                existingAlarm.OccurrenceTime = activeAlarm.OccurrenceTime;
                                existingAlarm.Value = activeAlarm.Value;
                            }
                            else
                            {
                                // 添加到集合
                                ActiveAlarms.Add(activeAlarm);
                            }
                        });

                        return true;
                    }
                }
            });
        }

        public async Task<bool> ResolveAlarmAsync(int alarmId)
        {
            return await Task.Run(() =>
            {
                lock (_lock)
                {
                    using (var db = new AlarmDbContext())
                    {
                        var activeAlarm = db.ActiveAlarms.FirstOrDefault(x => x.AlarmId == alarmId);
                        if (activeAlarm == null) return false;

                        // 创建历史记录
                        var historyRecord = new HistoryAlarmRecord
                        {
                            AlarmId = activeAlarm.AlarmId,
                            Name = activeAlarm.Name,
                            Cause = activeAlarm.Cause,
                            Solution = activeAlarm.Solution,
                            Source = activeAlarm.Source,
                            Level = activeAlarm.Level,
                            OccurrenceTime = activeAlarm.OccurrenceTime,
                            ResolveTime = DateTime.Now,
                            Value = activeAlarm.Value
                        };
                        db.HistoryAlarms.Add(historyRecord);

                        // 清除活跃报警的触发信息
                        activeAlarm.OccurrenceTime = DateTime.MinValue;
                        activeAlarm.Value = 0;

                        db.Entry(activeAlarm).State = EntityState.Modified;
                        db.SaveChanges();

                        ExecuteOnUI(() =>
                        {
                            // 从 ActiveAlarms 集合中移除
                            var alarm = ActiveAlarms.FirstOrDefault(x => x.AlarmId == alarmId);
                            if (alarm != null)
                            {
                                ActiveAlarms.Remove(alarm);
                            }

                            // 添加到 HistoryAlarms 集合（插入到最前面）
                            HistoryAlarms.Insert(0, historyRecord);
                        });

                        return true;
                    }
                }
            });
        }

        public async Task ClearHistoryAlarmsAsync()
        {
            await Task.Run(() =>
            {
                lock (_lock)
                {
                    using (var db = new AlarmDbContext())
                    {
                        var historyRecords = db.HistoryAlarms.ToList();
                        db.HistoryAlarms.RemoveRange(historyRecords);
                        db.SaveChanges();

                        ExecuteOnUI(() =>
                        {
                            HistoryAlarms.Clear();
                        });
                    }
                }
            });
        }

        public ActiveAlarmRecord GetActiveAlarm(int alarmId)
        {
            lock (_lock)
            {
                return ActiveAlarms.FirstOrDefault(x => x.AlarmId == alarmId);
            }
        }
    }
}