using Application.PLC.Interfaces;
using Hardware.ControlCard.Base;
using Logger;
using System;

namespace Application.Run.Operation.Sync
{
    /// <summary>OPC UA 上下料握手：按名读写缓存、等待 IN、清 OUT 矩阵；FSM tick 轮询。</summary>
    public sealed class OperationSyncPlcHandler
    {
        public const int HandshakeTimeoutMs = 120000;
        private const int SnapshotIntervalMs = 5000;

        public static class Names
        {
            public const string InVac1On = "PlcIn_RequestVacuum1On";
            public const string InVac2On = "PlcIn_RequestVacuum2On";
            public const string InVac3On = "PlcIn_RequestVacuum3On";
            public const string InVac1Off = "PlcIn_RequestVacuum1Off";
            public const string InVac2Off = "PlcIn_RequestVacuum2Off";
            public const string InVac3Off = "PlcIn_RequestVacuum3Off";
            public const string InLoadingComplete = "PlcIn_LoadingComplete";
            public const string InUnloadingComplete = "PlcIn_UnloadingComplete";
            public const string InLoadingReady = "PlcIn_LoadingReady";
            public const string InUnloadingReady = "PlcIn_UnloadingReady";
            public const string InSpinTable = "PlcIn_SpinTableRequest";

            public const string OutVac1OnFin = "PlcOut_Vacuum1OnFinished";
            public const string OutVac2OnFin = "PlcOut_Vacuum2OnFinished";
            public const string OutVac3OnFin = "PlcOut_Vacuum3OnFinished";
            public const string OutVac1OffFin = "PlcOut_Vacuum1OffFinished";
            public const string OutVac2OffFin = "PlcOut_Vacuum2OffFinished";
            public const string OutVac3OffFin = "PlcOut_Vacuum3OffFinished";
            public const string OutLoadingRequest = "PlcOut_LoadingRequest";
            public const string OutUnloadingRequest = "PlcOut_UnloadingRequest";
            public const string OutSpinTable = "PlcOut_SpinTable";
            public const string OutTableReady = "PlcOut_TableReady";
        }

        private static readonly string[] RequiredVars =
        {
            Names.InVac1On, Names.InVac2On, Names.InVac3On,
            Names.InVac1Off, Names.InVac2Off, Names.InVac3Off,
            Names.InLoadingComplete, Names.InUnloadingComplete,
            Names.InLoadingReady, Names.InUnloadingReady, Names.InSpinTable,
            Names.OutVac1OnFin, Names.OutVac2OnFin, Names.OutVac3OnFin,
            Names.OutVac1OffFin, Names.OutVac2OffFin, Names.OutVac3OffFin,
            Names.OutLoadingRequest, Names.OutUnloadingRequest,
            Names.OutSpinTable, Names.OutTableReady
        };

        private readonly IPlcService _plc;
        private readonly IControlCard _controlCard;

        private string _waitInName;
        private DateTime _waitStartedUtc;
        private DateTime _lastSnapshotUtc;
        private string _failReason;
        private bool _failed;

        public OperationSyncPlcHandler(IPlcService plc, IControlCard controlCard)
        {
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
            _controlCard = controlCard ?? throw new ArgumentNullException(nameof(controlCard));
        }

        /// <summary>最近一次失败原因。</summary>
        public string FailReason => _failReason;

        /// <summary>是否已失败。</summary>
        public bool HasFailed => _failed;

        /// <summary>DI32 Handler 移载安全：true=PLC 侧缩回，PC 可动非 Table 轴。</summary>
        public bool IsTransferSafe =>
            _controlCard.IOEntity[DI.HandlerTransferSafetyDetection].Value;

        /// <summary>校验连接与必需变量已配置；失败写 FailReason。</summary>
        public bool EnsureReady()
        {
            _failed = false;
            _failReason = null;

            if (_plc == null || !_plc.IsConnected)
            {
                return Fail("PLC未连接");
            }

            foreach (var name in RequiredVars)
            {
                if (!_plc.HasVariable(name))
                    return Fail("缺少PLC变量配置: " + name);

                var v = _plc.GetVariable(name);
                if (v == null || !v.IsValid)
                    return Fail("PLC变量无效(未读到缓存): " + name);
            }

            Logs.LogInfo("[SyncPlc] EnsureReady OK");
            return true;
        }

        /// <summary>读 Bool IN；无效时失败。</summary>
        public bool TryReadIn(string name, out bool value)
        {
            value = false;
            if (!_plc.IsConnected || !_plc.HasVariable(name))
            {
                Fail("读IN失败(未连接或缺配置): " + name);
                return false;
            }

            var v = _plc.GetVariable(name);
            if (v == null || !v.IsValid)
            {
                Fail("读IN失败(无效): " + name);
                return false;
            }

            value = v.GetBool();
            return true;
        }

        /// <summary>写 Bool OUT；写失败返回 false。</summary>
        public bool WriteOut(string name, bool value)
        {
            if (!_plc.IsConnected || !_plc.HasVariable(name))
                return Fail("写OUT失败(未连接或缺配置): " + name);

            try
            {
                var ok = _plc.WriteVariableAsync(name, value).GetAwaiter().GetResult();
                if (!ok)
                    return Fail("写OUT返回失败: " + name + "=" + value);

                Logs.LogInfo("[SyncPlc] WriteOut " + name + "=" + value);
                return true;
            }
            catch (Exception ex)
            {
                return Fail("写OUT异常 " + name + ": " + ex.Message);
            }
        }

        /// <summary>开始等待指定 IN 为 True（120s 超时）。</summary>
        public void BeginWaitInTrue(string inName)
        {
            _failed = false;
            _failReason = null;
            _waitInName = inName;
            _waitStartedUtc = DateTime.UtcNow;
            _lastSnapshotUtc = DateTime.MinValue;
            Logs.LogInfo("[SyncPlc] 开始等待 IN " + inName + " timeoutMs=" + HandshakeTimeoutMs);
        }

        /// <summary>轮询等待：完成返回 true；超时/失败 HasFailed。</summary>
        public bool PollWaitInTrue()
        {
            if (_failed)
                return false;

            if (string.IsNullOrEmpty(_waitInName))
            {
                Fail("PollWait 无等待目标");
                return false;
            }

            if (!TryReadIn(_waitInName, out var value))
                return false;

            if (value)
            {
                Logs.LogInfo("[SyncPlc] 等待到位 " + _waitInName + "=True");
                _waitInName = null;
                return true;
            }

            var elapsed = (DateTime.UtcNow - _waitStartedUtc).TotalMilliseconds;
            if (elapsed >= HandshakeTimeoutMs)
            {
                Fail("等待IN超时 " + _waitInName + " elapsedMs=" + (int)elapsed + " " + FormatInSnapshot());
                return false;
            }

            if (_lastSnapshotUtc == DateTime.MinValue ||
                (DateTime.UtcNow - _lastSnapshotUtc).TotalMilliseconds >= SnapshotIntervalMs)
            {
                _lastSnapshotUtc = DateTime.UtcNow;
                Logs.LogInfo("[SyncPlc] 等待中 " + _waitInName + " elapsedMs=" + (int)elapsed + " " + FormatInSnapshot());
            }

            return false;
        }

        /// <summary>上料完成时清 LoadingRequest / SpinTable / TableReady。</summary>
        public bool ClearLoadingHandshakeOuts()
        {
            var ok = WriteOut(Names.OutLoadingRequest, false);
            ok = WriteOut(Names.OutSpinTable, false) && ok;
            ok = WriteOut(Names.OutTableReady, false) && ok;
            return ok;
        }

        /// <summary>下料完成时清 UnloadingRequest / SpinTable / TableReady。</summary>
        public bool ClearUnloadingHandshakeOuts()
        {
            var ok = WriteOut(Names.OutUnloadingRequest, false);
            ok = WriteOut(Names.OutSpinTable, false) && ok;
            ok = WriteOut(Names.OutTableReady, false) && ok;
            return ok;
        }

        /// <summary>Abort：尽力清全部握手 OUT（不抛）。</summary>
        public void ClearAllHandshakeOutputsBestEffort()
        {
            if (_plc == null || !_plc.IsConnected)
            {
                Logs.LogInfo("[SyncPlc] Abort清OUT跳过：PLC未连接");
                return;
            }

            string[] outs =
            {
                Names.OutLoadingRequest, Names.OutUnloadingRequest,
                Names.OutSpinTable, Names.OutTableReady,
                Names.OutVac1OnFin, Names.OutVac2OnFin, Names.OutVac3OnFin,
                Names.OutVac1OffFin, Names.OutVac2OffFin, Names.OutVac3OffFin
            };

            foreach (var name in outs)
            {
                try
                {
                    if (_plc.HasVariable(name))
                        _plc.WriteVariableAsync(name, false).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    Logs.LogError("[SyncPlc] Abort清OUT失败 " + name + ": " + ex.Message);
                }
            }

            Logs.LogInfo("[SyncPlc] Abort已清握手OUT");
        }

        /// <summary>按通道取 On 请求 / Finished 名。</summary>
        public static void GetVacuumOnNames(int ch1to3, out string inName, out string outFin)
        {
            switch (ch1to3)
            {
                case 1: inName = Names.InVac1On; outFin = Names.OutVac1OnFin; return;
                case 2: inName = Names.InVac2On; outFin = Names.OutVac2OnFin; return;
                case 3: inName = Names.InVac3On; outFin = Names.OutVac3OnFin; return;
                default: throw new ArgumentOutOfRangeException(nameof(ch1to3));
            }
        }

        /// <summary>按通道取 Off 请求 / Finished 名。</summary>
        public static void GetVacuumOffNames(int ch1to3, out string inName, out string outFin)
        {
            switch (ch1to3)
            {
                case 1: inName = Names.InVac1Off; outFin = Names.OutVac1OffFin; return;
                case 2: inName = Names.InVac2Off; outFin = Names.OutVac2OffFin; return;
                case 3: inName = Names.InVac3Off; outFin = Names.OutVac3OffFin; return;
                default: throw new ArgumentOutOfRangeException(nameof(ch1to3));
            }
        }

        private string FormatInSnapshot()
        {
            try
            {
                return "DI32=" + IsTransferSafe +
                       " Spin=" + SafeBool(Names.InSpinTable) +
                       " LoadRdy=" + SafeBool(Names.InLoadingReady) +
                       " UnloadRdy=" + SafeBool(Names.InUnloadingReady) +
                       " LoadDone=" + SafeBool(Names.InLoadingComplete) +
                       " UnloadDone=" + SafeBool(Names.InUnloadingComplete);
            }
            catch
            {
                return "snapshot=n/a";
            }
        }

        private string SafeBool(string name)
        {
            var v = _plc.GetVariable(name);
            if (v == null || !v.IsValid) return "?";
            return v.GetBool() ? "1" : "0";
        }

        private bool Fail(string reason)
        {
            _failed = true;
            _failReason = reason;
            Logs.LogError("[SyncPlc] " + reason);
            return false;
        }
    }
}
