using Hardware.ControlCard.Base;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;

namespace Hardware.Handwheel.Services
{
    public class HandwheelService : ReactiveObject, IHandwheelService, IDisposable
    {
        private readonly IControlCard ControlCard;
        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        private bool _isEnabledFlag = false;
        private IDisposable _subscription;

        [Reactive] public bool IsEnabled { get; private set; }
        [Reactive] public bool IsRunning { get; private set; }
        [Reactive] public int SelectedAxis { get; private set; } = -1;
        [Reactive] public int Multiplier { get; private set; } = 1;

 
        private readonly int[] _multiplierIoIndices = { 44, 45, 46 };

        private readonly Dictionary<AxisType, int[]> _axisMultiplierMap = new Dictionary<AxisType, int[]>
        {
            { AxisType.Wheel, new int[] { 1, 10, 1000 } },     
            { AxisType.Dress, new int[] { 20, 200, 20000 } }, 
            { AxisType.OMM, new int[] { 16, 160, 16000 } },     
            { AxisType.Table, new int[] { 133, 1333, 133333 } },    
        };

    
        private readonly Dictionary<int, AxisType> _axisIoMap = new Dictionary<int, AxisType>
        {
            { 40, AxisType.Wheel },
            { 41, AxisType.Dress },
            { 42, AxisType.OMM },
            { 43, AxisType.Table },
            { 58, AxisType.DressTurn },
        };

        public HandwheelService(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }

        private int ReadAxis()
        {
            foreach (var kvp in _axisIoMap)
            {
                try
                {
                    if (!ControlCard.IOEntity.INCollection[kvp.Key].Value)
                        return (int)kvp.Value;
                }
                catch { }
            }
            return -1;
        }

    
        private int ReadMultiplierIndex()
        {
            for (int i = 0; i < _multiplierIoIndices.Length; i++)
            {
                try
                {
                    if (!ControlCard.IOEntity.INCollection[_multiplierIoIndices[i]].Value)
                        return i;
                }
                catch { }
            }
            return 0; 
        }

   
        private int ReadMultiplier(AxisType axisType, int multiplierIndex)
        {
            if (_axisMultiplierMap.TryGetValue(axisType, out var values))
            {
                if (multiplierIndex >= 0 && multiplierIndex < values.Length)
                    return values[multiplierIndex];
            }
            return 1; // 默认倍率
        }

  
        private int ReadCurrentMultiplier()
        {
            int axis = ReadAxis();
            if (axis < 0) return 1;

            int multiplierIndex = ReadMultiplierIndex();
            return ReadMultiplier((AxisType)axis, multiplierIndex);
        }

        public void Enable()
        {
            if (_isEnabledFlag) return;
            _isEnabledFlag = true;
            IsEnabled = true;

            var axisObservable = Observable.Timer(TimeSpan.Zero, TimeSpan.FromMilliseconds(50))
                .Select(_ => ReadAxis())
                .DistinctUntilChanged();

            var multiplierObservable = Observable.Timer(TimeSpan.Zero, TimeSpan.FromMilliseconds(50))
                .Select(_ => ReadCurrentMultiplier())
                .DistinctUntilChanged();

            _subscription = Observable.Merge(
                    axisObservable.Select(axis => (Type: "Axis", Value: axis)),
                    multiplierObservable.Select(mult => (Type: "Multiplier", Value: mult))
                )
                .Throttle(TimeSpan.FromMilliseconds(50))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Do(_ =>
                {
                    SelectedAxis = ReadAxis();
                    Multiplier = ReadCurrentMultiplier();
                })
                .Subscribe(_ =>
                {
                    Start();
                });

            _disposables.Add(_subscription);
        }

        public void Disable()
        {
            if (!_isEnabledFlag) return;
            _isEnabledFlag = false;
            IsEnabled = false;
            _subscription?.Dispose();
            Stop();
        }

        public void Stop()
        {
            if (!IsRunning) return;

            bool allStopped = true;

            foreach (var kvp in _axisIoMap)
            {
                AxisType axis = kvp.Value;
                try
                {
                    bool result = ControlCard.StopAxis(axis);
                    if (result)
                    {
                        Logs.LogInfo($"[Handwheel] Stop axis {axis}");
                    }
                    else
                    {
                        Logs.LogError($"[Handwheel] Stop axis {axis} failed");
                        allStopped = false;
                    }
                }
                catch (Exception ex)
                {
                    Logs.LogError($"[Handwheel] Stop axis {axis} exception: {ex.Message}");
                    allStopped = false;
                }
            }

            IsRunning = !allStopped;
        }

        public void Start()
        {

            if (SelectedAxis < 0)
            {
                Logs.LogInfo($"[Handwheel] No axis selected, stopping all axes");
                if (IsRunning)
                {
                    Stop();
                }
                return;
            }


            if (!IsEnabled || SelectedAxis < 0 || Multiplier <= 0) return;

            if (IsRunning || SelectedAxis == 2) Stop();

            // 设置手轮参数
            bool result = ControlCard.SetHandwheelParams((AxisType)SelectedAxis, Multiplier);
            if (result)
            {
                Logs.LogInfo($"[Handwheel] SetHandwheelParams axis {SelectedAxis} with multiplier {Multiplier}");
            }
            else
            {
                Logs.LogError($"[Handwheel] SetHandwheelParams axis {SelectedAxis} with multiplier {Multiplier} failed");
                return;
            }

            // 启动手轮
            result = ControlCard.SetHandwheelStart((AxisType)SelectedAxis);
            if (result)
            {
                Logs.LogInfo($"[Handwheel] Start axis {SelectedAxis} with multiplier {Multiplier}");
                IsRunning = true;
            }
            else
            {
                Logs.LogError($"[Handwheel] Start axis {SelectedAxis} with multiplier {Multiplier} failed");
            }
        }

        public void Dispose()
        {
            Disable();
            _disposables.Dispose();
        }
    }
}