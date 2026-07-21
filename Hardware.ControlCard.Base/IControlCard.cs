using Core.Enum;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public interface  IControlCard
    {

        bool Initialized { get; }

        bool IsServoOn { get; }
   
        string Message { get; }

        IObservable<string> MessageObservable { get; }

        bool IsAutoOutputEnabled { get; set; }

        bool IsAutoRunning { get; set; }

        Task<bool> InitAsync(ControlCardConfig controlCardConfig);


        event Action EmergencyStopTriggered;

        event Action StartButtonPressed;

        event Action StopButtonPressed;

        event Action PanelVacuum1SuctionButtonPressed;
        event Action PanelVacuum2SuctionButtonPressed;
        event Action PanelVacuum3SuctionButtonPressed;

        event Action PanelVacuum1BreakButtonPressed;
        event Action PanelVacuum2BreakButtonPressed;
        event Action PanelVacuum3BreakButtonPressed;

        event Action PanelDoorOpenButton_OPENButtonPressed;

        event Action PanelDoorCloseButton_CLOSEButtonPressed;

     

        bool IsSafetyDoorFullyClosed { get; }

        event Action<bool> SafetyDoorFullyClosedChanged;


        bool IsVacuumPumpAlarm { get; set; }

        event Action<bool> VacuumPumpAlarmChanged;

        void Close();

 
        IOEntity IOEntity { get; }


        ObservableCollection<ServoData> ServoDatas { get; }

        int AxisCount { get; }

        bool SetSpeed(AxisType axis, double speed);

        bool GetSpeed(AxisType axis, ref double speed);

       
        bool ChangeMovingSpeed(AxisType axis, double speed);

        /// 
        short GetMachinbeState(AxisType axis);

        bool SetUnit(AxisType axis, double unit);
  
        Task<bool> MoveToZeroAsync(AxisType axis, CancellationToken? cancellationToken = null);
        /// <summary>
      
        bool MoveRelative(AxisType axis, double distance, CancellationToken? cancellationToken = null);
        /// <summary>
      
        Task<bool> MoveRelativeAsync(AxisType axis, double distance, CancellationToken? cancellationToken = null);
        /// <summary>
       
        bool MoveAbsolute(AxisType axis, double distance, CancellationToken? cancellationToken = null);
        /// <summary>
     
        Task<bool> MoveAbsoluteAsync(AxisType axis, double distance, CancellationToken? cancellationToken = null);
        /// <summary>
        /// 轴连续运行（异步）
    
        Task<bool> MoveContinueAsync(AxisType axis, MoveDirection direction,CancellationToken? cancellationToken = null);
        /// <summary>
       
        bool StopAxis(StopMode stopMode = StopMode.紧急停止);
        /// <summary>
    
        bool StopAxis(AxisType axis, StopMode stopMode = StopMode.减速停止);
        /// <summary>
      
        Task<bool> StopAxisAsync(AxisType axis, StopMode stopMode = StopMode.减速停止);
        /// <summary>
      
        bool GetAxisPosition(AxisType axis, ref double position, ref ushort runState);

        double GetActualPosition(ushort axis);

        /// <summary>轴定位/相对运动是否已完成（对应 dmc_check_done）。</summary>
        bool IsAxisMoveDone(AxisType axis);

        bool Setting();
     
          
        bool AxisResume(AxisType axis);

        bool AxisEnable(AxisType axis);
      
        bool AxisEnable(AxisType axis, bool isEnable);
   
       
        bool SetSingleOutput(ushort bitno, ushort value);

        bool SetBoardSingleOutput(ushort bitno, ushort value);

        int  GetInput(ushort inputPoint);
        bool GetMultiInput(ushort NodeID, ushort portno, ref uint value);
        bool GetMultiOutput(ushort NodeID, ushort portno, ref uint value);

        bool GetADValue(ushort channel, ref uint value);

        double GetAxisTorque(ushort axis);

        Task<bool> WriteRxPDOAsync(ushort address, uint value, int maxRetries = 3);

        Task<bool> WriteRxPDOAsync_DataLen(ushort address,ushort DataLen, uint value, int maxRetries = 3);

        bool ReadRxPDO(ushort address, ref uint value);

        bool ReadTxPDO_DataLen(ushort address, ushort DataLen ,ref uint value);

        bool ReadTxPDO(ushort address, ref uint value);

        Task<bool> WriteControlCommandAsync(ControlCommandValue command);

        Task<bool> SetFrequencyAsync(double frequencyHz);

        Task<(bool Success, int Value)> ReadSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen);

        Task<bool> SetSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen,  int value, int maxRetries = 3);

        /// <summary>SDO 单次写值（不回读验证），用于归零等脉冲类命令。</summary>
        Task<bool> WriteSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen, int value);

        bool SetHandwheelParams(AxisType axis, int multi);

        bool SetHandwheelStart(AxisType axis); 

        bool SetAbsoluteSystemPosAdjust(AxisType axis);

        bool SetPlatFormLight(PlatFormColor color, Level level);

        Task WaitForAxisCompletionAsync(AxisType axis, CancellationToken cancellationToken, int timeoutMs = 600000);

        bool leadscrew_comp(bool enable);
    }
}
