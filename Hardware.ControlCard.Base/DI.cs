using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public enum DI
    {
        EmergencyStop = 0,                      // 急停 X00 0
        Start = 1,                              // 启动 X01 1
        Stop = 2,                               // 停止 X02 2
        PanelVacuum1SuctionButton = 3,          // 面板真空1_吸0按钮 X03 3
        PanelVacuum1BreakButton = 4,            // 面板真空1_破0按钮 X04 4
        PanelVacuumPressureGauge1_Vacuum1 = 5,  // 面板真空压力表: 1检测 X05 5
        PanelVacuum2SuctionButton = 6,          // 面板真空2_吸0按钮 X06 6
        PanelVacuum2BreakButton = 7,            // 面板真空2_破0按钮 X07 7
        PanelVacuumPressureGauge2_Vacuum2 = 8,  // 面板真空压力表: 2检测 X08 8
        PanelVacuum3SuctionButton = 9,          // 面板真空3_吸0按钮 X09 9
        PanelVacuum3BreakButton = 10,           // 面板真空3_破0按钮 X0A 10
        PanelVacuumPressureGauge3_Vacuum3 = 11, // 面板真空压力表: 3检测 X0B 11
        PanelDoorOpenButton_OPEN = 12,          // 面板门打开按钮 OPEN X0C 12
        PanelDoorCloseButton_CLOSE = 13,        // 面板门关闭按钮 CLOSE X0D 13
        PanelCoolingWaterButton_COOLANT = 14,   // 面板冷却水COOLANT按钮 X0E 14
        PanelWorkBaseButton = 15,               // 面板WorkBase按钮 X0F 15
        RearSafetyDoorMonitorLeft = 16,         // 后安全门监控左 X10 16
        RearSafetyDoorMonitorRight = 17,        // 后安全门监控右 X11 17
        FrontSafetyDoorMonitor = 18,            // 前安全门监控 X12 18
        LowPressureAirDetection_AIRPRESSURE = 19, // 低压空气检测 AIR PRESSURE X13 19
        VacuumPump1OverLoadAlarm = 20,            // 真空泵1#过载报警 X14 20
        VacuumPump3OverLoadAlarm = 21,          // 真空泵3#过载报警 X15 21
        VacuumPumpTemperatureAbnormalAlarm = 22, // 真空泵温度异常报警 X16 22
        VacuumPumpWaterLeakAlarm = 23,          // 真空泵漏水报警 X17 23
        VacuumPump1RunningStatus = 24,           // 真空泵1#运行状态 X18 24
        ExhaustFanOverloadAbnormal = 25,        // 抽风机过载异常 X19 25
        Spare5 = 26,                             // 原来伺服主电路断电异常 现在不要了 X1A 26
        Spare6 = 27,                             // 原来主轴电路变频器异常 现在不要了 X1B 27
        SpindleBalanceCylinderPressureDetection = 28, // 主轴平衡缸压力检测 X1C 28
        HeightMeasurementChamberDoorFrontPosition = 29, // 测高舱门前位 X1D 29
        HeightMeasurementChamberDoorRearPosition = 30,  // 测高舱门后位 X1E 30
        FrontDoorSafetyLightCurtain = 31,       // 前门安全光栅 X1F 31
        HandlerTransferSafetyDetection = 32,    // Handler 移载安全检测 X20 32
        EmergencyStopDetection = 33,            // 急停检测 X21 33
        PowerOnDetection = 34,                  // 上电检测 X22 34
        VacuumPump2RunningStatus = 35,          // 真空泵2#运行状态 X23 35
        VacuumPump2OverLoadAlarm = 36,           //真空泵2#过载报警 X24 36
        VacuumPump3RunningStatus = 37,          // 真空泵3#运行状态 X25 37
        ElectricalBoxTemperatureAlarm = 38,     // 电箱温度报警 X26 38
        SpindleInverterAbnormal = 39,           // 主轴变频器异常 X27 39
        HandwheelYAxisSelect = 40,              // 手轮Y轴选择 X28 40
        HandwheelXAxisSelect = 41,              // 手轮X轴选择 X29 41
        HandwheelZAxisSelect = 42,              // 手轮Z轴选择 X2A 42
        Handwheel4AxisSelect = 43,              // 手轮4轴选择 X2B 43
        HandwheelRatioX1Select = 44,            // 手轮倍率X1选择 X2C 44
        HandwheelRatioX10Select = 45,           // 手轮倍率X10选择 X2D 45
        HandwheelRatioX100Select = 46,          // 手轮倍率X100选择 X2E 46
        Spare1 = 47,                            // 备用1 X2F 47
        FixtureFoolProofDetection1_Sharp = 48,  // 治具防呆检测1# X30 48
        FixtureFoolProofDetection2_Sharp = 49,  // 治具防呆检测2# X31 49
        GeneralCleaningWaterDetection = 50,      // 总清洗水阀检测 X32 50
        SpindleCoolingWaterDetection = 51,      // 主轴冷却水检测 X33 51
        PumpCoolingWaterDetection = 52,         // 泵冷却水检测 X34 52
        TurntableCleaningFlowAlarm = 53,        // 转台清洗流量报警 X35 53
        SuctionCupLubricationFlowAlarm = 54,    // 吸盘润滑流量报警 X36 54
        DressingToolCleaningFlowAlarm = 55,     // 修刀清洗流量报警 X37 55
        ToothSurfaceCleaningFlowAlarm = 56,     // 齿面清洗流量报警 X38 56
        SpindleWaterCircuitFlowAlarm = 57,      // 主轴水路流量报警 X39 57
        Handwheel5AxisSelect = 58,              // 手轮5轴选择 X3A 58
        Handwheel6AxisSelect = 59,              // 手轮6轴选择 X3B 59
        Spare9 = 60,                            // 备用9 X3C 60
        SafetyDoorLockDetection1 = 61,          // 安全门锁定检测1 X3D 61
        SafetyDoorLockDetection2 = 62,          // 安全门锁定检测2 X3E 62
        SafetyDoorLockDetection3 = 63,          // 安全门锁定检测3 X3F 63
        VacuumMainControlValve1OpenLimit = 64,  // 真空主控阀1开限位 X40 64
        VacuumMainControlValve1CloseLimit = 65, // 真空主控阀1关限位 X41 65
        VacuumMainControlValve2OpenLimit = 66,  // 真空主控阀2开限位 X42 66
        VacuumMainControlValve2CloseLimit = 67, // 真空主控阀2关限位 X43 67
        VacuumMainControlValve3OpenLimit = 68,  // 真空主控阀3开限位 X44 68
        VacuumMainControlValve3CloseLimit = 69, // 真空主控阀3关限位 X45 69
        VacuumHandlerOpenLimit = 70,            // 真空Handler开限位 X46 70
        VacuumHandlerCloseLimit = 71,            // 真空Handler关限位 X47 71
        CoolingFanStallAlarm1 = 72,              // 散热电扇堵转报警1 X48 72
        CoolingFanStallAlarm2 = 73,              // 散热电扇堵转报警2 X49 73
        CoolingFanStallAlarm3 = 74,              // 散热电扇堵转报警3 X4A 74
        CoolingFanStallAlarm4 = 75,              // 散热电扇堵转报警4 X4B 75
        CoolingFanStallAlarm5 = 76,              // 散热电扇堵转报警5 X4C 76
        ChillerAlarm = 77,                       // 冷水机报警 X4D 77
        HighLiquidLevelAlarm = 78,               // 高液位报警 X4E 78
        LowLiquidLevelAlarm = 79,                // 低液位报警 X4F 79
    }
}
