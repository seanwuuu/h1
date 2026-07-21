using Core.Enum;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
 
        public abstract class ControlCardBase : ReactiveObject, IControlCard
        {
    

        public ControlCardBase()
            {
                MessageObservable = this.WhenAnyValue(p => p.Message);

            AxisCount = Enum.GetValues(typeof(AxisType)).Length;

            for (int i = 0; i < AxisCount; i++)
            {
                ServoDatas.Add(new ServoData());
            }
        }

            [Reactive]
            public bool Initialized { get; set; }

            [Reactive]
            public bool IsAutoOutputEnabled { get; set; } = true;

            [Reactive]
             public bool IsAutoRunning { get; set; }

            [Reactive]
            public bool IsSafetyDoorFullyClosed { get; set; }


            [Reactive]
            public string Message { get; set; }

            [Reactive]
            public IObservable<string> MessageObservable { get; set; }

            [Reactive]
            public IOEntity IOEntity { get; set; } = new IOEntity();

            public event Action EmergencyStopTriggered;

            protected void OnEmergencyStopTriggered()
            {
                EmergencyStopTriggered?.Invoke();
            }


            public event Action StartButtonPressed;
            protected void OnStartButtonPressed()
            {
                StartButtonPressed?.Invoke();
            }

            public event Action StopButtonPressed;
            protected void OnStopButtonPressed()
            {
                StopButtonPressed?.Invoke();
            }

            public event Action PanelVacuum1SuctionButtonPressed;
            protected void OnPanelVacuum1SuctionButtonPressed()
            {
                PanelVacuum1SuctionButtonPressed?.Invoke();
            }

            public event Action PanelVacuum2SuctionButtonPressed;
            protected void OnPanelVacuum2SuctionButtonPressed()
            {
                PanelVacuum2SuctionButtonPressed?.Invoke();
            }

            public event Action PanelVacuum3SuctionButtonPressed;
            protected void OnPanelVacuum3SuctionButtonPressed()
            {
                PanelVacuum3SuctionButtonPressed?.Invoke();
            }

        public event Action PanelVacuum1BreakButtonPressed;
        protected void OnPanelVacuum1BreakButtonPressed() => PanelVacuum1BreakButtonPressed?.Invoke();

        public event Action PanelVacuum2BreakButtonPressed;
        protected void OnPanelVacuum2BreakButtonPressed() => PanelVacuum2BreakButtonPressed?.Invoke();

        public event Action PanelVacuum3BreakButtonPressed;
        protected void OnPanelVacuum3BreakButtonPressed() => PanelVacuum3BreakButtonPressed?.Invoke();

        public event Action PanelDoorOpenButton_OPENButtonPressed;
        protected void OnPanelDoorOpenButton_OPENButtonPressed() => PanelDoorOpenButton_OPENButtonPressed?.Invoke();

        public event Action PanelDoorCloseButton_CLOSEButtonPressed;

        protected void OnPanelDoorCloseButton_CLOSEButtonPressed() => PanelDoorCloseButton_CLOSEButtonPressed?.Invoke();


        public event Action<bool> SafetyDoorFullyClosedChanged;

        protected void OnSafetyDoorFullyClosedChanged(bool isFullyClosed)
        {
            SafetyDoorFullyClosedChanged?.Invoke(isFullyClosed);
        }

        [Reactive]
        public bool IsVacuumPumpAlarm { get; set; }

        public event Action<bool> VacuumPumpAlarmChanged;

        protected void OnVacuumPumpAlarmChanged(bool isAlarm)
        {
            VacuumPumpAlarmChanged?.Invoke(isAlarm);
        }

      

        public ObservableCollection<ServoData> ServoDatas { get; } = new ObservableCollection<ServoData>();
      

        [Reactive]
        public bool IsServoOn { get; set; }

        [Reactive]
        public int AxisCount { get; set; }

        public abstract bool AxisEnable(AxisType axis);


         public abstract bool AxisEnable(AxisType axis, bool isEnable);


     
         public abstract bool AxisResume(AxisType axis);


         public abstract void Close();


        public abstract bool GetAxisPosition(AxisType axis, ref double position, ref ushort runState);

        public abstract double GetActualPosition(ushort axis);

        /// <summary>轴定位/相对运动是否已完成（对应 dmc_check_done）。</summary>
        public abstract bool IsAxisMoveDone(AxisType axis);

        public abstract short GetMachinbeState(AxisType axis);
      

        public abstract bool  GetMultiInput(ushort NodeID, ushort portno, ref uint value);


        public abstract bool GetMultiOutput(ushort NodeID, ushort portno, ref uint value);



         public abstract Task<bool> InitAsync(ControlCardConfig controlCardConfig);
       

         public abstract bool MoveAbsolute(AxisType axis, double distance, CancellationToken? cancellationToken = null);


         public abstract Task<bool> MoveAbsoluteAsync(AxisType axis, double distance, CancellationToken? cancellationToken = null);


         public abstract Task<bool> MoveContinueAsync(AxisType axis, MoveDirection direction,CancellationToken? cancellationToken = null);



         public abstract bool MoveRelative(AxisType axis, double distance, CancellationToken? cancellationToken = null);


         public abstract Task<bool> MoveRelativeAsync(AxisType axis, double distance, CancellationToken? cancellationToken = null);


          
         public abstract Task<bool> MoveToZeroAsync(AxisType axis, CancellationToken? cancellationToken = null);


          public abstract bool SetSingleOutput(ushort bitno, ushort value);

           public abstract bool SetBoardSingleOutput(ushort bitno, ushort value);


        public abstract bool SetSpeed(AxisType axis, double speed);


         public abstract  bool GetSpeed(AxisType axis, ref double speed);


      
        public abstract bool ChangeMovingSpeed(AxisType axis, double speed);


        public abstract bool SetUnit(AxisType axis, double unit);


            public abstract bool StopAxis(StopMode stopMode = StopMode.紧急停止);


            public abstract bool StopAxis(AxisType axis, StopMode stopMode = StopMode.减速停止);

           public abstract Task<bool> StopAxisAsync(AxisType axis, StopMode stopMode = StopMode.减速停止);

           public abstract bool GetADValue(ushort channel, ref uint value);

          public abstract double GetAxisTorque(ushort axis);

        public abstract Task<bool> WriteRxPDOAsync(ushort address, uint value, int maxRetries = 3);

        public abstract Task<bool> WriteRxPDOAsync_DataLen(ushort address, ushort DataLen,uint value, int maxRetries = 3);

        public abstract  bool ReadRxPDO(ushort address, ref uint value);
        public abstract  bool ReadTxPDO_DataLen(ushort address, ushort DataLen, ref uint value);


        public abstract bool ReadTxPDO(ushort address, ref uint value);


        public abstract  Task<bool> WriteControlCommandAsync(ControlCommandValue command);

        public abstract  Task<bool> SetFrequencyAsync(double frequencyHz);

        public abstract int GetInput(ushort inputPoint);

        public abstract Task<(bool Success, int Value)> ReadSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen);
        public abstract Task<bool> SetSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen, int value, int maxRetries = 3);

        public abstract Task<bool> WriteSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen, int value);

        public abstract  bool SetHandwheelParams(AxisType axis, int multi);

        public abstract  bool SetHandwheelStart(AxisType axis);

        public abstract  bool SetPlatFormLight(PlatFormColor color, Level level);


        public abstract Task WaitForAxisCompletionAsync(AxisType axis, CancellationToken cancellationToken, int timeoutMs = 600000);

        public abstract bool SetAbsoluteSystemPosAdjust(AxisType axis);

        public abstract bool Setting();

        public abstract bool leadscrew_comp(bool enable);


    }
}

