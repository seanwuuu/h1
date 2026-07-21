using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public enum DO
    {
        StartButton_GreenLight = 0,                 // 启动按钮：绿灯 Y00 0
        StopButton_YellowLight = 1,                 // 停止按钮：黄灯 Y01 1
        PanelVacuum1Suction_WhiteLight = 2,         // 面板真空1-吸：白灯 Y02 2
        PanelVacuum1Break_WhiteLight = 3,           // 面板真空1-破：白灯 Y03 3
        ThreeColorLight_Green = 4,                  // 三色灯：绿色 Y04 4
        ThreeColorLight_Yellow = 5,                 // 三色灯：黄色 Y05 5
        ThreeColorLight_Red = 6,                    // 三色灯：红色 Y06 6
        CoolingWaterButton_White = 7,               // 冷却水按钮：白色 Y07 7
        WorkBase_White = 8,                         // WorkBase:白色 Y08 8
        FrontDoorOpenButton_White = 9,              // 前门按钮开：白色 Y09 9
        FrontDoorCloseButton_White = 10,            // 前门按钮关：白色 Y0A 10
        PanelVacuum2Suction_WhiteLight = 11,        // 面板真空2-吸：白灯 Y0B 11
        PanelVacuum2Break_WhiteLight = 12,          // 面板真空2-破：白灯 Y0C 12
        TurntableVacuum1Break_Sol = 13,             // 转盘真空1-破：Sol Y0D 13
        TurntableVacuum2Break_Sol = 14,             // 转盘真空2-破：Sol Y0E 14
        TurntableVacuum3Break_Sol = 15,             // 转盘真空3-破：Sol Y0F 15
        VacuumPumpWaterValve = 16,                  // 真空泵水阀 Y10 16
        PanelVacuum3Suction_WhiteLight = 17,        // 面板真空3-吸：白灯 Y11 17
        PanelVacuum3Break_WhiteLight = 18,          // 面板真空3-破：白灯 Y12 18
        SafetyRelayReset = 19,                      // 安全继电器复位 Y13 19
        DoorLockBypass = 20,                        // 门锁屏蔽 Y14 20
        MusicAlarm = 21,                            // 音乐报警 Y15 21
        Spare3 = 22,                                // 备用3 Y16 22
        Spare4 = 23,                                // 备用4 Y17 23
        HeightMeasurementDoorOpen_Sol = 24,         // 测高门合打开：Sol Y18 24
        HeightMeasurementDoorClose_Sol = 25,        // 测高门合关闭：Sol Y19 25
        HeightMeasurementProbe1_Sol = 26,           // 测高探针1：Sol Y1A 26
        HeightMeasurementProbe2_Sol = 27,           // 测高探针2：Sol Y1B 27
        HeightMeasurementProbe3_Sol = 28,           // 测高探针3：Sol Y1C 28
        HeightMeasurementProbe4_Sol = 29,           // 测高探针4：Sol Y1D 29
        HeightMeasurementDustRemoval_Sol = 30,      // 测高除尘：Sol Y1E 30
        SpindleBlow_Sol = 31,                       // 主轴吹气：Sol Y1F 31
        VacuumMainControlValve1_Sol = 32,           // 真空主控阀1：Sol Y20 32
        VacuumMainControlValve2_Sol = 33,           // 真空主控阀2：Sol Y21 33
        VacuumMainControlValve3_Sol = 34,           // 真空主控阀3：Sol Y22 34
        VacuumHandler_Sol = 35,                     // 真空Handler：Sol Y23 35
        Spare5 = 36,                                // 备用5 Y24 36
        VacuumPressureGauge1_Sol = 37,              // 真空压力表1：Sol Y25 37
        VacuumPressureGauge2_Sol = 38,              // 真空压力表2：Sol Y26 38
        VacuumPressureGauge3_Sol = 39,              // 真空压力表3：Sol Y27 39
        AirDamperValve_Sol = 40,                    // 风门阀：Sol Y28 40
        TurntableCleaningValve_Sol = 41,            // 转台清洗阀：Sol Y29 41
        DressingToolCleaningValve_Sol = 42,         // 修刀清洗阀：Sol Y2A 42
        SurfaceCleaningValve_Sol = 43,              // 齿面清洗阀：Sol Y2B 43
        SuctionCupCleaningValve_Sol = 44,           // 吸盘清洗阀：Sol Y2C 44
        SpindleCleaningValve_Sol = 45,              // 主轴清洗阀：Sol Y2D 45
        MainControlValve_Sol = 46,                  // 整机主控阀：Sol Y2E 46
        WaterGunValve = 47,                         // 水枪阀 Y2F 47
        RearSafetyDoorClosenLeft = 48,                //后安全门关左 Y30 48
        RearSafetyDoorCloseRight = 49,               // 后安全门关右 Y31 49
        FrontSafetyCloseOpen = 50,                   // 前安全门关 Y32 50
        Spare1 = 51,                                 // 备用1 Y33 51
        Spare6 = 52,                                // 备用6 Y34 52
        ExhaustFanPowerControl = 53,                // 抽风机电源控制 Y35 53
        MachineLightControl1 = 54,                  // 机台照明控制1# Y36 54
        MachineLightControl2 = 55,                  // 机台照明控制2# Y37 55
        HandwheelLight = 56,                        // 手轮灯 Y38 56
        VacuumPump1StartStop = 57,                  // 真空泵1#启停 Y39 57
        VacuumPump2StartStop = 58,                  // 真空泵2#启停 Y3A 58
        VacuumPump3StartStop = 59,                  // 真空泵3#启停 Y3B 59
        Spare9 = 60,                                // 备用9 Y3C 60
        Spare10 = 61,                               // 备用10 Y3D 61
        Spare11 = 62,                               // 备用11 Y3E 62
        Spare12 = 63                                // 备用12 Y3F 63
    }
}
