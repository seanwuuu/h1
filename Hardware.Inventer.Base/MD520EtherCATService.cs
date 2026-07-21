using Core.Enum;
using Hardware.ControlCard.Base;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TaskbarClock;

namespace Hardware.Inventer.Base
{
    public class MD520EtherCATService : ReactiveObject,IInventerService
    {
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);
        private CancellationTokenSource _monitoringCts;
        private bool _isMonitoring;
        private bool _disposed;

        private const double FrequencyPerRpm = 0.05;
        public IControlCard ControlCard { get; }

        [Reactive]
        public double CurrentFrequency { get; private set; }

        [Reactive]
        public int CurrentRPM { get; private set; }

        [Reactive] 
        public double OutputTorque { get; private set; }

        [Reactive]
        public double OutputCurrent  { get; private set; }

        [Reactive]
        public uint FaultCode { get; private set; }

        [Reactive]

        public double AcceTime { get; private set; }

        [Reactive]

        public double DeceTime { get; private set; }
  

        [Reactive]
        public ushort StatusWord { get; private set; }
        [Reactive]
        public DriveStatus DriveStatus { get; private set; }

        [Reactive]
        public bool IsRunning { get; private set; }
        [Reactive] 
        public bool IsReverse { get; private set; }
        [Reactive] 
        public bool HasFault { get; private set; }
        [Reactive]
        public bool FrequencyReached { get; private set; }



        public event Action<double> TorqueAccidentExceeded;


        private bool _torqueAccidentExceededFlag = false;

        [Reactive]
        public double TorqueAccidentThreshold { get; set; } = 50.0;


        [Reactive]
        public bool IsHandwareDemoPlatForm { get; set; } = false;

        [Reactive]
        public double SimulatedOutputTorque { get; set; } = 20.0;



        protected virtual void OnTorqueAccidentExceeded(double torque)
        {
            TorqueAccidentExceeded?.Invoke(torque);
        }

        public MD520EtherCATService(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }
       

        public   async Task<bool> DecelerationStopAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.DecelerationStop);
        }

        public async Task<bool> FaultResetAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.FaultReset);
        }

        public  async  Task<bool> FreeStopAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.FreeStop);
        }

        public async Task<bool> FreeStopAsync(bool isWait)
        {
          
            bool success = await FreeStopAsync();
            if (!success)
            {
                Logs.LogError("自由停机命令执行失败");
                return false;
            }

            if (isWait)
            {
                const int timeoutMs = 60000;      
                const int checkInterval = 200;    
                var sw = System.Diagnostics.Stopwatch.StartNew();

                while (sw.ElapsedMilliseconds < timeoutMs)
                {
                    double freq = await ReadCurrentFrequencyAsync();
                    if (Math.Abs(freq) < 0.01)  
                    {
                        Logs.LogInfo("自由停机完成，频率已降为 0");
                        return true;
                    }
                    await Task.Delay(checkInterval);
                }

                Logs.LogWarning($"自由停机等待频率归零超时 ({timeoutMs}ms)");
                return false;
            }

            return true;
        }

        public  async  Task<bool> JogForwardAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.JogForward);
        }

        public  async  Task<bool> JogReverseAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.JogReverse);
        }

        public async Task<bool> RunForwardAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.RunForward);
        }

        public   async  Task<bool> RunReverseAsync()
        {
            return await ControlCard.WriteControlCommandAsync(ControlCommandValue.RunReverse);
        }


        public  async   Task<bool> SetFrequencyAsync(double frequencyHz)
        {
            return await ControlCard.SetFrequencyAsync(frequencyHz);
        }

        public async  Task<bool> SetRPMAsync(double rpm)
        {

            return await ControlCard.SetFrequencyAsync(rpm* FrequencyPerRpm);
        }


        public async Task<int> ReadRPMAsync()
        {
            double frequencyHz = await ReadCurrentFrequencyAsync();
            double rpm = frequencyHz / FrequencyPerRpm;
            return (int)Math.Round(rpm, MidpointRounding.AwayFromZero);
        }


        public async Task<bool> SetAcceTimeAsync(uint time)
        {
            return await ControlCard.WriteRxPDOAsync((ushort)ControlCommandAddress.AcceTime, time);
        }

        public async Task<bool> SetDeceTimeAsync(uint time)
        {
            return await ControlCard.WriteRxPDOAsync((ushort)ControlCommandAddress.DeceTime, time);
        }


        public Task<double> ReadCurrentFrequencyAsync()
        {

            return Task.Run(() =>
            {
                
                uint rawValue = 0;
                ControlCard.ReadTxPDO((ushort)TxPDOAddress.OutputFrequency, ref rawValue);

                short signedBaseValue = (short)rawValue;

                double frequencyHz = signedBaseValue / 100.0;

                return frequencyHz;
            });
        }

        public Task<double> ReadOutputTorqueAsync()
        {
            return Task.Run(() =>
            {
                uint rawTorque = 0;
                ControlCard.ReadTxPDO((ushort)TxPDOAddress.OutputTorque, ref rawTorque);
             
                short  signedBaseTorque = (short)rawTorque;

                double Torque = signedBaseTorque / 10.0;

                return Torque;
            });
        }

        public Task<ushort> ReadStatusWordAsync()
        {
          
            return Task.Run(() =>
            {
                uint status = 0;
                ControlCard.ReadTxPDO((ushort)TxPDOAddress.StatusWord, ref status);
                return (ushort)status;
            });
        }

        public Task<double> ReadOutputCurrentAsync()
        {
            return Task.Run(() =>
            {
                uint current = 0;
                ControlCard.ReadTxPDO((ushort)TxPDOAddress.OutputCurrent, ref current);
                return (double)current/100.0;
            });
        }

        public Task<uint> ReadFaultCodeAsync()
        {
            return Task.Run(() =>
            {
                uint code = 0;
                ControlCard.ReadTxPDO((ushort)TxPDOAddress.FaultCode, ref code);
                return (uint)code ;
            });
        }

        public Task<uint> ReadAcceTimeAsync()
        {
            return Task.Run(() =>
            {
                uint time = 0;
                ControlCard.ReadRxPDO((ushort)ControlCommandAddress.AcceTime, ref time);
                return (uint)time;
            });
        }

        public Task<uint> ReadDeceTimeAsync()
        {
            return Task.Run(() =>
            {
                uint time = 0;
                ControlCard.ReadRxPDO((ushort)ControlCommandAddress.DeceTime, ref time);
                return (uint)time;
            });
        }

       
        public void StartMonitoring(int intervalMs = 100)
        {
            if (_isMonitoring) return;

            _isMonitoring = true;
            _monitoringCts = new CancellationTokenSource();

            _ = Task.Run(async () =>
            {
                while (_isMonitoring && !_monitoringCts.Token.IsCancellationRequested)
                {
                    try
                    {
            
                        ushort statusWord = await ReadStatusWordAsync();

                        StatusWord = statusWord;

                        UpdateDriveStatusProperties(statusWord);
                    
                        CurrentFrequency = await ReadCurrentFrequencyAsync();

                        CurrentRPM = await ReadRPMAsync();
     
                        OutputTorque = await ReadOutputTorqueAsync();

                    

                        double torqueToCheck = IsHandwareDemoPlatForm ? SimulatedOutputTorque : OutputTorque;

                        if (torqueToCheck >= TorqueAccidentThreshold)
                        {
                            if (!_torqueAccidentExceededFlag)
                            {
                                _torqueAccidentExceededFlag = true;
                                OnTorqueAccidentExceeded(OutputTorque);
                            }
                        }
                        else
                        {
                            _torqueAccidentExceededFlag = false;
                        }


                        OutputCurrent = await ReadOutputCurrentAsync();

                        FaultCode = await ReadFaultCodeAsync();
                        
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"监控循环异常: {ex.Message}");
                    }

                    await Task.Delay(intervalMs, _monitoringCts.Token);
                }
            }, _monitoringCts.Token);

            Logs.LogInfo($"变频器状态监控已启动，间隔: {intervalMs}ms");
        }

        public void StopMonitoring()
        {
            if (!_isMonitoring) return;

            _isMonitoring = false;
            _monitoringCts?.Cancel();
            _monitoringCts?.Dispose();
            _monitoringCts = null;

            Logs.LogInfo("变频器状态监控已停止");
        }

      
        private void UpdateDriveStatusProperties(ushort statusWord)
        {
            IsRunning = (statusWord & 0x0001) != 0;
            IsReverse = (statusWord & 0x0002) != 0;
            HasFault = (statusWord & 0x0004) != 0;
            FrequencyReached = (statusWord & 0x0008) != 0;

            DriveStatus = new DriveStatus
            {
                RawStatusWord = statusWord,
                IsRunning = IsRunning,
                IsReverse = IsReverse,
                HasFault = HasFault,
                FrequencyReached = FrequencyReached,
                Timestamp = DateTime.Now
            };
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            StopMonitoring();

            _lock?.Dispose();

            Logs.LogInfo("MD520EtherCATService 已释放");
        }

       
    }
}
