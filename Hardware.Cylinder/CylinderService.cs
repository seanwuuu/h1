using Hardware.ControlCard.Base;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Models;
using Hardware.Cylinder.Services;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Concurrency;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.Cylinder
{
    public class CylinderService : ReactiveObject, ICylinderService
    {
        private readonly IControlCard ControlCard;

        private readonly CylinderConfig Config;

        [Reactive]
        public CylinderStatus Status { get; set; }

        private readonly Timer PollTimer;

        private bool _disposed;

        public CylinderType CylinderType => Config.CylinderType;
        public string CylinderId => Config.CylinderId;
        public SensorType SensorType => Config.SensorType;

        public CylinderService(IControlCard controlCard, CylinderConfig config)
        {
            ControlCard = controlCard;
            Config = config;

            Status = new CylinderStatus
            {
                IsExtended = false,
                IsRetracted = false,
                IsBusy = false,
                IsFaulted = false,
                FaultReason = CylinderFaultReason.None,
                StatusMessage = $"{CylinderId} 就绪",
                HasSensor = (SensorType == SensorType.DualSensor)
            };

            if (SensorType == SensorType.DualSensor)
            {
                PollTimer = new Timer(PollSensors, null, 5000, 100);
            }
        }

        private void PollSensors(object state)
        {
            if (_disposed) return;

            if (Config.IsDebugNoSensor) return;

            if (!Status.IsBusy && !Status.IsFaulted)
            {
                bool extended = false;
                bool retracted = false;
                bool hasError = false;
                string errorMsg = null;

                if (Config.ExtendSensor.HasValue)
                {
                    int value = ControlCard.GetInput(Config.ExtendSensor.Value);
                    if (value == -1)
                    {
                        hasError = true;

                        errorMsg = $"读取伸出传感器 {Config.ExtendSensor.Value} 失败";
                    }
                    else
                    {
                        extended = (value == 0);
                    }
                }

                if (Config.RetractSensor.HasValue)
                {
                    int value = ControlCard.GetInput(Config.RetractSensor.Value);
                    if (value == -1)
                    {
                        hasError = true;
                        errorMsg = $"读取缩回传感器 {Config.RetractSensor.Value} 失败";
                    }
                    else
                    {
                        retracted = (value == 0);
                    }
                }

            
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    if (hasError)
                    {
                        Status.IsExtended = extended;
                        Status.IsRetracted = retracted;
                        Status.IsBusy = false;
                        Status.IsFaulted = true;
                        Status.FaultReason = CylinderFaultReason.Other;
                        Status.StatusMessage = errorMsg;
                        Status.HasSensor = true;
                    }
                    else
                    {
                        Status.IsExtended = extended;
                        Status.IsRetracted = retracted;
                        Status.IsBusy = false;          
                        Status.IsFaulted = false;       
                        Status.FaultReason = CylinderFaultReason.None;
                        Status.StatusMessage = extended ? $"{CylinderId} 伸出到位" :
                                               retracted ? $"{CylinderId} 缩回到位" :
                                               $"{CylinderId} 位置未知";
                        Status.HasSensor = true;
                    }
                });
            }
        }

        private void SetOutput(int outputPoint, bool isOn)
        {
            ushort value = isOn ? (ushort)0 : (ushort)1;
            ControlCard.SetSingleOutput((ushort)outputPoint, value);
        }

        private async Task<bool> WaitForInputAsync(ushort inputPoint, bool expectedState, int timeoutMs, CancellationToken externalCt = default)
        {
            Logs.LogInfo($"WaitForInputAsync 开始，输入点={inputPoint}，期望状态={expectedState}，超时={timeoutMs}ms");

            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(externalCt))
            {
                cts.CancelAfter(timeoutMs);
                try
                {
                    int loopCount = 0;
                    while (!cts.IsCancellationRequested)
                    {
                        loopCount++;
                        int value = ControlCard.GetInput(inputPoint);
                        bool currentState = (value == 0);

                        if (loopCount == 1 || value == 0)
                        {
                            Logs.LogInfo($"第{loopCount}次读取: 输入点={inputPoint}, value={value}, currentState={currentState}");
                        }

                        if (value == -1)
                        {
                            Logs.LogError($"读取输入点 {inputPoint} 失败");
                            return false;
                        }

                        if (currentState == expectedState)
                        {
                            Logs.LogInfo($"匹配成功！输入点={inputPoint}, value={value}, 共尝试 {loopCount} 次");
                            return true;
                        }

                        await Task.Delay(50, cts.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    Logs.LogError($"WaitForInputAsync 超时或取消，输入点={inputPoint}");
                    return false;
                }
            }
            return false;
        }


        public async Task<bool> ExtendAsync(CancellationToken ct = default)
        {
            Logs.LogInfo($"气缸 {CylinderId} 收到伸出请求");
            return await ExecuteCommand(true, ct);
        }
        public async Task<bool> RetractAsync(CancellationToken ct = default)
        {
            Logs.LogInfo($"气缸 {CylinderId} 收到缩回请求");
            return await ExecuteCommand(false, ct);
        }


        private async Task<bool> ExecuteCommand(bool extend, CancellationToken ct)
        {
            try
            {
                Logs.LogInfo($"气缸 {CylinderId} 执行 {(extend ? "伸出" : "缩回")} 动作");
                if (Status.IsBusy)
                {
                    Status.IsFaulted = true;
                    Status.FaultReason = CylinderFaultReason.Other;
                    Status.StatusMessage = $"{CylinderId} 正忙";
                    Logs.LogError(Status.StatusMessage);
                    return false;
                }

                if (Status.IsFaulted)
                {
                    Status.StatusMessage = $"{CylinderId} 处于故障状态，请先复位";
                    Logs.LogError(Status.StatusMessage);
                    return false;
                }
                if (extend && Status.IsExtended && !Config.IsNormalClosed)
                {
                    // 已经是伸出状态，直接返回成功
                    Status.StatusMessage = $"{CylinderId} 已是伸出状态";
                    Logs.LogInfo(Status.StatusMessage);
                    return true;
                }
                if (!extend && Status.IsRetracted && !Config.IsNormalClosed)
                {
                    Status.StatusMessage = $"{CylinderId} 已是缩回状态";
                    Logs.LogInfo(Status.StatusMessage);
                    return true;
                }
                Status.IsExtended = false;
                Status.IsRetracted = false;
                Status.IsBusy = true;
                Status.IsFaulted = false;
                Status.StatusMessage = $"{CylinderId} {(extend ? "伸出" : "缩回")} 执行中...";
                Logs.LogInfo(Status.StatusMessage);
                Status.HasSensor = (SensorType == SensorType.DualSensor);

                if (SensorType == SensorType.DualSensor)
                {

                    if (Config.IsNormalClosed)
                    {
                        // 常闭阀：通电关闭，断电打开
                        if (extend)
                        {
                            // 伸出：断电打开
                            if (Config.ExtendOutput.HasValue)
                                SetOutput(Config.ExtendOutput.Value, false);
                            if (Config.RetractOutput.HasValue)
                                SetOutput(Config.RetractOutput.Value, true);
                        }
                        else
                        {
                            // 缩回：通电关闭
                            if (Config.ExtendOutput.HasValue)
                                SetOutput(Config.ExtendOutput.Value, true);
                            if (Config.RetractOutput.HasValue)
                                SetOutput(Config.RetractOutput.Value, false);
                        }
                    }
                    else
                    {
                        if (extend)
                        {
                            if (Config.ExtendOutput.HasValue)
                                SetOutput(Config.ExtendOutput.Value, true);
                            if (Config.RetractOutput.HasValue)
                                SetOutput(Config.RetractOutput.Value, false);
                        }
                        else
                        {
                            if (Config.ExtendOutput.HasValue)
                                SetOutput(Config.ExtendOutput.Value, false);
                            if (Config.RetractOutput.HasValue)
                                SetOutput(Config.RetractOutput.Value, true);
                        }
                    }


             
                    // 调试模式：忽略传感器，直接延时后成功
                    if (Config.IsDebugNoSensor)
                    {
                        Logs.LogInfo($"气缸 {CylinderId} 调试模式开启，忽略传感器，等待 {Config.SensorTimeoutMs}ms");
                        await Task.Delay(Config.SensorTimeoutMs, ct);
                        Status.IsExtended = extend;
                        Status.IsRetracted = !extend;
                        Status.IsBusy = false;
                        Status.IsFaulted = false;
                        Status.FaultReason = CylinderFaultReason.None;
                        Status.StatusMessage = $"{CylinderId} {(extend ? "伸出" : "缩回")} 完成（调试模式）";
                        Status.HasSensor = true;
                        Logs.LogInfo(Status.StatusMessage);
                        return true;
                    }


                    if (!Config.ExtendSensor.HasValue || !Config.RetractSensor.HasValue)
                    {
                        string errorMsg = $"气缸 {CylinderId} 传感器配置不完整，缺少{(Config.ExtendSensor.HasValue ? "" : "伸出传感器")} {(Config.RetractSensor.HasValue ? "" : "缩回传感器")}";
                        Logs.LogError(errorMsg);
                        Status.IsBusy = false;
                        Status.IsFaulted = true;
                        Status.FaultReason = CylinderFaultReason.Other;
                        Status.StatusMessage = errorMsg;
                        return false;
                    }

                    ushort waitSensor = extend ? Config.ExtendSensor.Value : Config.RetractSensor.Value;
                    Logs.LogInfo($"气缸 {CylinderId} 等待 {(extend ? "伸出" : "缩回")} 传感器 {waitSensor} 信号，超时 {Config.SensorTimeoutMs}ms");
                    bool signalReceived = await WaitForInputAsync(waitSensor, true, Config.SensorTimeoutMs, ct);

                    if (signalReceived)
                    {
                        Status.IsExtended = extend;
                        Status.IsRetracted = !extend;
                        Status.IsBusy = false;
                        Status.IsFaulted = false;
                        Status.FaultReason = CylinderFaultReason.None;
                        Status.StatusMessage = $"{CylinderId} {(extend ? "伸出" : "缩回")} 到位";
                        Status.HasSensor = true;
                        Logs.LogInfo(Status.StatusMessage);
                        return true;
                    }
                    else
                    {
                        string faultMsg = extend ? $"{CylinderId} 伸出到位超时" : $"{CylinderId} 缩回到位超时";
                        Status.IsExtended = extend;
                        Status.IsRetracted = !extend;
                        Status.IsBusy = false;
                        Status.IsFaulted = true;
                        Status.FaultReason = extend ? CylinderFaultReason.ExtendTimeout : CylinderFaultReason.RetractTimeout;
                        Status.StatusMessage = faultMsg;
                        Status.HasSensor = true;
                        Logs.LogError(faultMsg);
                        return false;
                    }
                }
                else // 无传感器模式
                {
                    Logs.LogInfo($"气缸 {CylinderId} 无传感器模式，动作持续时间 {Config.MoveDurationMs}ms");
                    if (Config.SingleOutput.HasValue)
                    {
                        SetOutput(Config.SingleOutput.Value, extend);
                    }
                    await Task.Delay(Config.MoveDurationMs, ct);
                    Status.IsExtended = extend;
                    Status.IsRetracted = !extend;
                    Status.IsBusy = false;
                    Status.IsFaulted = false;
                    Status.FaultReason = CylinderFaultReason.None;
                    Status.StatusMessage = $"{CylinderId} {(extend ? "伸出" : "缩回")} 完成";
                    Status.HasSensor = false;
                    Logs.LogInfo(Status.StatusMessage);
                    return true;
                }
               
            }
            catch (OperationCanceledException)
            {
                // 操作被外部取消
                Status.IsBusy = false;
                Status.IsFaulted = false;
                Status.StatusMessage = $"{CylinderId} {(extend ? "伸出" : "缩回")} 被取消";
                Logs.LogError(Status.StatusMessage);
                // 关闭所有相关输出
                if (Config.ExtendOutput.HasValue) SetOutput(Config.ExtendOutput.Value, false);
                if (Config.RetractOutput.HasValue) SetOutput(Config.RetractOutput.Value, false);
                return false;
            }
            catch (Exception ex)
            {
                Status.IsBusy = false;
                Status.IsFaulted = true;
                Status.FaultReason = CylinderFaultReason.Other;
                Status.StatusMessage = $"{CylinderId} 错误: {ex.Message}";
                Logs.LogError(Status.StatusMessage);
                Status.HasSensor = (SensorType == SensorType.DualSensor);
                return false;
            }
        }

        public async Task<bool> ResetAsync(CancellationToken ct = default)
        {
            Logs.LogInfo($"气缸 {CylinderId} 开始复位");
            return await Task.Run(async () =>
            {
                if (SensorType == SensorType.None)
                {
                    return true;
                }

                if (!Status.IsFaulted)
                {
                    return false;
                }

                if (Config.ExtendOutput.HasValue)
                    SetOutput(Config.ExtendOutput.Value, false);
                if (Config.RetractOutput.HasValue)
                    SetOutput(Config.RetractOutput.Value, true);

                await Task.Delay(100, ct);

                Status.IsExtended = false;
                Status.IsRetracted = true;
                Status.IsBusy = false;
                Status.IsFaulted = false;
                Status.FaultReason = CylinderFaultReason.None;
                Status.StatusMessage = $"{CylinderId} 已复位（缩回）";
                Logs.LogInfo(Status.StatusMessage);
                Status.HasSensor = true;

                return true;
            });
        }

        public void SetDebugNoSensor(bool enabled)
        {
            Config.IsDebugNoSensor = enabled;
            Logs.LogInfo($"气缸 {CylinderId} 调试模式设置为 {(enabled ? "开启" : "关闭")}");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            PollTimer?.Dispose();
            Logs.LogInfo($"气缸 {CylinderId} 已释放");
        }
    }

        }





