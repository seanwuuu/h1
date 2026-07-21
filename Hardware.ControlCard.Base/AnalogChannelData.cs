using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
   public  class AnalogChannelData:ReactiveObject, IDisposable
    {

        private readonly CompositeDisposable _disposables = new CompositeDisposable();

        [Reactive]
       public uint RawValue { get; set; }

        // 物理量程（对应原始值的物理范围，如电压 0~20mA）
        [Reactive] 
        public double PhysicalMin { get; set; } = 0;

        [Reactive] 
        public double PhysicalMax { get; set; } = 20;

        [Reactive]
        public string PhysicalUnit { get; set; } = "mA";

        // 当前物理值（根据原始值和物理量程线性计算）
        [Reactive]
        public double CurrentPhysicalValue { get;  set; }// 



        // 工程量程（对应物理值转换后的最终显示范围，如压力 0~100kPa）
        [Reactive]
        public double EngineeringMin { get; set; } = 0;

        [Reactive]
        public double EngineeringMax { get; set; } = 100;

        // 工程单位
        [Reactive] public string EngineeringUnit { get; set; } = "kPa";//工程单位，如 "V", "kPa"

        // 当前工程值（根据物理值和工程量程线性计算）
        [Reactive] 
        public double CurrentEngineeringValue { get;  set; }

        // 新增：用于显示的物理值，每秒更新3次
        [Reactive]
        public double DisplayPhysicalValue { get; private set; }

        // 新增：用于显示的工程值，每秒更新3次
        [Reactive] 
        public double DisplayEngineeringValue { get; private set; }

        [Reactive] public uint DisplayRawValue { get; private set; }

        public AnalogChannelData()
        {
            // 监听 RawValue 变化，自动重新计算物理值和工程值
            this.WhenAnyValue(x => x.RawValue,
                              x => x.PhysicalMin,
                              x => x.PhysicalMax,
                              x => x.EngineeringMin,
                              x => x.EngineeringMax)
                .Subscribe(_ => UpdateValues());

          
            Observable.Interval(TimeSpan.FromMilliseconds(333))
                    .ObserveOn(RxApp.MainThreadScheduler) 
                    .Subscribe(_ =>
                    {
                        DisplayPhysicalValue = CurrentPhysicalValue;
                        DisplayEngineeringValue = CurrentEngineeringValue;
                        DisplayRawValue = RawValue;
                    })
                    .DisposeWith(_disposables);

            
        
            UpdateValues();

          
        }

        private void UpdateValues()
        {
   
            const uint rawMin = 0;
            const uint rawMax = 32000;

            // 确保原始值在范围内
            double raw = RawValue;
            if (raw < rawMin) raw = rawMin;
            if (raw > rawMax) raw = rawMax;

            double physical = PhysicalMin + (raw - rawMin) * (PhysicalMax - PhysicalMin) / (rawMax - rawMin);
            CurrentPhysicalValue = physical;

            // 计算当前工程值（线性映射）
            double engineering = EngineeringMin + (physical - PhysicalMin) * (EngineeringMax - EngineeringMin) / (PhysicalMax - PhysicalMin);
            CurrentEngineeringValue = engineering;
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }





    }
}
