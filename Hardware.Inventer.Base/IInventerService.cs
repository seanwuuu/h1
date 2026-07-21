using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Inventer.Base
{
    public interface IInventerService:IDisposable
    {
        double CurrentFrequency { get; }
        int CurrentRPM { get; }
        double OutputTorque { get; }
        double OutputCurrent { get; }
        double AcceTime { get; }
        double DeceTime { get; }

        event Action<double> TorqueAccidentExceeded;

        double TorqueAccidentThreshold { get; set; }

         bool IsHandwareDemoPlatForm { get; set; } 

         double SimulatedOutputTorque { get; set; }

        uint  FaultCode { get; }
        ushort StatusWord { get; }
        DriveStatus DriveStatus { get; }
        bool IsRunning { get; }
        bool IsReverse { get; }
        bool HasFault { get; }
        bool FrequencyReached { get; }

        Task<bool> RunForwardAsync();

        Task<bool> RunReverseAsync();

        Task<bool> JogForwardAsync();

        Task<bool> JogReverseAsync();

        Task<bool> FreeStopAsync();

        Task<bool> FreeStopAsync(bool isWait);

        Task<bool> DecelerationStopAsync();

        Task<bool> FaultResetAsync();

        Task<bool> SetFrequencyAsync(double frequencyHz);

        Task<bool> SetRPMAsync(double rpm);

        Task<int> ReadRPMAsync();

        Task<bool> SetAcceTimeAsync(uint time);

        Task<bool> SetDeceTimeAsync(uint time);

        Task<double> ReadCurrentFrequencyAsync();

        Task<double> ReadOutputTorqueAsync();

        Task<double> ReadOutputCurrentAsync();

        Task<uint> ReadFaultCodeAsync();

        Task<uint> ReadAcceTimeAsync();

        Task<uint> ReadDeceTimeAsync();
    
        Task<ushort> ReadStatusWordAsync();

        void StartMonitoring(int intervalMs = 100);

        void StopMonitoring();

    }
}
