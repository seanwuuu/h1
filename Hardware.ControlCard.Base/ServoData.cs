using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Reactive.Disposables;
using System.Reactive.Linq;

namespace Hardware.ControlCard.Base
{
    public class ServoData : ReactiveObject, IDisposable
    {
        private readonly CompositeDisposable _disposables = new CompositeDisposable();

        [Reactive] public double ActualPosition { get; set; }
        [Reactive] public double ActualVelocity { get; set; }
        [Reactive] public double ActualTorque { get; set; }
        [Reactive] public bool IsServoOn { get; set; }     
        [Reactive] public bool IsMoving { get; set; }
        [Reactive] public bool IsHomed { get; set; } = true;

        // ========== 状态位属性（从状态字中解析） ==========

        /// <summary>
        /// 伺服报警信号 ALM (Bit 0)
     
        /// </summary>
        [Reactive] public bool IsAlarmSignal { get; set; }

        /// <summary>
        /// 正硬限位信号 +EL (Bit 1)
     
        /// </summary>
        [Reactive] public bool IsPositiveHardLimit { get; set; }

        /// <summary>
        /// 负硬限位信号 -EL (Bit 2)
      
        /// </summary>
        [Reactive] public bool IsNegativeHardLimit { get; set; }

        /// <summary>
        /// 急停信号 EMG (Bit 3)
       
        /// </summary>
        [Reactive] public bool IsEmergencyStop { get; set; }

        /// <summary>
        /// 原点信号 ORG (Bit 4)
      
        /// </summary>
        [Reactive] public bool IsAtOrigin { get; set; }

        /// <summary>
        /// 正软限位信号 +SL (Bit 6)
      
        /// </summary>
        [Reactive] public bool IsPositiveSoftLimit { get; set; }

        /// <summary>
        /// 负软限位信号 -SL (Bit 7)
     
        /// </summary>
        [Reactive] public bool IsNegativeSoftLimit { get; set; }




        // ========== 配置参数（低频变化） ==========
        [Reactive] public double SoftLimitNegative { get; set; } = -70000.0;  // 软限位负向
        [Reactive] public double SoftLimitPositive { get; set; } = 70000.0;   // 软限位正向

        [Reactive] public double BallScrewPitchving { get; set; }

        // 电机分辨率 (mm/rev)
        [Reactive] public double MotorResolution { get; set; }

        // 编码器正方向 (+)
        [Reactive] public bool EncoderPositiveDirection { get; set; }  // true: 正方向, false: 负方向

        // 回原点加速时间 (ms)
        [Reactive] public double HomeMoveAcceTime { get; set; }

        // 回原点减速时间 (ms)
        [Reactive] public double HomeMoveDeceTime { get; set; }

        // 回原点速度 (mm/s)
        [Reactive] public double HomeSpeed { get; set; }

        // 回原点搜索速度 (mm/s)
        [Reactive] public double HomeSearchSpeed { get; set; }

        // 回原点延迟时间 (ms)
        [Reactive] public double HomeDelayTime { get; set; }

        // 轴号
        [Reactive] public int AxisNo { get; set; }

        // 加速度 (ms)
        [Reactive] public double Acceleration { get; set; }

        // 减速度 (ms)
        [Reactive] public double Deceleration { get; set; }

        // 移动速度 (mm/s)
        [Reactive] public double MoveSpeed { get; set; }

        // 点动高速加速度 (ms)
        [Reactive] public double JogHighAcce { get; set; }

        // 点动高速速度 (mm/s)
        [Reactive] public double JogHighSpeed { get; set; }

        // 点动中速加速度 (ms)
        [Reactive] public double JogMiddleAcce { get; set; }

        // 点动中速速度 (mm/s)
        [Reactive] public double JogMiddleSpeed { get; set; }

        // 点动低速加速度 (ms)
        [Reactive] public double JogLowAcce { get; set; }

        // 点动低速速度 (mm/s)
        [Reactive] public double JogLowSpeed { get; set; }

        // 最大限制速度 (mm/s)
        [Reactive] public double MaxLimitSpeed { get; set; }



        //SoftWare Positive\nLimit Position(um)  OK
        //SoftWare Negative\nLimit Position(um)  OK
        //SoftWare Positive Limit  Action NoAction DECStop  EMGStop
        //SoftWare Negative Limit   Action NoAction DECStop  EMGStop
        //Hardware(Pos/Neg)Limit  Action NoAction DECStop  EMGStop
        //Amp Fault  Action NoAction DECStop  EMGStop

        //MPG  WheelZ  DressZ OMM
        //X1 
        //X10
        //X100 
        //Direction 
        //Mode 

        //Scale  AxisNO
        //Mode
        //Derection  

        // ========== 用于显示的降频值（每秒约3次） ==========
        [Reactive] public double DisplayPosition { get; private set; }
        [Reactive] public double DisplayVelocity { get; private set; }
        [Reactive] public double DisplayTorque { get; private set; }

             

        public ServoData()
        {
            // 监听实时反馈值变化，触发内部逻辑（如限位校验）
            this.WhenAnyValue(x => x.ActualPosition,
                              x => x.SoftLimitNegative,
                              x => x.SoftLimitPositive)
                .Subscribe(_ => CheckPositionLimit())
                .DisposeWith(_disposables);

           

            // 监听实时反馈，但使用节流（Throttle）控制显示更新频率，避免界面闪烁
            this.WhenAnyValue(x => x.ActualPosition,
                              x => x.ActualVelocity,
                              x => x.ActualTorque )
                .Sample(TimeSpan.FromMilliseconds(333))   // 每秒最多更新3次
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ => UpdateDisplayFromReal())
                .DisposeWith(_disposables);

      
            UpdateDisplayFromReal();
        }

        private void CheckPositionLimit()
        {
            if (ActualPosition < SoftLimitNegative || ActualPosition > SoftLimitPositive)
            {
                // 触发报警或停止运动等操作（可在此处触发事件）
                // 例如：IsAlarm = true;
            }
        }

        private void UpdateDisplayFromReal()
        {
            DisplayPosition = ActualPosition;
            DisplayVelocity = ActualVelocity;
            DisplayTorque = ActualTorque;
           
        }


        public void UpdateStatusBits(int statusWord)
        {
            IsAlarmSignal = (statusWord & (1 << 0)) == 0;         // Bit 0: ALM
            IsPositiveHardLimit = (statusWord & (1 << 1)) == 0;   // Bit 1: EL+
            IsNegativeHardLimit = (statusWord & (1 << 2)) == 0;   // Bit 2: EL-
            IsEmergencyStop = (statusWord & (1 << 3)) == 0;       // Bit 3: EMG
            IsAtOrigin = (statusWord & (1 << 4)) == 0;            // Bit 4: ORG
            IsPositiveSoftLimit = (statusWord & (1 << 6)) == 0;   // Bit 6: SL+
            IsNegativeSoftLimit = (statusWord & (1 << 7)) == 0;   // Bit 7: SL-
        }


        public void Dispose()
        {
            _disposables.Dispose();
        }


    }
}