using Application.Config.Models;
using Application.Share.Config;
using ControlzEx.Standard;
using Core.Enum;
using Hardware.ControlCard.Base;
using Hardware.Cylinder;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Services;
using Logger;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.UI.WebControls;
using System.Windows.Documents;
using Unity;


namespace Hardware.ControlCard.LeiSai
{
    class ControlCardLeiSai : ControlCardBase
    {

        private CancellationTokenSource _globalCts = new CancellationTokenSource();

        private List<Task> _monitoringTasks = new List<Task>();

        private CancellationTokenSource cts = new CancellationTokenSource();

        public ISystemConfigManager SystemConfigManager { get; }

       
        public ushort CardNo { get; set; }

    
        private ControlCardConfig config = new ControlCardConfig();

        private static readonly IReadOnlyList<AxisType> _allAxes =
       Enum.GetValues(typeof(AxisType)).Cast<AxisType>().ToList();

        protected static IReadOnlyList<AxisType> AllAxes => _allAxes;

        
        private const ushort RemoteIONodeId = 1001;

        private const int ResetTimeoutMs = 20000;
        private const int PollingIntervalMs = 100; 
        private const int PostResetStabilizeMs = 100;

        /// <summary>泵水阀联动上次 OUT 态（开/关），用于边沿 log 与发令。</summary>
        private bool _lastWaterValveState = false;



        #region 面板按钮相关

        private ButtonEventDetector _emergencyDetector;
         private ButtonEventDetector _startDetector;
         private ButtonEventDetector _stopDetector;

        private ButtonEventDetector PanelVacuum1SuctionButtonDetector;
        private ButtonEventDetector PanelVacuum2SuctionButtonDetector;
        private ButtonEventDetector PanelVacuum3SuctionButtonDetector;

        private ButtonEventDetector PanelVacuum1BreakButtonDetector;
        private ButtonEventDetector PanelVacuum2BreakButtonDetector;
        private ButtonEventDetector PanelVacuum3BreakButtonDetector;

        private ButtonEventDetector PanelDoorOpenButton_OPENButtonDetector;

        private ButtonEventDetector PanelDoorCloseButton_CLOSEButtonDetector;

        private ButtonEventDetector CoolingWaterFlowMeterButtonDetector;


        private bool _coolantButtonTriggered = false;      // 是否已处于“等待恢复”状态
        private bool _mainValveOriginalState = false;      // 记录 MainControlValve_Sol 的原始状态
        private readonly Debouncer _coolantButtonDebouncer = new Debouncer();


        #endregion

        #region 安全门相关

        private readonly int[] _safetyDoorInputPoints = { 16, 17, 18, 61, 62, 63 };     

        private const int DebounceWindowSize = 5;

        private  Queue<bool>[] _sampleQueues;

        private  bool[] _lastStableStates;


        #endregion

        #region 真空泵报警相关

            private readonly int[] _vacuumPumpAlarmPoints = { 20, 21, 22, 23 };
            private const int VacuumDebounceWindowSize = 5;         
            private Queue<bool>[] _vacuumSampleQueues;               
            private bool[] _vacuumLastStableStates;                

        #endregion


        private static IReadOnlyList<AxisType> GetAllAxesExcluding(params AxisType[] excludeAxes)
        {
            var excludeSet = new HashSet<AxisType>(excludeAxes);
            return Enum.GetValues(typeof(AxisType))
                       .Cast<AxisType>()
                       .Where(axis => !excludeSet.Contains(axis))
                       .ToList()
                       .AsReadOnly();
        }



        public ControlCardLeiSai(ISystemConfigManager systemConfigManager
                                 )
        {
            SystemConfigManager = systemConfigManager;



            CardNo =  SystemConfigManager.ControlCardConfig.CardNo;

            config = SystemConfigManager.ControlCardConfig;

           

            _emergencyDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.EmergencyStop].Value,
                () => OnEmergencyStopTriggered(),
                 debounceMs: 30
            );
            _startDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.Start].Value,
                () => OnStartButtonPressed()
            );
            _stopDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.Stop].Value,
                () => OnStopButtonPressed()
            );

            PanelVacuum1SuctionButtonDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.PanelVacuum1SuctionButton].Value,
                () => OnPanelVacuum1SuctionButtonPressed()
            );

            PanelVacuum1BreakButtonDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.PanelVacuum1BreakButton].Value, // 低电平有效
                () => OnPanelVacuum1BreakButtonPressed()
            );

            PanelVacuum2SuctionButtonDetector = new ButtonEventDetector(
              () => !IOEntity.INCollection[(int)DI.PanelVacuum2SuctionButton].Value,
              () => OnPanelVacuum2SuctionButtonPressed()
          );

            PanelVacuum2BreakButtonDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.PanelVacuum2BreakButton].Value,
                () => OnPanelVacuum2BreakButtonPressed()
            );

            PanelVacuum3SuctionButtonDetector = new ButtonEventDetector(
             () => !IOEntity.INCollection[(int)DI.PanelVacuum3SuctionButton].Value,
             () => OnPanelVacuum3SuctionButtonPressed()
         );


            PanelVacuum3BreakButtonDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.PanelVacuum3BreakButton].Value,
                () => OnPanelVacuum3BreakButtonPressed()
            );

            PanelDoorOpenButton_OPENButtonDetector = new ButtonEventDetector(
                 () => !IOEntity.INCollection[(int)DI.PanelDoorOpenButton_OPEN].Value,
                 () => OnPanelDoorOpenButton_OPENButtonPressed()
             );

            PanelDoorCloseButton_CLOSEButtonDetector = new ButtonEventDetector(
                () => !IOEntity.INCollection[(int)DI.PanelDoorCloseButton_CLOSE].Value,
                () => OnPanelDoorCloseButton_CLOSEButtonPressed()
            );

           

            InitializeSafetyDoorDebouncers();

            InitializeVacuumPumpDebouncers();
        }

        private void InitializeSafetyDoorDebouncers()
        {
            int pointCount = _safetyDoorInputPoints.Length;
            _sampleQueues = new Queue<bool>[pointCount];
            _lastStableStates = new bool[pointCount];

            for (int i = 0; i < pointCount; i++)
            {
                _sampleQueues[i] = new Queue<bool>(DebounceWindowSize);
                _lastStableStates[i] = false; // 初始状态：门未关闭
            }
        }

        private void InitializeVacuumPumpDebouncers()
        {
            int count = _vacuumPumpAlarmPoints.Length;
            _vacuumSampleQueues = new Queue<bool>[count];
            _vacuumLastStableStates = new bool[count];
            for (int i = 0; i < count; i++)
            {
                _vacuumSampleQueues[i] = new Queue<bool>(VacuumDebounceWindowSize);
                _vacuumLastStableStates[i] = false; // 初始无报警
            }
        }

        public override bool AxisEnable(AxisType axis)
        {

           short res = -1;
       
           res = GetMachinbeState(axis);
           
           if (res == 4)
           {
               AxisEnable(axis, false);
           }
           else
           {
               AxisEnable(axis, true);
           }
           

             return true;
        }

        public override bool AxisEnable(AxisType axis, bool isEnable)
        {
            if (!Initialized)
            {
                Logs.LogError($"{axis}轴伺服使能前未初始化");
                return false;
           
            }
            if (isEnable)
            {
                short res = -1;
                res = LTDMC.nmc_set_axis_enable(CardNo, (ushort)axis);// 使能对应轴
                if (res != 0)
                {
                    Logs.LogError($"{axis}轴使能失败，错误码：{res}");
                    return false;
                }
            }
            else
            {
                short res = -1;
                res = LTDMC.nmc_set_axis_disable(CardNo, (ushort)axis);// 
                if (res != 0)
                {
                    Logs.LogError($"{axis}轴去使能失败，错误码：{res}");
                    return false;
                }
          
            }
            return true;
        }

        

        public override bool AxisResume(AxisType axis)
        {
            if (!Initialized)
            {
                Logs.LogError($"{axis}轴伺服复位前未初始化");
                return false;
            }
            short result = -1;
            result  = LTDMC.nmc_clear_axis_errcode(CardNo,(ushort)axis);//清除轴错误
            if (result != 0)
            {
                Logs.LogError($"{axis}轴清除轴错误失败，错误码：{result}");
                return false;
            }
            return true;
          
        }

        public override void Close()
        {
            throw new NotImplementedException();
        }

        public override bool GetAxisPosition(AxisType axis, ref double position, ref ushort runState)
        {
            // 1. 获取轴状态机状态
            short res = LTDMC.nmc_get_axis_state_machine(CardNo, (ushort)axis, ref runState);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴获取Axis_State_machine失败，错误码：{res}");
                return false;
            }

            // 2. 获取轴的实际位置（编码器值）
            double pos = GetActualPosition((ushort)axis);
            if (pos == -1)
            {
                Logs.LogError($"{axis}轴获取实际位置失败");
                return false;
            }
            position = pos;
            return true;
        }

        public override bool GetMultiInput(ushort NodeID, ushort portno, ref uint value)
        {
            short res= -1;
            res = LTDMC.nmc_read_inport_extern(CardNo,2, NodeID, portno, ref value);
            if (res != 0)
            {
                Logs.LogError($"{NodeID}获取{portno}的数字量输入模块之失败，错误码：{res}");
                return false;
            }
            return true;
        }

        public override bool GetMultiOutput(ushort NodeID, ushort portno, ref uint value)
        {
            short res = -1;
            res = LTDMC.nmc_read_outport_extern(CardNo, 2, NodeID, portno, ref value);
            if (res != 0)
            {
                Logs.LogError($"{NodeID}获取{portno}的数字量输出模块之失败，错误码：{res}");
                return false;
            }
            return true;
        }

        public override async  Task<bool> InitAsync(ControlCardConfig controlCardConfig)
        {
            if (Initialized)
            {
                return true;
            }
            short CardNum = LTDMC.dmc_board_init();
            if (CardNum <= 0 || CardNum > 8)
            {
                Logs.LogError("初始化轴卡dmc_board_init失败!!");
                return false;
            }
            else
            {
                Logs.LogInfo($"初始化轴卡dmc_board_init成功");
                Initialized = true;
          
            }

            if (Initialized)
            {
                var result = await ResetEtherCATAsync();
                if (!result)
                {
                    Logs.LogError("初始化轴卡EherCAT总线异常且复位总线失败!!");
                    return false;
                }

               
                result = Setting();
                if (!result)
                {
                    Logs.LogError("初始化轴卡参数设置失败!!");
                    return false;
                }

                foreach (var axis in AllAxes)
                {
                    result = AxisEnable(axis, true);
                    if (!result)
                    {
                        Logs.LogError($"初始化轴卡伺服{axis}使能失败!!");
                        return false;
                    }

                    
                    if (axis != AxisType.DressTurn )
                    {
                        result = SetAbsoluteSystemPosAdjust(axis);
                    }
                }
                

                Read();
            }

            return true;
        }

        private async Task<bool> ResetEtherCATAsync(CancellationToken cancellationToken = default)
        {
            ushort err = 0;
            short res = LTDMC.nmc_get_errcode(CardNo, 2, ref err);
            if (res != 0)
            {
                Logs.LogError($"获取EtherCAT总线状态失败，错误码：{res}");
                return false;
            }

            if (err == 0)
            {
                Logs.LogInfo("EtherCAT总线状态正常，无需复位");
                return true;
            }

            Logs.LogInfo($"EtherCAT总线错误码：{err}，开始复位...");
            res = LTDMC.dmc_soft_reset(CardNo);
            if (res != 0)
            {
                Logs.LogError($"软复位失败，错误码：{res}");
                return false;
            }

            var sw = Stopwatch.StartNew();
       
            while (sw.ElapsedMilliseconds < ResetTimeoutMs)
            {
                cancellationToken.ThrowIfCancellationRequested();

                res = LTDMC.nmc_get_errcode(CardNo, 2, ref err);
                if (res == 0 && err == 0)
                {
                    Logs.LogInfo("EtherCAT总线复位成功");
                    await Task.Delay(PollingIntervalMs, cancellationToken).ConfigureAwait(false); 
                    return true;
                }

                await Task.Delay(PollingIntervalMs, cancellationToken).ConfigureAwait(false);
            }

            Logs.LogError($"EtherCAT总线复位超时 {ResetTimeoutMs}ms），当前错误码：{err}");
            return false;
        }

        private void UpdateSafetyDoorWithDebounce()
        {
            bool allClosed = true;

            for (int i = 0; i < _safetyDoorInputPoints.Length; i++)
            {
                int point = _safetyDoorInputPoints[i];
                bool rawClosed = !IOEntity.INCollection[point].Value; 

                var queue = _sampleQueues[i];
                queue.Enqueue(rawClosed);
                if (queue.Count > DebounceWindowSize)
                    queue.Dequeue();

                // 判断是否稳定：窗口已满且所有值相同
                if (queue.Count == DebounceWindowSize && queue.All(v => v == queue.Peek()))
                {
                    bool stableValue = queue.Peek();
                    if (stableValue != _lastStableStates[i])
                    {
                        _lastStableStates[i] = stableValue;
                    }
                    if (!_lastStableStates[i])
                        allClosed = false;
                }
                else
                {
                    // 未稳定时，沿用上一次稳定值参与综合判断
                    if (!_lastStableStates[i])
                        allClosed = false;
                }
            }

            // 只有所有点都稳定为 true（闭合）时，门才算完全关闭
            bool newClosed = allClosed;

            if (newClosed != IsSafetyDoorFullyClosed)
            {
                IsSafetyDoorFullyClosed = newClosed;
                OnSafetyDoorFullyClosedChanged(newClosed); // 触发事件
            }
        }

        private void UpdateVacuumPumpAlarmWithDebounce()
        {
            bool anyAlarm = false;

            for (int i = 0; i < _vacuumPumpAlarmPoints.Length; i++)
            {
                int point = _vacuumPumpAlarmPoints[i];
            
                bool rawAlarm = !IOEntity.INCollection[point].Value;

                var queue = _vacuumSampleQueues[i];
                queue.Enqueue(rawAlarm);
                if (queue.Count > VacuumDebounceWindowSize)
                    queue.Dequeue();

                // 判断是否稳定：窗口已满且所有值相同
                if (queue.Count == VacuumDebounceWindowSize && queue.All(v => v == queue.Peek()))
                {
                    bool stableValue = queue.Peek();
                    if (stableValue != _vacuumLastStableStates[i])
                    {
                        _vacuumLastStableStates[i] = stableValue;
                      
                    }
                    if (_vacuumLastStableStates[i])
                        anyAlarm = true;
                }
                else
                {
              
                    if (_vacuumLastStableStates[i])
                        anyAlarm = true;
                }
            }

            bool newAlarmState = anyAlarm;
            if (newAlarmState != IsVacuumPumpAlarm)
            {
                IsVacuumPumpAlarm = newAlarmState;
                OnVacuumPumpAlarmChanged(newAlarmState);
            }
        }


        private void Read()
        {

            _monitoringTasks.Add(Task.Factory.StartNew(() =>
            {
                uint inputs_temp = 0;  // 直接使用DWORD
                uint inputs = 0;

                uint inputs1_temp = 0;  // 直接使用DWORD
                uint inputs1 = 0;

                uint inputs2_temp = 0;  // 直接使用DWORD
                uint inputs2 = 0;

                uint Outputs_temp = 0;  // 直接使用DWORD
                uint Outputs = 0;

                uint Outputs1_temp = 0;  // 直接使用DWORD
                uint Outputs1 = 0;



                while (!_globalCts.Token.IsCancellationRequested)
                {
                    try
                    {

                        GetMultiInput(RemoteIONodeId, 0, ref inputs_temp);
                        inputs = ~inputs_temp;

                        GetMultiInput(RemoteIONodeId, 1, ref inputs1_temp);
                        inputs1 = ~inputs1_temp;
                    
                        GetMultiInput(RemoteIONodeId, 2, ref inputs2_temp);
                        inputs2 = ~inputs2_temp;

                        GetMultiOutput(RemoteIONodeId, 0, ref Outputs_temp);
                        Outputs = ~Outputs_temp;

                        GetMultiOutput(RemoteIONodeId, 1, ref Outputs1_temp);
                        Outputs1 = ~Outputs1_temp;

                        for (int i = 0; i < 32; i++)
                        {
                            uint mask = (uint)1 << i;
                            IOEntity.INCollection[i].Value = (inputs & mask) == 0;

                        }

                        for (int i = 0; i < 32; i++)
                        {
                            uint mask1 = (uint)1 << i;
                            IOEntity.INCollection[i + 32].Value = (inputs1 & mask1) == 0;

                        }

                        for (int i = 0; i < 32; i++)
                        {
                            uint mask2 = (uint)1 << i;
                            IOEntity.INCollection[i + 64].Value = (inputs2 & mask2) == 0;

                        }

                        // 检测按钮事件
                        _emergencyDetector?.CheckAndTrigger();
                        _startDetector?.CheckAndTrigger();
                        _stopDetector?.CheckAndTrigger();
                        PanelVacuum1SuctionButtonDetector?.CheckAndTrigger();
                        PanelVacuum2SuctionButtonDetector?.CheckAndTrigger();
                        PanelVacuum3SuctionButtonDetector?.CheckAndTrigger();
                        PanelVacuum1BreakButtonDetector?.CheckAndTrigger();
                        PanelVacuum2BreakButtonDetector?.CheckAndTrigger();
                        PanelVacuum3BreakButtonDetector?.CheckAndTrigger();
                        PanelDoorOpenButton_OPENButtonDetector?.CheckAndTrigger();
                        PanelDoorCloseButton_CLOSEButtonDetector?.CheckAndTrigger();

                        UpdateSafetyDoorWithDebounce();

                        UpdateVacuumPumpAlarmWithDebounce();
                       

                        for (int m = 0; m < 32; m++)
                        {
                            uint OUTmask = (uint)1 << m;
                            IOEntity.OUTCollection[m].Value = (Outputs & OUTmask) == 0;



                        for (int k = 0; k < 32; k++)
                        {
                            uint OUTmask1 = (uint)1 << k;
                            IOEntity.OUTCollection[k + 32].Value = (Outputs1 & OUTmask1) == 0;

                        }

                       

                            if (IsAutoOutputEnabled)
                          {
                              ProcessInputOutputRelations(); // 联动函数内使用 IOEntity 集合
                          }


                         for (ushort j = 0; j < 4; j++)
                        {
                            uint rawValue = 0;

                            if (GetADValue(j, ref rawValue))
                            {
                                IOEntity.AnalogInputs[j].RawValue = rawValue;
                            }

                        }

                       }
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"IO监控异常: {ex.Message}");
                    }

                    if (_globalCts.Token.WaitHandle.WaitOne(10))
                        break;
                }
            }, _globalCts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));

            _monitoringTasks.Add(Task.Factory.StartNew(() =>
            {
          
                double[] speeds = new double[AxisCount];

                while (!_globalCts.Token.IsCancellationRequested)
                {
                    try
                    {
                       
                        for (ushort i = 0; i < ServoDatas.Count; i++)
                        {
                            ServoDatas[i].ActualTorque = GetAxisTorque(i);
                            ServoDatas[i].ActualVelocity = GetAxisSpeed(i);


                            var (isSuccess, status, errorCode) = Read_AxisIoStatus((AxisType)i);

                            if (isSuccess)
                            {
                               
                                ServoDatas[i].UpdateStatusBits((int)status);
                                
                            }
                            else
                            {
                                // 读取失败，保留上次的有效值，只记录警告（避免刷屏）
                                if (i == 0 || i % 10 == 0)  // 每10次记录一次
                                {
                                    Logs.LogWarning($"轴 {(AxisType)i} IO状态读取失败，错误码：{errorCode}，使用上次有效值");
                                }
                            }

                        }
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"速度监控异常: {ex.Message}");
                    }

                    if (_globalCts.Token.WaitHandle.WaitOne(50))
                        break;// 50ms间隔
                }
            }, _globalCts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
      
            _monitoringTasks.Add(Task.Factory.StartNew(() =>
            {
                    
                while (!_globalCts.Token.IsCancellationRequested)
                {
                    try
                    {
                        for (ushort i = 0; i < ServoDatas.Count; i++)
                        {
                            ServoDatas[i].ActualPosition = GetActualPosition(i);
                        }

                       
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"位置监控异常: {ex.Message}");
                    }

                    if (_globalCts.Token.WaitHandle.WaitOne(50))
                        break;
                }
            }, _globalCts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
       
            _monitoringTasks.Add(Task.Factory.StartNew(() =>
            {

              
                while (!_globalCts.Token.IsCancellationRequested)
                {
                    try
                    {
                        for (ushort i = 0; i < ServoDatas.Count; i++)
                        {
                            ServoDatas[i].IsServoOn = (GetMachinbeState((AxisType)i) == 4);
                           
                        }

                       
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"位置监控异常: {ex.Message}");
                    }

                    if (_globalCts.Token.WaitHandle.WaitOne(50))
                        break;
                }
            }, _globalCts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));


        }

        
         private readonly (DI Input, DO Output)[] _ioLinks = new[]
            {
                (DI.Start, DO.StartButton_GreenLight),
                (DI.Stop, DO.StopButton_YellowLight),
                (DI.PanelVacuumPressureGauge1_Vacuum1,DO.PanelVacuum1Suction_WhiteLight),
                (DI.PanelVacuumPressureGauge2_Vacuum2,DO.PanelVacuum2Suction_WhiteLight),
                (DI.PanelVacuumPressureGauge3_Vacuum3,DO.PanelVacuum3Suction_WhiteLight),
                (DI.PanelWorkBaseButton,DO.WorkBase_White),
            };


        private readonly (DI Input, DO Output)[] HighLinks = new[]
          {
                (DI.PanelVacuumPressureGauge1_Vacuum1,DO.PanelVacuum1Break_WhiteLight),
                (DI.PanelVacuumPressureGauge2_Vacuum2,DO.PanelVacuum2Break_WhiteLight),
                (DI.PanelVacuumPressureGauge3_Vacuum3,DO.PanelVacuum3Break_WhiteLight),
          };

        private readonly (DI Input, DO Output)[] CloseOnLowLinks = new[]
          {
                (DI.VacuumPump1OverLoadAlarm,DO.VacuumPump1StartStop),
                (DI.VacuumPump2OverLoadAlarm,DO.VacuumPump2StartStop),
                (DI.VacuumPump3OverLoadAlarm,DO.VacuumPump3StartStop),
          };


        private void ProcessAllLinks()
        {
            foreach (var link in _ioLinks)//检测到信号输入(低电平有效)就打开开灯，没信号就关闭关灯
            {
                bool inputActive = !IOEntity[link.Input].Value;
                Level level = inputActive ? Level.Open : Level.Close;
                SetSingleOutput(link.Output, level);  
            }

            foreach (var link in HighLinks)//未检测到信号输入(低电平有效)也就是高电平时就打开开灯
            {
                bool inputActive = IOEntity[link.Input].Value;
                Level level = inputActive ? Level.Open : Level.Close;
                SetSingleOutput(link.Output, level);
            }

            foreach (var link in CloseOnLowLinks)
            {
                bool inputActive = !IOEntity[link.Input].Value; // 低电平有效（false 表示有信号）
                if (inputActive)
                {
                    SetSingleOutput(link.Output, Level.Close);
                    Logs.LogInfo($"CloseOnLowLink: 检测到低电平信号 [{link.Input}]，" +
                        $"关闭输出 {link.Output}");
                }
               
            }
        }

        private void ProcessInputOutputRelations()
        {
            ProcessAllLinks();
     
            HandleCoolantButton();

            ControlVacuumPumpWaterValve();

        }

        /// <summary>真空泵水阀联动：常开（泵停也开），仅高液位报警时关阀。</summary>
        private void ControlVacuumPumpWaterValve()
        {
            try
            {
                // 泵运行态仅作 log 诊断，不参与开阀判断
                bool anyPumpRunning = !IOEntity.OUTCollection[(int)DO.VacuumPump1StartStop].Value
                    || !IOEntity.OUTCollection[(int)DO.VacuumPump2StartStop].Value
                    || !IOEntity.OUTCollection[(int)DO.VacuumPump3StartStop].Value;

                // 高液位报警（低电平有效：IN=false 表示报警触发）
                bool isAlarmTriggered = !IOEntity.INCollection[(ushort)DI.HighLiquidLevelAlarm].Value;

                // 常开：仅高液位报警关阀
                bool shouldWaterValveOpen = !isAlarmTriggered;

                if (shouldWaterValveOpen == _lastWaterValveState)
                    return;

                if (shouldWaterValveOpen)
                    SetSingleOutput(DO.VacuumPumpWaterValve, Level.Open);
                else
                    SetSingleOutput(DO.VacuumPumpWaterValve, Level.Close);

                string reason = isAlarmTriggered
                    ? "高液位报警触发"
                    : $"无高液位报警（泵水阀常开） 泵运行={anyPumpRunning}";
                string action = shouldWaterValveOpen ? "开启" : "关闭";
                Logs.LogInfo($"真空泵水阀控制: {reason}，水阀{action}");

                _lastWaterValveState = shouldWaterValveOpen;
            }
            catch (Exception ex)
            {
                Logs.LogError($"ControlVacuumPumpWaterValve 执行失败: {ex.Message}");
            }
        }


        private void HandleCoolantButton()
        {
            // 输入低电平有效：
            bool currentState = !IOEntity[DI.PanelCoolingWaterButton_COOLANT].Value;

            if (!_coolantButtonDebouncer.CheckRisingEdge(currentState, 300))
                return;

            if (!_coolantButtonTriggered)
            {
                // 第一次按下：记录主控阀原始状态
                _mainValveOriginalState = IOEntity[DO.MainControlValve_Sol].Value;//输出低电平有效
                // 如果主控阀原本是关闭（false），则打开它
                if (_mainValveOriginalState)
                {
                    SetSingleOutput(DO.MainControlValve_Sol, Level.Open);
                }
                // 打开主轴清洗阀
                SetSingleOutput(DO.SpindleCleaningValve_Sol, Level.Open);
                //转台清洗阀
                SetSingleOutput(DO.TurntableCleaningValve_Sol, Level.Open);
                //齿面清洗阀
                SetSingleOutput(DO.SurfaceCleaningValve_Sol, Level.Open);

                SetSingleOutput(DO.CoolingWaterButton_White, Level.Open);

                _coolantButtonTriggered = true;
            }
            else
            {
                // 第二次按下：恢复主控阀到原始状态
                SetSingleOutput(DO.MainControlValve_Sol, _mainValveOriginalState ? Level.Close: Level.Open);
                // 关闭主轴清洗阀
                SetSingleOutput(DO.SpindleCleaningValve_Sol, Level.Close);
                //转台清洗阀
                SetSingleOutput(DO.TurntableCleaningValve_Sol, Level.Close);
                //齿面清洗阀
                SetSingleOutput(DO.SurfaceCleaningValve_Sol, Level.Close);

                SetSingleOutput(DO.CoolingWaterButton_White, Level.Close);

                _coolantButtonTriggered = false;
            }
        }





        private void StopMonitoring()
        {
            if (_globalCts != null && !_globalCts.IsCancellationRequested)
            {
                _globalCts.Cancel();

                try
                {
                    Task.WaitAll(_monitoringTasks.ToArray(), TimeSpan.FromSeconds(3));
                }
                catch (AggregateException)
                {
                    // 忽略取消异常
                }

                _monitoringTasks.Clear();
                _globalCts = new CancellationTokenSource();
            }
        }

        public void Dispose()
        {
            StopMonitoring();
            _globalCts?.Dispose();
        }

        public override bool Setting()
        {
            short result = 0;
           
            //设置轴的脉冲当量
            foreach (var axis in AllAxes)
            {
                double pulse = config.ControlCardParameter[axis]?.Unit ?? 0;
                if (pulse > 0)
                {
                    result = LTDMC.dmc_set_equiv(CardNo,(ushort)axis, pulse);
                    if (result != 0)
                    {
                        Logs.LogError($"{this.GetType().FullName}{axis}脉冲当量设置失败，错误码：{result}");
                        return false;
                    }
                }
            }


           
            foreach (var axis in AllAxes)
            {
                double runspeed = config.ControlCardParameter[axis]?.RunSpeed ?? 0;
                double AccSpeed = config.ControlCardParameter[axis]?.AccSpeed ?? 0;
                double DecSpeed = config.ControlCardParameter[axis]?.DecSpeed ?? 0;

                int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;

                if (type ==2 )
                {
                    runspeed = runspeed * 60.0;
                }

                if (runspeed>0 && AccSpeed>0  && DecSpeed > 0)
                {
                    result = LTDMC.dmc_set_profile_unit(CardNo,(ushort)axis,0,runspeed,AccSpeed,DecSpeed,0,(int)runspeed); // 设置起始速度、运行速度、停止速度、加速时间、减速时间
                    if (result != 0)
                    {
                        Logs.LogError($"{this.GetType().FullName}{axis}最小速度设置失败，错误码：{result}");
                        return false;
                    }
                }
            }

            foreach (var axis in AllAxes)
            {
               
                    result = LTDMC.dmc_set_s_profile(CardNo, (ushort)axis,0,0.1); 
                    if (result != 0)
                    {
                        Logs.LogError($"{this.GetType().FullName}{axis}速度曲线 S 段参数值设置失败，错误码：{result}");
                        return false;
                    }
                
            }

            foreach (var axis in AllAxes)
            {

                result = LTDMC.dmc_set_dec_stop_time(CardNo, (ushort)axis, 0.1);
                if (result != 0)
                {
                    Logs.LogError($"{this.GetType().FullName}{axis}减速停止时间设置失败，错误码：{result}");
                    return false;
                }

            }

            foreach (var axis in AllAxes)
            {
                ushort Mymode = config.ControlCardParameter[axis]? .ZeroMode ?? 0;

                double ToZeroSpeed = config.ControlCardParameter[axis]?.ToZeroSpeed ?? 0;
                double CreepSpeed = config.ControlCardParameter[axis]?.CreepSpeed ?? 0;
                double ZeroOffset = config.ControlCardParameter[axis]?.ZeroOffset ?? 0;
                int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;

                if (type == 2)
                {
                    ToZeroSpeed = ToZeroSpeed * 60.0;
                    CreepSpeed = CreepSpeed * 60.0;
                }

                if (Mymode > 0)
                {
                    result = LTDMC.nmc_set_home_profile(CardNo, (ushort)axis, Mymode, CreepSpeed, ToZeroSpeed, 0.1, 0.1, ZeroOffset);
                    if (result != 0)
                    {
                        Logs.LogError($"{this.GetType().FullName}{axis}回零参数设置失败，错误码：{result}");
                        return false;
                    }
                }
                

            }

            return true;
        }

        private double GetAxisSpeed(ushort axis)
        {
            int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[(AxisType)axis]?.Type ?? 0;

            double speed = 0;
            short res = LTDMC.dmc_read_current_speed_unit(CardNo, axis, ref speed);
            if (res != 0)
            {
                Logs.LogError($"获取轴 {(AxisType)axis} 当前速度失败，错误码：{res}");
                return -1;
            }

         
            if (type == 2)
            {
               
                speed = speed / 60.0;
            }

            return speed;
        }

      

        public override double GetActualPosition(ushort axis)
        {
            double pos = 0;
            short res = -1;
            int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[(AxisType)axis]?.Type ?? 0;

            if (axis == 0)
            {
               
                  res = LTDMC.dmc_get_position_unit(CardNo, axis, ref pos);

                if (res != 0)
                {
                    Logs.LogError($"获取轴 {(AxisType)axis} 螺距补偿后指令位置失败，错误码：{res}");
                    return -1;
                }
               
            }
            else
            {
            
                res = LTDMC.dmc_get_encoder_unit(CardNo, axis, ref pos);
                if (res != 0)
                {
                    Logs.LogError($"获取轴 {(AxisType)axis} 当前位置失败，错误码：{res}");
                    return -1;
                }

             
                if (type == 2)
                {
                    pos = pos * 0.1;
                }
            }

            return pos;
        }




        private bool CheckAxisAlarm(int axis)
        {
          
            return false;
        }

        public override bool MoveAbsolute(AxisType axis, double distance, CancellationToken? cancellationToken = null)
        {
            short res = -1;

            if (!Initialized)
            {
                Logs.LogError($"{axis} 轴未初始化");
                return false;
            }

            res = LTDMC.dmc_pmove_unit(CardNo, (ushort)axis, distance, (ushort)SingleMoveMode.Absolute);
            if( res != 0)
            {
                Logs.LogError($"{axis} 轴绝对定位到{distance}失败，错误码：{res}");
                return false;
            }
            return true;
        }

        private bool IsAxisMovementAllowed(AxisType axis)
        {
           
            var checks = new List<Func<AxisType, bool>>
            {
                IsOmmAxisMovementAllowed,
             
              
            };

            foreach (var check in checks)
            {
                if (!check(axis))
                {
                    Logs.LogError($"轴 {axis} 运动被阻止：安全检查未通过");
                    return false;
                }
            }

            return true;
        }


        private bool IsOmmAxisMovementAllowed(AxisType axis)
        {
            
            if (axis != AxisType.OMM)
            {
                return true;
            }

            
            if (IOEntity.INCollection[(int)DI.HeightMeasurementChamberDoorRearPosition].Value)
            {
                Logs.LogError($"OMM 轴运动被阻止：气缸 {CylinderType.OMMDoor} 未伸出");
                return false;
            }

            Logs.LogInfo($"OMM 轴运动允许：气缸 {CylinderType.OMMDoor} 已伸出");
            return true;
        }


        public override async Task<bool> MoveAbsoluteAsync(AxisType axis, double distance, CancellationToken? cancellationToken = null)
        {
            short res = -1;

            if (!Initialized)
            {
                Logs.LogError($"{axis} 轴未初始化");
                return false;
            }

            int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;

            if (type == 2)
            {
                distance = distance * 10.0;
                
            }



            res = LTDMC.dmc_pmove_unit(CardNo, (ushort)axis, distance, (ushort)SingleMoveMode.Absolute);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴 绝对定位到{distance}失败，错误码：{res}");
                return false;
            }

            try
            {
                await WaitForAxisCompletionAsync(axis, cancellationToken ?? CancellationToken.None);
                Logs.LogInfo($"{axis}轴 绝对定位到{distance}成功");
                return true;
            }
            catch (OperationCanceledException)
            {
                StopAxis(axis, StopMode.减速停止);
                return false;
            }
            catch (TimeoutException)
            {
                Logs.LogError($"{axis}轴 运动超时");
                StopAxis(axis, StopMode.减速停止);
                return false;
            }
            catch (Exception ex)
            {
                Logs.LogError($"{axis}轴 运动异常: {ex.Message}");
                StopAxis(axis, StopMode.减速停止);
                return false;
            }
        }
      
        public async override Task WaitForAxisCompletionAsync(AxisType axis, CancellationToken cancellationToken, int timeoutMs = 600000)
        {
            ushort axisNo = (ushort)axis;
            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeoutCts.CancelAfter(timeoutMs);

                const int checkInterval = 50;  // 固定轮询间隔 50ms
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                long lastLogElapsedMs = 0;

                try
                {
                    while (!timeoutCts.Token.IsCancellationRequested)
                    {
                 
                        if (LTDMC.dmc_check_done(CardNo, axisNo) != 0)
                            return;

                        ushort stateMachine = 0;
                        if (LTDMC.nmc_get_axis_state_machine(CardNo, axisNo, ref stateMachine) == 0)
                        {
                            if (stateMachine == 6 || stateMachine == 7)  // 故障状态
                                throw new Exception($"轴 {axis} 驱动器故障，状态码: {stateMachine}");
                        }

                      
                        if (stopwatch.ElapsedMilliseconds - lastLogElapsedMs > 30000)
                        {
                            Logs.LogInfo($"[运动监控] 轴 {axis} 持续运动中... 已运行 {stopwatch.Elapsed.TotalSeconds:F1}秒");
                            lastLogElapsedMs = stopwatch.ElapsedMilliseconds;
                        }

                        await Task.Delay(checkInterval, timeoutCts.Token).ConfigureAwait(false);
                    }

              
                    if (cancellationToken.IsCancellationRequested)
                        cancellationToken.ThrowIfCancellationRequested();
                    throw new TimeoutException($"轴 {axis} 运动超时（设定阈值: {timeoutMs / 1000}秒）");
                }
                catch (Exception ex) when (!(ex is TimeoutException || ex is OperationCanceledException))
                {
                    Logs.LogError($"[运动监控异常] 轴:{axis}, 信息:{ex.Message}");
                    throw;
                }
            }
        }

        public override async Task<bool> MoveContinueAsync(AxisType axis, MoveDirection direction, CancellationToken? cancellationToken = null)
        {
            var ct = cancellationToken ?? CancellationToken.None;

           
            if (!Initialized)
            {
                Logs.LogError($"轴：{axis}未初始化，无法执行连续运动");
                return false;
            }


       

            try
            {
                ct.ThrowIfCancellationRequested();
             
                short isDone = LTDMC.dmc_check_done(CardNo, (ushort)axis);
                if (isDone == 0)
                {
                    Logs.LogWarning($"{axis} 轴 正在运动中，无法启动新的连续运动");
                    return false;
                }

                Logs.LogInfo($"{axis} 轴开始连续运动，，方向：{direction}");

                ushort dic = direction == MoveDirection.负向 ? (ushort)0 : (ushort)1;
                short res = LTDMC.dmc_vmove(CardNo, (ushort)axis, dic);

                if (res != 0)
                {
                    Logs.LogError($"{axis} 轴 连续运动失败，方向：{direction}，错误码：{res}");
                    switch (res)
                    {
                        case 3303: Logs.LogError("错误：无效的轴号"); break;
                        case 3301: Logs.LogError("错误：控制器未准备好"); break;
                        case 3302: Logs.LogError("错误：轴正在运动中"); break;
                        default: Logs.LogError($"未知错误：{res}"); break;
                    }
                    return false;
                }
           
                await Task.Delay(10, ct);

                Logs.LogInfo($"{axis} 轴连续运动成功启动，方向：{direction}");
                return true;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo($"连续运动被取消，轴：{axis}");
        
                StopAxis(axis, StopMode.减速停止);
                return false;
            }
            catch (Exception ex)
            {
                Logs.LogError($"轴：{axis}连续运动发生异常，方向：{direction}，异常：{ex.Message}");
                return false;
            }
        }

        public override bool MoveRelative(AxisType axis, double distance, CancellationToken? cancellationToken = null)
        {
            short res = -1;

            if (!Initialized)
            {
                Logs.LogError($"轴：{axis}未初始化");
                return false;
            }


            if (!IsAxisMovementAllowed(axis))
            {
                return false;
            }

            res = LTDMC.dmc_pmove_unit(CardNo, (ushort)axis, distance, (ushort)SingleMoveMode.Relative);
            if (res != 0)
            {
                Logs.LogError($"轴：{axis}绝对定位到{distance}失败，错误码：{res}");
                return false;
            }
            return true;
        }

        public override async Task<bool> MoveRelativeAsync(AxisType axis, double distance, CancellationToken? cancellationToken = null)
        {
            short res = -1;

            if (!Initialized)
            {
                Logs.LogError($"轴：{axis}未初始化");
                return false;
            }

            if (!IsAxisMovementAllowed(axis))
            {
                return false;
            }

            res = LTDMC.dmc_pmove_unit(CardNo, (ushort)axis, distance, (ushort)SingleMoveMode.Relative);
            if (res != 0)
            {
                Logs.LogError($"轴：{axis}绝对定位到{distance}失败，错误码：{res}");
                return false;
            }

            try
            {
                await WaitForAxisCompletionAsync(axis, cancellationToken ?? CancellationToken.None);
                return true;
            }
            catch (OperationCanceledException)
            {
                StopAxis(axis, StopMode.减速停止);
                return false;
            }
        }

        public override async Task<bool> MoveToZeroAsync(AxisType axis, CancellationToken? cancellationToken = null)
        {
            var ct = cancellationToken ?? CancellationToken.None;


            if (!IsAxisMovementAllowed(axis))
            {
                return false;
            }

            try
            {
                ct.ThrowIfCancellationRequested();

                ushort myMode =  SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.ZeroMode ?? 0;
                double toZeroSpeed = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.ToZeroSpeed ?? 0;
                double creepSpeed = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.CreepSpeed ?? 0;
                double zeroOffset = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.ZeroOffset ?? 0;

                if (double.IsNaN(zeroOffset) || double.IsInfinity(zeroOffset))
                    zeroOffset = 0;

                if (myMode == 0 || toZeroSpeed == 0 || creepSpeed == 0)
                    return false;

                int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;

                if (type == 2)
                {
                    toZeroSpeed = toZeroSpeed * 60.0;
                    creepSpeed = creepSpeed * 60.0;
                }

                short res = LTDMC.nmc_set_home_profile(CardNo, (ushort)axis, myMode, creepSpeed, toZeroSpeed, 0.1, 0.1, zeroOffset);
                if (res != 0)
                {
                    Logs.LogError($"轴：{axis}回零设置失败，错误码：{res}");
                    return false;
                }

           
                res = LTDMC.nmc_home_move(CardNo, (ushort)axis);
                if (res != 0)
                {
                    Logs.LogError($"轴：{axis}回零失败，错误码：{res}");
                    return false;
                }

                while (LTDMC.dmc_check_done(CardNo, (ushort)axis) == 0)
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(50, ct).ConfigureAwait(false);
                }

                return true;
            }
            catch (OperationCanceledException)
            {
                StopAxis(axis, StopMode.减速停止);
                Logs.LogInfo($"轴：{axis}回零操作被取消");
                return false;
            }
            catch (Exception ex)
            {
                Logs.LogError($"轴：{axis}回零过程中发生异常: {ex.Message}");
                return false;
            }
        }

        public override bool SetSingleOutput(ushort bitno, ushort value)
        {
            short res = -1;
            ushort actualBitNo = (ushort)(bitno + 8); // 偏移 8 接线板本地8输出
           
            res = LTDMC.dmc_write_outbit(CardNo, actualBitNo, value);
            if (res != 0)
            {
                Logs.LogError($"设置数字量输出{bitno}失败，错误码：{res}");
                return false;
            }
            return true;
        }


        public  bool SetSingleOutput(DO output, Level level) 
        {
            return SetSingleOutput((ushort)output,(ushort)level);
        }


        public override bool SetBoardSingleOutput(ushort bitno, ushort value)
        {
            short res = -1;
        
            res = LTDMC.dmc_write_outbit(CardNo, bitno, value);
            if (res != 0)
            {
                Logs.LogError($"设置数字量输出{bitno}失败，错误码：{res}");
                return false;
            }
            return true;
        }


        

        public override bool GetSpeed(AxisType axis, ref double speed)
        {
            int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;

            ushort axisNo = (ushort)axis;

            double minVel = 0, tAcc = 0, tDec = 0, stopVel = 0;

          
            short ret = LTDMC.dmc_get_profile_unit(CardNo, axisNo, ref minVel, ref speed, ref tAcc, ref tDec, ref stopVel);
            if (ret != 0)
            {
                Logs.LogError($"获取轴 {axis} 速度曲线参数失败，错误码：{ret}");
                return false;
            }

        
            if (type == 2)
            {
       
                speed = speed / 60.0;

                Logs.LogInfo($"轴 {axis} 旋转轴速度转换: {speed * 60:F2} (0.1度/秒) → {speed:F2} rpm");
            }

            return true;
        }

        public override bool SetSpeed(AxisType axis, double speed)
        {
            int type = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;

            ushort axisNo = (ushort)axis;

            double minVel = 0, maxVel = 0, tAcc = 0, tDec = 0, stopVel = 0;

        
            short ret = LTDMC.dmc_get_profile_unit(CardNo, axisNo, ref minVel, ref maxVel, ref tAcc, ref tDec, ref stopVel);
            if (ret != 0)
            {
                Logs.LogError($"获取轴 {axis} 速度曲线参数失败，错误码：{ret}");
                return false;
            }

         
            if (type == 2)
            {
     
                speed = speed * 60.0;

                Logs.LogInfo($"轴 {axis} 旋转轴速度转换: {speed / 60:F2} rpm → {speed:F2} (0.1度/秒)");
            }

            maxVel = speed;

            ret = LTDMC.dmc_set_profile_unit(CardNo, axisNo, minVel, maxVel, tAcc, tDec, stopVel, 0);
            if (ret != 0)
            {
                Logs.LogError($"设置轴 {axis} 速度曲线参数失败，错误码：{ret}");
                return false;
            }

            return true;
        }

        public override bool ChangeMovingSpeed(AxisType axis, double speed)
        {
            short res = -1;
            res = LTDMC.dmc_change_speed_unit(CardNo, (ushort)axis, speed, 0.1);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴在线速度设置失败，错误码：{res}");
                return false;
            }
            return true;
        }

        public override bool SetUnit(AxisType axis, double unit)
        {
            short result = -1;
            result = LTDMC.dmc_set_equiv(CardNo, (ushort)axis, unit);
            if (result != 0)
            {
                Logs.LogError($"{axis}轴脉冲当量设置失败，错误码：{result}");
                return false;
            }


            return true;
        }

        public override bool StopAxis(StopMode stopMode = StopMode.紧急停止)
        {
            short res = 0;
            if (!Initialized)
            {
                Logs.LogError("未初始化");
                return false;
            }
            res = LTDMC.dmc_emg_stop(CardNo);
           if(res != 0) 
            {
                Logs.LogError("所有轴急停失败");
                return false;
            }
           return true;
        }

        public override bool StopAxis(AxisType axis, StopMode stopMode = StopMode.减速停止)
        {
            short res = 0;
            if (!Initialized)
            {
                Logs.LogError($"{axis}轴未初始化");
                return false;
            }

            res = LTDMC.dmc_stop(CardNo, (ushort)axis, (ushort)stopMode);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴停机失败，错误码：{res}");
                return false;
            }
            return true;

        }

        public override async Task<bool> StopAxisAsync(AxisType axis, StopMode stopMode = StopMode.减速停止)
        {
            try
            {
          
                bool stopResult = StopAxis(axis, stopMode);
                if (!stopResult)
                {
                    Logs.LogError($"停止轴 {axis} 失败");
                    return false;
                }

                await WaitForAxisCompletionAsync(axis, CancellationToken.None);
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"停止轴 {axis} 发生异常: {ex.Message}");
                return false;
            }
        }

        public override short GetMachinbeState(AxisType axis)
        {

            short res = -1;
            ushort Axis_StateMachine = 0;
            res = LTDMC.nmc_get_axis_state_machine(CardNo, (ushort)axis, ref Axis_StateMachine);// 使能对应轴
            if (res != 0)
            {
                Logs.LogError($"{axis}轴使能时读取伺服状态失败，错误码：{res}");
                return -1;
            }
            else
            {
                return (short)Axis_StateMachine;
            }
        }

        /// <summary>轴运动是否完成（dmc_check_done 非 0 表示完成）。</summary>
        public override bool IsAxisMoveDone(AxisType axis)
        {
            if (!Initialized)
                return false;
            return LTDMC.dmc_check_done(CardNo, (ushort)axis) != 0;
        }

        public override bool GetADValue(ushort channel, ref uint value)
        {

            short res = -1;

            res = LTDMC.nmc_read_txpdo_extra_uint(CardNo,2,channel,1, ref value);
            if (res != 0)
            {
           
                return false;
            }
           
            return true;
        }

        public override double GetAxisTorque(ushort  axis)
        {

            short res = -1;
            int torque = 0;
            res = LTDMC.nmc_get_torque(CardNo, axis,  ref torque);
            if (res != 0)
            {
               
                return  -1;
            }
            else
            {
                return Convert.ToDouble(torque)/10.0;
            }          
        }

        public override async Task<bool> WriteRxPDOAsync(ushort address, uint value, int maxRetries = 3)
        {
            short res = -1;

           
            res = LTDMC.nmc_write_rxpdo_extra_uint(CardNo, 2, address, 1, value);
            if (res != 0)
            {
                Logs.LogError($"{address} RxPDO写值{value}失败，错误码：{res}");
                return false;
            }

         
            for (int i = 0; i < maxRetries; i++)
            {
                await Task.Delay(10);

                uint readValue = 0;
                bool readSuccess = ReadRxPDO(address, ref readValue);

                if (readSuccess && readValue == value)
                {
                    return true;
                }

                Logs.LogInfo($"{address} RxPDO验证第{i + 1}次失败，写入值={value}, 读回值={readValue}，重试中...");
            }

            Logs.LogError($"{address} RxPDO写值验证失败，已重试{maxRetries}次");
            return false;
        }

        public override bool ReadRxPDO(ushort address, ref uint value)
        {
            short res = -1;

            res = LTDMC.nmc_read_rxpdo_extra_uint(CardNo, 2, address, 1,  ref value);
            if (res != 0)
            {
                Logs.LogError($"{address}RxPDO读值{value}失败，错误码：{res}");
                return false;
            }
            return true;
        }

        public override bool ReadTxPDO_DataLen(ushort address, ushort DataLen, ref uint value)
        {
            short res = -1;

            res = LTDMC.nmc_read_txpdo_extra_uint(CardNo, 2, address, DataLen, ref value);
            if (res != 0)
            {
                //Logs.LogError($"{address}TxPDO读值{value}失败，错误码：{res}");
                return false;
            }
            return true;
        }


      

        public (bool IsSuccess, uint Status, int ErrorCode) Read_AxisIoStatus(AxisType axis)
        {
            uint state = 0;
            short res = LTDMC.dmc_axis_io_status_ex(CardNo, (ushort)axis, ref state);

            if (res != 0)
            {
                Logs.LogError($"轴 {axis} 读取IO状态失败，错误码：{res}");
                return (false, 0, res);
            }

            return (true, state, 0);
        }



        public override bool ReadTxPDO(ushort address, ref uint value)
        {
            short res = -1;

            res = LTDMC.nmc_read_txpdo_extra_uint(CardNo, 2, address, 1, ref value);
            if (res != 0)
            {
                //Logs.LogError($"{address}TxPDO读值{value}失败，错误码：{res}");
                return false;
            }
            return true;
        }

        public override async Task<bool> WriteControlCommandAsync(ControlCommandValue command)
        {
            return await WriteRxPDOAsync((ushort)ControlCommandAddress.ControlCommand, (uint)command);
        }

        public override async Task<bool> SetFrequencyAsync(double frequencyHz)
        {
           
            uint scaledValue = (uint)(frequencyHz * 100);
            return await WriteRxPDOAsync((ushort)ControlCommandAddress.WrittenFrequency, scaledValue);
        }

        public override int GetInput(ushort inputPoint)
        {
            short res = -1;
            ushort state = 0;
            inputPoint = (ushort)(inputPoint + 8);  
            res = LTDMC.dmc_read_inbit_ex(CardNo, inputPoint,  ref state);
            if (res != 0)
            {
                Logs.LogError($"数字量输入{inputPoint}读值失败，错误码：{res}");
                return -1;
            }
            return  state;
        }

        public override async Task<bool> WriteRxPDOAsync_DataLen(ushort address,ushort DataLen, uint value, int maxRetries = 3)
        {
            short res = -1;

         
            res = LTDMC.nmc_write_rxpdo_extra_uint(CardNo, 2, address, DataLen, value);
            if (res != 0)
            {
                Logs.LogError($"{address} RxPDO写值{value}失败，错误码：{res}");
                return false;
            }
       
            for (int i = 0; i < maxRetries; i++)
            {
                await Task.Delay(10);

                uint readValue = 0;
                bool readSuccess = ReadTxPDO_DataLen(address,DataLen, ref readValue);

                if (readSuccess && readValue == value)
                {
                    return true;
                }

                Logs.LogInfo($"{address} RxPDO_DataLen验证第{i + 1}次失败，写入值={value}, 读回值={readValue}，重试中...");
            }

            Logs.LogError($"{address} RxPDO_DataLen写值验证失败，已重试{maxRetries}次");
            return false;
        }

        public override async Task<(bool Success, int Value)> ReadSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen)
        {
            return await Task.Run(() =>
            {
                int value = 0;
                int res = LTDMC.nmc_get_node_od(CardNo, 2, NodeNum, Index, SubIndex, DataLen, ref value);
                if (res != 0)
                {
                    Logs.LogError($"Node地址 {NodeNum} 主索引{Index} 子索引{SubIndex} SDO读值失败，错误码：{res}");
                    return (false, 0);
                }
                return (true, value);
            });
        }

        public override async Task<bool> WriteSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen, int value)
        {
            return await Task.Run(() =>
            {
                int res = LTDMC.nmc_set_node_od(CardNo, 2, NodeNum, Index, SubIndex, DataLen, value);
                if (res != 0)
                {
                    Logs.LogError(
                        $"Node地址 {NodeNum} 主索引0x{Index:X4} 子索引{SubIndex} SDO写值{value}失败，错误码：{res}");
                    return false;
                }

                return true;
            });
        }

        public override async Task<bool> SetSDOAsync(ushort NodeNum, ushort Index, ushort SubIndex, ushort DataLen, int value, int maxRetries = 3)
        {
         
            if (!await WriteSDOAsync(NodeNum, Index, SubIndex, DataLen, value))
                return false;

            for (int i = 0; i < maxRetries; i++)
            {
                await Task.Delay(10);

                var (success, readValue) = await ReadSDOAsync(NodeNum, Index, SubIndex, DataLen);
                if (success && readValue == value)
                {
                    return true;
                }

                Logs.LogInfo($"SDO验证第{i + 1}次失败，NodeNum={NodeNum}, Index=0x{Index:X2}, SubIndex={SubIndex}, 写入值={value}, 读回值={readValue}，重试中...");
            }

            Logs.LogError($"SDO写值验证失败，NodeNum={NodeNum}, Index=0x{Index:X2}, SubIndex={SubIndex}, 值={value}，已重试{maxRetries}次");
            return false;
        }

        public override  bool SetHandwheelParams(AxisType axis, int multi)
        {
            short res = -1;

            res = LTDMC.dmc_set_handwheel_inmode(CardNo,  (ushort)axis,1, multi, 0);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴手轮设置失败，错误码：{res}");
                return false;
            }

            return true;

        }

        public override  bool SetHandwheelStart(AxisType axis)
        {
            short res = -1;

            res = LTDMC.dmc_handwheel_move(CardNo, (ushort)axis);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴手轮启动失败，错误码：{res}");
                return false;
            }

            return true;
        }


        public override bool SetPlatFormLight(PlatFormColor color, Level level)
        {
            ushort output = (ushort)color;

            return  SetBoardSingleOutput(output, (ushort)level);
        }

        public override bool SetAbsoluteSystemPosAdjust(AxisType axis)
        {
            short res = -1;

            res = LTDMC.nmc_set_offset_pos(CardNo, (ushort)axis,0);
            if (res != 0)
            {
                Logs.LogError($"{axis}轴绝对式系统校准位置失败，错误码：{res}");
                return false;
            }

            return true;
        }



        public override  bool leadscrew_comp(bool enable)
        {
           
            
            ushort npos = 50;                 
            double startpos = 0;             
            double lenpos = 150000;           
      
            double[] comPos = new double[]
                {
                    0.000,   // 1   1
                    1.400,   // 1   2
                    1.700,   // 1   3
                    1.700,   // 1   4
                    1.700,   // 1   5
                    1.800,   // 1   6
                    1.800,   // 1   7
                    1.900,   // 1   8
                    1.900,   // 1   9
                    2.100,   // 1   10
                    2.300,   // 1   11
                    2.500,   // 1   12
                    2.700,   // 1   13
                    2.900,   // 1   14
                    3.100,   // 1   15
                    3.300,   // 1   16
                    3.400,   // 1   17
                    3.500,   // 1   18
                    3.700,   // 1   19
                    3.700,   // 1   20
                    3.700,   // 1   21
                    4.000,   // 1   22
                    4.200,   // 1   23
                    4.300,   // 1   24
                    4.500,   // 1   25
                    4.700,   // 1   26
                    4.800,   // 1   27
                    5.000,   // 1   28
                    4.900,   // 1   29
                    5.000,   // 1   30
                    5.100,   // 1   31
                    5.000,   // 1   32
                    5.000,   // 1   33
                    5.100,   // 1   34
                    5.100,   // 1   35
                    5.200,   // 1   36
                    5.300,   // 1   37
                    5.400,   // 1   38
                    5.500,   // 1   39
                    5.600,   // 1   40
                    5.600,   // 1   41
                    5.800,   // 1   42
                    5.900,   // 1   43
                    5.800,   // 1   44
                    5.700,   // 1   45
                    5.800,   // 1   46
                    5.700,   // 1   47
                    5.700,   // 1   48
                    5.800,   // 1   49
                    5.700    // 1   50
                };
           
            double[] comNeg = new double[]
                {
                    0.600,   // 2   1
                    0.700,   // 2   2
                    0.800,   // 2   3
                    0.800,   // 2   4
                    0.800,   // 2   5
                    1.000,   // 2   6
                    1.100,   // 2   7
                    1.100,   // 2   8
                    1.100,   // 2   9
                    1.300,   // 2   10
                    1.400,   // 2   11
                    1.600,   // 2   12
                    1.800,   // 2   13
                    1.900,   // 2   14
                    2.100,   // 2   15
                    2.200,   // 2   16
                    2.300,   // 2   17
                    2.400,   // 2   18
                    2.500,   // 2   19
                    2.500,   // 2   20
                    2.600,   // 2   21
                    2.900,   // 2   22
                    3.000,   // 2   23
                    3.100,   // 2   24
                    3.300,   // 2   25
                    3.400,   // 2   26
                    3.500,   // 2   27
                    3.600,   // 2   28
                    3.600,   // 2   29
                    3.700,   // 2   30
                    3.700,   // 2   31
                    3.600,   // 2   32
                    3.600,   // 2   33
                    3.700,   // 2   34
                    3.700,   // 2   35
                    3.800,   // 2   36
                    3.900,   // 2   37
                    4.000,   // 2   38
                    4.100,   // 2   39
                    4.200,   // 2   40
                    4.200,   // 2   41
                    4.300,   // 2   42
                    4.400,   // 2   43
                    4.300,   // 2   44
                    4.400,   // 2   45
                    4.400,   // 2   46
                    4.400,   // 2   47
                    4.500,   // 2   48
                    4.500,   // 2   49
                    4.600    // 2   50
                };

            short res = -1;

             res=    LTDMC.dmc_set_leadscrew_comp_config_unit(CardNo, (ushort)AxisType.Wheel, 
                npos, startpos, lenpos, comPos, comNeg);
             if (res != 0)
            {

            }
            ushort tempEnable = enable ? (ushort)1 : (ushort)0;
            res = LTDMC.dmc_enable_leadscrew_comp(CardNo, (ushort)AxisType.Wheel, tempEnable);
            Logs.LogInfo($"添加补偿结果是：{res}");
            return true;
        }


    }
}
