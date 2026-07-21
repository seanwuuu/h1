using Application.Alarm.Enum;
using Application.Alarm.Models;
using Application.Alarm.Service;
using Core.Enum;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Threading.Tasks;


namespace Application.Alarm.ViewModels
{
    public class AlarmViewModel : ReactiveObject, IDisposable
    {
        private readonly IAlarmService _alarmService;
        private readonly CompositeDisposable _disposables = new CompositeDisposable();

        public ObservableCollection<ActiveAlarmRecord> ActiveAlarms => _alarmService.ActiveAlarms;
        public ObservableCollection<HistoryAlarmRecord> HistoryAlarms => _alarmService.HistoryAlarms;


        [Reactive] public ActiveAlarmRecord SelectedActiveAlarm { get; set; }
        [Reactive] public HistoryAlarmRecord SelectedHistoryAlarm { get; set; }

        [Reactive] public object SelectedAlarmDetail { get; set; }

        [Reactive] public int TestAlarmId { get; set; } = 34;

        [Reactive] public double TestAlarmValue { get; set; } = 30;

        // 统计数量
        [Reactive] public int CriticalCount { get; set; }
        [Reactive] public int ErrorCount { get; set; }
        [Reactive] public int WarningCount { get; set; }
        [Reactive] public int InfoCount { get; set; }

        // 命令
        public ReactiveCommand<Unit, Unit> RefreshCommand { get; }

        public ReactiveCommand<Unit, Unit> TestCommand { get; }

        public ReactiveCommand<Unit, Unit> TestResolveCommand { get; }

        public ReactiveCommand<Unit, Unit> ClearHistoryCommand { get; }

        public AlarmViewModel(IAlarmService alarmService)
        {
            _alarmService = alarmService;
         
            // 初始化数据
            _ = InitializeAsync();

            // 监听选中报警变化
            this.WhenAnyValue(x => x.SelectedActiveAlarm)
                .Subscribe(alarm => SelectedAlarmDetail = alarm)
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.SelectedHistoryAlarm)
                .Subscribe(alarm => SelectedAlarmDetail = alarm)
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.ActiveAlarms.Count)
               .Subscribe(_ => UpdateStatistics())
               .DisposeWith(_disposables);

            // 刷新命令
            RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
            ClearHistoryCommand = ReactiveCommand.CreateFromTask(() => _alarmService.ClearHistoryAlarmsAsync());
            TestCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                await _alarmService.TriggerAlarmAsync(TestAlarmId, TestAlarmValue);
            });
            TestResolveCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                 await _alarmService.ResolveAlarmAsync(TestAlarmId);             
            });


        }

        private async Task InitializeAsync()
        {
            await _alarmService.InitializeAsync();
            UpdateStatistics();
        }

        private async Task RefreshAsync()
        {
            await _alarmService.InitializeAsync();
            UpdateStatistics();
        }

        private void UpdateStatistics()
        {
            CriticalCount = ActiveAlarms.Count(x => x.Level == AlarmLevel.Critical);
            ErrorCount = ActiveAlarms.Count(x => x.Level == AlarmLevel.Error);
            WarningCount = ActiveAlarms.Count(x => x.Level == AlarmLevel.Warning);
            InfoCount = ActiveAlarms.Count(x => x.Level == AlarmLevel.Info);
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
