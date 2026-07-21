using Hardware.ControlCard.Base;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Services;
using Logger;
using System;
using System.Text;
using System.Threading;

namespace Application.Run.Operation.Sync
{
    /// <summary>三路真空同步：建真空 / 破真空，FSM 内 tick 轮询完成。</summary>
    public class OperationSyncVacuum
    {
        private const int PollDelayMs = 50;
        private const int PumpStartTimeoutMs = 30000;
        private const int PressureTimeoutMs = 10000;
        private const int DefaultReleaseTimeoutMs = 10000;

        private readonly IControlCard _controlCard;
        private readonly ICylinderManager _cylinderManager;

        private sealed class ChannelConfig
        {
            public CylinderType MainValve;
            public CylinderType PressureGauge;
            public CylinderType BreakValve;
            public CylinderType PumpStartStop;
            public DI PressureDi;
            public DI OverLoadAlarmDi;
            public DI CoolingWaterDi;
            public DI TempAbnormalDi;
            public DI WaterLeakDi;
            public DI RunningStatusDi;
            public string Name;
            public int PumpIndex;
        }

        private static readonly ChannelConfig[] Channels =
        {
            new ChannelConfig
            {
                MainValve = CylinderType.VacuumMainControlValve1_Sol,
                PressureGauge = CylinderType.VacuumPressureGauge1_Sol,
                BreakValve = CylinderType.TurntableVacuum1Break_Sol,
                PumpStartStop = CylinderType.VacuumPump1StartStop,
                PressureDi = DI.PanelVacuumPressureGauge1_Vacuum1,
                OverLoadAlarmDi = DI.VacuumPump1OverLoadAlarm,
                CoolingWaterDi = DI.PumpCoolingWaterDetection,
                TempAbnormalDi = DI.VacuumPumpTemperatureAbnormalAlarm,
                WaterLeakDi = DI.VacuumPumpWaterLeakAlarm,
                RunningStatusDi = DI.VacuumPump1RunningStatus,
                Name = "1",
                PumpIndex = 1
            },
            new ChannelConfig
            {
                MainValve = CylinderType.VacuumMainControlValve2_Sol,
                PressureGauge = CylinderType.VacuumPressureGauge2_Sol,
                BreakValve = CylinderType.TurntableVacuum2Break_Sol,
                PumpStartStop = CylinderType.VacuumPump2StartStop,
                PressureDi = DI.PanelVacuumPressureGauge2_Vacuum2,
                OverLoadAlarmDi = DI.VacuumPump2OverLoadAlarm,
                CoolingWaterDi = DI.PumpCoolingWaterDetection,
                TempAbnormalDi = DI.VacuumPumpTemperatureAbnormalAlarm,
                WaterLeakDi = DI.VacuumPumpWaterLeakAlarm,
                RunningStatusDi = DI.VacuumPump2RunningStatus,
                Name = "2",
                PumpIndex = 2
            },
            new ChannelConfig
            {
                MainValve = CylinderType.VacuumMainControlValve3_Sol,
                PressureGauge = CylinderType.VacuumPressureGauge3_Sol,
                BreakValve = CylinderType.TurntableVacuum3Break_Sol,
                PumpStartStop = CylinderType.VacuumPump3StartStop,
                PressureDi = DI.PanelVacuumPressureGauge3_Vacuum3,
                OverLoadAlarmDi = DI.VacuumPump3OverLoadAlarm,
                CoolingWaterDi = DI.PumpCoolingWaterDetection,
                TempAbnormalDi = DI.VacuumPumpTemperatureAbnormalAlarm,
                WaterLeakDi = DI.VacuumPumpWaterLeakAlarm,
                RunningStatusDi = DI.VacuumPump3RunningStatus,
                Name = "3",
                PumpIndex = 3
            }
        };

        private enum Mode { Idle, Build, Break }

        private enum BuildPhase
        {
            CheckAlarm,
            StartPump,
            WaitPumpRunning,
            CloseGauge,
            CloseBreak,
            OpenMain,
            WaitPressure,
            Done
        }

        /// <summary>单路建真空相位与计时（三路并行，与 Break 串行状态分离）。</summary>
        private struct BuildChannelState
        {
            public BuildPhase Phase;
            public DateTime PhaseStartedUtc;
            public int PumpWaitSnapshotAtMs;
            public int LoggedPhaseKey;
        }

        private enum BreakPhase
        {
            CloseMain,
            WaitCloseDelay,
            OpenGauge,
            OpenBreak,
            WaitExhaustDelay,
            WaitAtmosphere,
            StopPump,
            WaitPumpStopped
        }

        private Mode _mode = Mode.Idle;
        private int _channelIndex;
        private int _subPhase;
        private DateTime _phaseStartedUtc;
        private DateTime _delayUntilUtc;
        private bool _failed;
        private string _failReason;

        private int _closeDelayMs = 500;
        private int _exhaustDelayMs = 2000;
        private int _releaseTimeoutMs = DefaultReleaseTimeoutMs;
        private int _postBreakDelayMs = 300;
        private readonly BuildChannelState[] _build = new BuildChannelState[3];
        /// <summary>破真空仅单路时通道下标 0..2；-1 表示三路依次破。</summary>
        private int _breakOnlyChannel = -1;

        public OperationSyncVacuum(IControlCard controlCard, ICylinderManager cylinderManager)
        {
            _controlCard = controlCard;
            _cylinderManager = cylinderManager;
        }

        /// <summary>是否正在建真空或破真空中。</summary>
        public bool IsBusy => _mode != Mode.Idle;
        /// <summary>最近一次操作是否已失败。</summary>
        public bool HasFailed => _failed;
        /// <summary>失败原因，供 FSM 打日志。</summary>
        public string FailReason => _failReason;

        /// <summary>清空模式与失败状态。</summary>
        public void Reset()
        {
            _mode = Mode.Idle;
            _channelIndex = 0;
            _subPhase = 0;
            _failed = false;
            _failReason = null;
            _breakOnlyChannel = -1;
        }

        /// <summary>并行对三路通道启动建真空流程。</summary>
        public bool BeginBuildAll()
        {
            Reset();
            _mode = Mode.Build;
            for (var i = 0; i < Channels.Length; i++)
                _build[i].Phase = BuildPhase.CheckAlarm;
            Logs.LogInfo("[SyncVacuum] 开始建真空");
            return true;
        }

        /// <summary>仅对指定通道（1..3）启动建真空；其余通道标为 Done。</summary>
        public bool BeginBuildChannel(int channel1to3)
        {
            if (channel1to3 < 1 || channel1to3 > Channels.Length)
            {
                _failed = true;
                _failReason = "建真空通道号无效: " + channel1to3;
                Logs.LogError("[SyncVacuum] " + _failReason);
                return false;
            }

            Reset();
            _mode = Mode.Build;
            var idx = channel1to3 - 1;
            for (var i = 0; i < Channels.Length; i++)
                _build[i].Phase = i == idx ? BuildPhase.CheckAlarm : BuildPhase.Done;
            Logs.LogInfo("[SyncVacuum] 开始建真空 ch=" + channel1to3);
            return true;
        }

        /// <summary>依次对三路通道启动破真空；延迟参数来自 OperationConfig。</summary>
        public bool BeginBreakAll(int closeDelayMs = 500, int exhaustDelayMs = 2000, int postBreakDelayMs = 300)
        {
            Reset();
            _mode = Mode.Break;
            _breakOnlyChannel = -1;
            _channelIndex = 0;
            _subPhase = (int)BreakPhase.CloseMain;
            _closeDelayMs = closeDelayMs > 0 ? closeDelayMs : 500;
            _exhaustDelayMs = exhaustDelayMs > 0 ? exhaustDelayMs : 2000;
            _postBreakDelayMs = postBreakDelayMs > 0 ? postBreakDelayMs : 300;
            _releaseTimeoutMs = DefaultReleaseTimeoutMs;
            _phaseStartedUtc = DateTime.UtcNow;
            Logs.LogInfo("[SyncVacuum] 开始破真空");
            return true;
        }

        /// <summary>仅对指定通道（1..3）启动破真空。</summary>
        public bool BeginBreakChannel(int channel1to3, int closeDelayMs = 500, int exhaustDelayMs = 2000, int postBreakDelayMs = 300)
        {
            if (channel1to3 < 1 || channel1to3 > Channels.Length)
            {
                _failed = true;
                _failReason = "破真空通道号无效: " + channel1to3;
                Logs.LogError("[SyncVacuum] " + _failReason);
                return false;
            }

            Reset();
            _mode = Mode.Break;
            _breakOnlyChannel = channel1to3 - 1;
            _channelIndex = _breakOnlyChannel;
            _subPhase = (int)BreakPhase.CloseMain;
            _closeDelayMs = closeDelayMs > 0 ? closeDelayMs : 500;
            _exhaustDelayMs = exhaustDelayMs > 0 ? exhaustDelayMs : 2000;
            _postBreakDelayMs = postBreakDelayMs > 0 ? postBreakDelayMs : 300;
            _releaseTimeoutMs = DefaultReleaseTimeoutMs;
            _phaseStartedUtc = DateTime.UtcNow;
            Logs.LogInfo("[SyncVacuum] 开始破真空 ch=" + channel1to3);
            return true;
        }

        /// <summary>采集三路泵 OUT/反馈/表压 + 泵水阀的位签名，供边沿检测。</summary>
        public ulong CapturePumpStateSignature() => BuildPumpStateSignature();

        /// <summary>记录三路泵与全局水阀/液位的硬件快照（只读 IO，不发令）。</summary>
        public void LogHardwareSnapshot(string context)
        {
            var io = _controlCard.IOEntity;
            var sb = new StringBuilder();
            sb.Append("[SyncVacuum] 泵态快照 ").Append(context).Append(": ");
            for (var i = 0; i < Channels.Length; i++)
            {
                if (i > 0) sb.Append(" | ");
                AppendChannelSnapshot(sb, Channels[i], io);
            }
            AppendGlobalPumpSnapshot(sb, io);
            Logs.LogInfo(sb.ToString());
        }

        /// <summary>与上次签名比较，仅在泵 OUT/反馈/表压或泵水阀变化时打 Info。</summary>
        public bool TryLogPumpStateChange(string context, ref ulong lastSig)
        {
            var sig = BuildPumpStateSignature();
            if (sig == lastSig)
                return false;

            var io = _controlCard.IOEntity;
            var changes = new StringBuilder();
            for (var i = 0; i < Channels.Length; i++)
                AppendChannelStateChanges(changes, Channels[i], io, lastSig, sig, i);

            AppendWaterValveChange(changes, lastSig, sig);

            Logs.LogInfo("[SyncVacuum] 泵态变化 " + context + ": " + changes);
            lastSig = sig;
            return true;
        }

        /// <summary>轮询建/破真空是否全部完成；失败时返回 false。</summary>
        public bool PollComplete()
        {
            if (_failed)
                return false;

            if (_mode == Mode.Idle)
                return true;

            if (_mode == Mode.Build)
                return PollBuild();

            if (_mode == Mode.Break)
                return PollBreak();

            return true;
        }

        private bool PollBuild()
        {
            for (var i = 0; i < Channels.Length; i++)
            {
                if (_build[i].Phase == BuildPhase.Done)
                    continue;

                var ch = Channels[i];
                var phase = _build[i].Phase;
                TryLogBuildPhaseEntry(ch, phase, i);

                switch (phase)
                {
                    case BuildPhase.CheckAlarm:
                        if (!CheckPumpAlarmsOk(ch))
                        {
                            LogHardwareSnapshot("建真空报警门禁失败 P" + ch.Name);
                            return Fail(FormatAlarmGateFailReason(ch), ch, i);
                        }
                        _build[i].Phase = BuildPhase.StartPump;
                        break;

                    case BuildPhase.StartPump:
                        if (!_controlCard.IOEntity[ch.RunningStatusDi].Value)
                        {
                            Logs.LogInfo("[SyncVacuum] 真空泵" + ch.Name + "已在运行状态");
                            _build[i].Phase = BuildPhase.CloseGauge;
                            break;
                        }

                        Logs.LogInfo("[真空诊断] Sync 步骤1=启泵(尚未开主控阀) P" + ch.Name);
                        Logs.LogInfo("[SyncVacuum] 启动真空泵" + ch.Name);
                        var startPumpError = PulseStartVacuumPump(ch);
                        if (startPumpError != null)
                            return Fail(startPumpError, ch, i);
                        LogHardwareSnapshot("启泵命令已发 P" + ch.Name);
                        _build[i].PhaseStartedUtc = DateTime.UtcNow;
                        _build[i].PumpWaitSnapshotAtMs = 5000;
                        _build[i].Phase = BuildPhase.WaitPumpRunning;
                        break;

                    case BuildPhase.WaitPumpRunning:
                        if (!_controlCard.IOEntity[ch.RunningStatusDi].Value)
                        {
                            Logs.LogInfo("[SyncVacuum] 真空泵" + ch.Name + "已成功启动");
                            LogHardwareSnapshot("启泵成功 P" + ch.Name);
                            _build[i].Phase = BuildPhase.CloseGauge;
                            break;
                        }
                        if (BuildElapsedMs(i) > PumpStartTimeoutMs)
                        {
                            LogHardwareSnapshot("启泵超时 P" + ch.Name);
                            return Fail(FormatPumpStartTimeoutReason(ch, i), ch, i);
                        }
                        var waitMs = (int)BuildElapsedMs(i);
                        if (waitMs >= _build[i].PumpWaitSnapshotAtMs)
                        {
                            LogHardwareSnapshot("等待运行反馈 " + waitMs + "ms P" + ch.Name);
                            _build[i].PumpWaitSnapshotAtMs += 5000;
                        }
                        break;

                    case BuildPhase.CloseGauge:
                        Logs.LogInfo("[真空诊断] Sync 步骤2=关压力表阀 P" + ch.Name);
                        Logs.LogInfo("[SyncVacuum] 关闭压力表电磁阀" + ch.Name);
                        _cylinderManager.GetCylinder(ch.PressureGauge).RetractAsync(default).GetAwaiter().GetResult();
                        _build[i].Phase = BuildPhase.CloseBreak;
                        break;

                    case BuildPhase.CloseBreak:
                        Logs.LogInfo("[真空诊断] Sync 步骤3=关破真空阀 P" + ch.Name);
                        Logs.LogInfo("[SyncVacuum] 关闭破真空阀" + ch.Name);
                        _cylinderManager.GetCylinder(ch.BreakValve).RetractAsync(default).GetAwaiter().GetResult();
                        _build[i].Phase = BuildPhase.OpenMain;
                        break;

                    case BuildPhase.OpenMain:
                        Logs.LogInfo("[真空诊断] Sync 步骤4=开真空主控阀(此时才开吸真空) P" + ch.Name);
                        Logs.LogInfo("[SyncVacuum] 打开真空主控阀" + ch.Name);
                        _cylinderManager.GetCylinder(ch.MainValve).ExtendAsync(default).GetAwaiter().GetResult();
                        _build[i].PhaseStartedUtc = DateTime.UtcNow;
                        _build[i].Phase = BuildPhase.WaitPressure;
                        break;

                    case BuildPhase.WaitPressure:
                        if (!_controlCard.IOEntity[ch.PressureDi].Value)
                        {
                            Logs.LogInfo("[SyncVacuum] 真空压力" + ch.Name + "已建立");
                            _build[i].Phase = BuildPhase.Done;
                            _build[i].LoggedPhaseKey = -1;
                            break;
                        }
                        if (BuildElapsedMs(i) > PressureTimeoutMs)
                        {
                            LogHardwareSnapshot("表压超时 P" + ch.Name);
                            return Fail(FormatPressureTimeoutReason(ch, i), ch, i);
                        }
                        break;

                    default:
                        return Fail("未知建真空阶段: " + phase, ch, i);
                }
            }

            for (var i = 0; i < Channels.Length; i++)
            {
                if (_build[i].Phase != BuildPhase.Done)
                    return Continue();
            }

            Logs.LogInfo("[SyncVacuum] 建真空完成");
            Reset();
            return true;
        }

        private bool PollBreak()
        {
            if (_channelIndex >= Channels.Length)
            {
                if (_subPhase == -1)
                {
                    if (DateTime.UtcNow < _delayUntilUtc)
                        return Continue();
                    Logs.LogInfo("[SyncVacuum] 破真空完成");
                    Reset();
                    return true;
                }

                _delayUntilUtc = DateTime.UtcNow.AddMilliseconds(_postBreakDelayMs);
                _subPhase = -1;
                return Continue();
            }

            var ch = Channels[_channelIndex];
            var phase = (BreakPhase)_subPhase;

            switch (phase)
            {
                case BreakPhase.CloseMain:
                    _cylinderManager.GetCylinder(ch.MainValve).RetractAsync(default).GetAwaiter().GetResult();
                    _delayUntilUtc = DateTime.UtcNow.AddMilliseconds(_closeDelayMs);
                    _subPhase = (int)BreakPhase.WaitCloseDelay;
                    return Continue();

                case BreakPhase.WaitCloseDelay:
                    if (DateTime.UtcNow < _delayUntilUtc)
                        return Continue();
                    _subPhase = (int)BreakPhase.OpenGauge;
                    return Continue();

                case BreakPhase.OpenGauge:
                    _cylinderManager.GetCylinder(ch.PressureGauge).ExtendAsync(default).GetAwaiter().GetResult();
                    _subPhase = (int)BreakPhase.OpenBreak;
                    return Continue();

                case BreakPhase.OpenBreak:
                    Logs.LogInfo("[SyncVacuum] 打开转盘真空破" + ch.Name);
                    _cylinderManager.GetCylinder(ch.BreakValve).ExtendAsync(default).GetAwaiter().GetResult();
                    _delayUntilUtc = DateTime.UtcNow.AddMilliseconds(_exhaustDelayMs);
                    _subPhase = (int)BreakPhase.WaitExhaustDelay;
                    return Continue();

                case BreakPhase.WaitExhaustDelay:
                    if (DateTime.UtcNow < _delayUntilUtc)
                        return Continue();
                    _phaseStartedUtc = DateTime.UtcNow;
                    _subPhase = (int)BreakPhase.WaitAtmosphere;
                    return Continue();

                case BreakPhase.WaitAtmosphere:
                    if (_controlCard.IOEntity[ch.PressureDi].Value)
                    {
                        _subPhase = (int)BreakPhase.StopPump;
                        return Continue();
                    }
                    if (ElapsedMs() > _releaseTimeoutMs)
                    {
                        _cylinderManager.GetCylinder(ch.BreakValve).RetractAsync(default).GetAwaiter().GetResult();
                        return Fail("破真空" + ch.Name + "恢复常压超时");
                    }
                    return Continue();

                case BreakPhase.StopPump:
                    if (_controlCard.IOEntity[ch.RunningStatusDi].Value)
                    {
                        Logs.LogInfo("[SyncVacuum] 真空泵" + ch.Name + "已在关闭状态");
                        AdvanceBreakChannel();
                        return Continue();
                    }

                    Logs.LogInfo("[SyncVacuum] 关闭真空泵" + ch.Name);
                    _cylinderManager.GetCylinder(ch.PumpStartStop).RetractAsync(default).GetAwaiter().GetResult();
                    _phaseStartedUtc = DateTime.UtcNow;
                    _subPhase = (int)BreakPhase.WaitPumpStopped;
                    return Continue();

                case BreakPhase.WaitPumpStopped:
                    if (_controlCard.IOEntity[ch.RunningStatusDi].Value)
                    {
                        Logs.LogInfo("[SyncVacuum] 真空泵" + ch.Name + "已关闭");
                        AdvanceBreakChannel();
                        return Continue();
                    }
                    if (ElapsedMs() > PumpStartTimeoutMs)
                        return Fail("真空泵" + ch.Name + "关闭超时");
                    return Continue();
            }

            return Fail("未知破真空阶段: " + phase);
        }

        /// <summary>破真空单路完成后推进：单通道模式直接结束三路循环，否则进下一通道。</summary>
        private void AdvanceBreakChannel()
        {
            if (_breakOnlyChannel >= 0)
            {
                _channelIndex = Channels.Length;
                _subPhase = (int)BreakPhase.CloseMain;
                return;
            }

            _channelIndex++;
            _subPhase = (int)BreakPhase.CloseMain;
        }

        private void TryLogBuildPhaseEntry(ChannelConfig ch, BuildPhase phase, int channelIndex)
        {
            var key = channelIndex * 100 + (int)phase;
            if (_build[channelIndex].LoggedPhaseKey == key)
                return;
            _build[channelIndex].LoggedPhaseKey = key;
            Logs.LogInfo("[SyncVacuum] P" + ch.Name + " 进入阶段=" + phase);
        }

        /// <summary>报警门禁失败单行：含四路 DI raw，便于 grep 定性。</summary>
        private string FormatAlarmGateFailReason(ChannelConfig ch)
        {
            var io = _controlCard.IOEntity;
            return "真空泵" + ch.Name + "存在报警，无法启动 " +
                   "过载Raw=" + io[ch.OverLoadAlarmDi].Value +
                   " 泵冷水Raw=" + io[ch.CoolingWaterDi].Value +
                   " 温异Raw=" + io[ch.TempAbnormalDi].Value +
                   " 漏水Raw=" + io[ch.WaterLeakDi].Value;
        }

        /// <summary>启泵超时单行：OUT/运行 DI/报警 DI raw + 已耗时。</summary>
        private string FormatPumpStartTimeoutReason(ChannelConfig ch, int channelIndex)
        {
            var io = _controlCard.IOEntity;
            var outVal = io.OUTCollection[(int)GetPumpStartStopDo(ch.PumpIndex)].Value;
            var runVal = io[ch.RunningStatusDi].Value;
            return "真空泵" + ch.Name + "启动超时 elapsed=" + (int)BuildElapsedMs(channelIndex) + "ms " +
                   "OUT=" + outVal + " RunningDI=" + runVal +
                   " 过载=" + io[ch.OverLoadAlarmDi].Value +
                   " 泵冷水=" + io[ch.CoolingWaterDi].Value +
                   " 温异=" + io[ch.TempAbnormalDi].Value +
                   " 漏水=" + io[ch.WaterLeakDi].Value;
        }

        /// <summary>表压超时单行：PressureDI raw + 主控阀软件伸出态。</summary>
        private string FormatPressureTimeoutReason(ChannelConfig ch, int channelIndex)
        {
            var io = _controlCard.IOEntity;
            var mainExtended = _cylinderManager.GetCylinder(ch.MainValve).Status.IsExtended;
            return "真空压力" + ch.Name + "建立超时 elapsed=" + (int)BuildElapsedMs(channelIndex) + "ms " +
                   "PressureDI=" + io[ch.PressureDi].Value +
                   " MainValveIsExtended=" + mainExtended;
        }

        private bool CheckPumpAlarmsOk(ChannelConfig ch)
        {
            return _controlCard.IOEntity[ch.OverLoadAlarmDi].Value
                && _controlCard.IOEntity[ch.CoolingWaterDi].Value
                && _controlCard.IOEntity[ch.TempAbnormalDi].Value
                && _controlCard.IOEntity[ch.WaterLeakDi].Value;
        }

        /// <summary>无传感器启停阀冷启动：MachineIO 直写 OUT 后软件 IsExtended 可能仍为 true，须先 Retract 再 Extend。</summary>
        /// <returns>失败原因；null 表示阀动作成功。</returns>
        private string PulseStartVacuumPump(ChannelConfig ch)
        {
            var pumpDo = GetPumpStartStopDo(ch.PumpIndex);
            var hardwareStopped = _controlCard.IOEntity.OUTCollection[(int)pumpDo].Value;
            Logs.LogInfo("[SyncVacuum] 真空泵" + ch.Name + " 硬件OUT停止=" + hardwareStopped);

            var pump = _cylinderManager.GetCylinder(ch.PumpStartStop);
            if (!pump.RetractAsync(default).GetAwaiter().GetResult())
                return "真空泵" + ch.Name + "复位启停阀失败";
            if (!pump.ExtendAsync(default).GetAwaiter().GetResult())
                return "真空泵" + ch.Name + "启动启停阀失败";
            return null;
        }

        /// <summary>按泵序号返回启停 DO（OUT true=停止，false=运行）。</summary>
        private static DO GetPumpStartStopDo(int pumpIndex)
        {
            switch (pumpIndex)
            {
                case 1: return DO.VacuumPump1StartStop;
                case 2: return DO.VacuumPump2StartStop;
                case 3: return DO.VacuumPump3StartStop;
                default: throw new ArgumentOutOfRangeException(nameof(pumpIndex), pumpIndex, "无效的真空泵序号");
            }
        }

        private ulong BuildPumpStateSignature()
        {
            ulong sig = 0;
            var io = _controlCard.IOEntity;
            for (var i = 0; i < Channels.Length; i++)
            {
                var ch = Channels[i];
                var outStopped = io.OUTCollection[(int)GetPumpStartStopDo(ch.PumpIndex)].Value;
                var runStopped = io[ch.RunningStatusDi].Value;
                var hasPressure = !io[ch.PressureDi].Value;
                var baseBit = i * 3;
                if (outStopped) sig |= 1UL << baseBit;
                if (runStopped) sig |= 1UL << (baseBit + 1);
                if (hasPressure) sig |= 1UL << (baseBit + 2);
            }

            if (IsPumpWaterValveOpen(io))
                sig |= 1UL << 9;

            return sig;
        }

        private static bool IsPumpWaterValveOpen(IOEntity io)
        {
            // 与真空泵启停一致：OUT false 表示阀开启（Level.Open）
            return !io.OUTCollection[(int)DO.VacuumPumpWaterValve].Value;
        }

        private static bool IsHighLiquidLevelAlarm(IOEntity io)
        {
            // 低电平有效：IN false 表示高液位报警
            return !io[DI.HighLiquidLevelAlarm].Value;
        }

        private static void AppendChannelSnapshot(StringBuilder sb, ChannelConfig ch, IOEntity io)
        {
            var outStopped = io.OUTCollection[(int)GetPumpStartStopDo(ch.PumpIndex)].Value;
            var runStopped = io[ch.RunningStatusDi].Value;
            var overloadOk = io[ch.OverLoadAlarmDi].Value;
            var hasPressure = !io[ch.PressureDi].Value;

            sb.Append("P").Append(ch.Name)
                .Append(" 命令").Append(outStopped ? "停" : "运行")
                .Append(" 反馈").Append(runStopped ? "停" : "运行")
                .Append(" 过载").Append(overloadOk ? "OK" : "报警")
                .Append(" 表压").Append(hasPressure ? "有" : "无");
        }

        private void AppendGlobalPumpSnapshot(StringBuilder sb, IOEntity io)
        {
            sb.Append(" | SyncBusy=").Append(IsBusy ? "是" : "否")
                .Append(" 泵水阀OUT").Append(IsPumpWaterValveOpen(io) ? "开" : "关")
                .Append(" 高液位").Append(IsHighLiquidLevelAlarm(io) ? "报警" : "正常");
        }

        private static void AppendChannelStateChanges(
            StringBuilder changes, ChannelConfig ch, IOEntity io, ulong oldSig, ulong newSig, int channelIndex)
        {
            var baseBit = channelIndex * 3;
            var outMask = 1UL << baseBit;
            var runMask = 1UL << (baseBit + 1);
            var pressureMask = 1UL << (baseBit + 2);

            if ((oldSig & outMask) != (newSig & outMask))
            {
                if (changes.Length > 0) changes.Append(' ');
                var wasStop = (oldSig & outMask) != 0;
                var nowStop = (newSig & outMask) != 0;
                changes.Append("P").Append(ch.Name).Append("泵OUT变化 ")
                    .Append(wasStop ? "命令停" : "命令运行").Append("→")
                    .Append(nowStop ? "命令停" : "命令运行");
            }

            if ((oldSig & runMask) != (newSig & runMask))
            {
                if (changes.Length > 0) changes.Append(' ');
                var wasStop = (oldSig & runMask) != 0;
                var nowStop = (newSig & runMask) != 0;
                changes.Append("P").Append(ch.Name).Append("泵反馈变化 ")
                    .Append(wasStop ? "反馈停" : "反馈运行").Append("→")
                    .Append(nowStop ? "反馈停" : "反馈运行");
            }

            if ((oldSig & pressureMask) != (newSig & pressureMask))
            {
                if (changes.Length > 0) changes.Append(' ');
                var wasHas = (oldSig & pressureMask) != 0;
                var nowHas = (newSig & pressureMask) != 0;
                changes.Append("P").Append(ch.Name).Append("表压变化 ")
                    .Append(wasHas ? "有" : "无").Append("→")
                    .Append(nowHas ? "有" : "无");
            }
        }

        private static void AppendWaterValveChange(StringBuilder changes, ulong oldSig, ulong newSig)
        {
            const ulong waterMask = 1UL << 9;
            if ((oldSig & waterMask) == (newSig & waterMask))
                return;

            if (changes.Length > 0) changes.Append(' ');
            var wasOpen = (oldSig & waterMask) != 0;
            var nowOpen = (newSig & waterMask) != 0;
            changes.Append("泵水阀变化 ")
                .Append(wasOpen ? "开" : "关").Append("→")
                .Append(nowOpen ? "开" : "关")
                .Append("（非停泵）");
        }

        private double ElapsedMs() => (DateTime.UtcNow - _phaseStartedUtc).TotalMilliseconds;

        private double BuildElapsedMs(int channelIndex) =>
            (DateTime.UtcNow - _build[channelIndex].PhaseStartedUtc).TotalMilliseconds;

        private bool Continue()
        {
            Thread.Sleep(PollDelayMs);
            return false;
        }

        /// <summary>标记失败、打全量快照与 Error；可选附带当前通道。</summary>
        private bool Fail(string reason, ChannelConfig ch = null, int buildChannelIndex = -1)
        {
            var snapshotCh = ch ?? (_channelIndex < Channels.Length ? Channels[_channelIndex] : null);
            if (snapshotCh != null)
                LogHardwareSnapshot("失败 " + reason + " P" + snapshotCh.Name);

            string phaseSuffix;
            if (_mode == Mode.Build && buildChannelIndex >= 0)
                phaseSuffix = " P" + Channels[buildChannelIndex].Name + " phase=" + _build[buildChannelIndex].Phase;
            else if (_mode == Mode.Break && _channelIndex < Channels.Length)
                phaseSuffix = " P" + Channels[_channelIndex].Name + " phase=" + (BreakPhase)_subPhase;
            else
                phaseSuffix = string.Empty;

            _failed = true;
            _failReason = reason;
            Logs.LogError("[SyncVacuum] " + reason + phaseSuffix);
            _mode = Mode.Idle;
            return false;
        }
    }
}