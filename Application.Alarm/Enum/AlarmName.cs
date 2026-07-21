using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Alarm.Enum
{
    public enum AlarmName : uint
    {
        // 变频器报警 (1-15)
        OverSpeed = 1,              // 超速报警
        OverCurrent = 2,            // 过流报警
        OverVoltage = 3,            // 过压报警
        UnderVoltage = 4,           // 欠压报警
        Overload = 5,               // 过载报警
        OverHeat = 6,               // 过热报警
        PhaseLoss = 7,              // 缺相报警
        MotorStall = 8,             // 电机堵转
        EncoderFault = 9,           // 编码器故障
        BrakeUnitFault = 10,        // 制动单元故障
        CommunicationTimeout = 11,   // 通信超时
        SpeedDeviation = 12,         // 速度偏差过大
        TorqueLimit = 13,            // 转矩限制
        PowerModuleFault = 14,       // 功率模块故障
        CoolingFanFault = 15,        // 冷却风扇故障

        // 伺服报警 (16-30)
        ServoOverload = 16,          // 伺服过载
        ServoOverspeed = 17,         // 伺服超速
        ServoPositionError = 18,     // 位置偏差过大
        ServoAlarm = 19,             // 伺服报警
        ServoDriverOverheat = 20,    // 伺服驱动器过热
        ServoRegenerationError = 21, // 再生异常
        ServoEncoderError = 22,      // 编码器异常
        ServoOvercurrent = 23,       // 伺服过流
        ServoUndervoltage = 24,      // 伺服欠压
        ServoParameterError = 25,    // 参数错误
        ServoEmergencyStop = 26,     // 伺服急停
        ServoSoftwareLimit = 27,     // 软件限位
        ServoHardwareLimit = 28,     // 硬件限位
        ServoTrackingError = 29,     // 跟踪误差过大
        ServoCommunicationError = 30, // 伺服通信错误

        // IO报警 (31-50)
        EmergencyStop = 31,          // 急停
        LimitPositive = 32,          // 正限位
        LimitNegative = 33,          // 负限位
        AirPressureLow = 34,         // 气压过低
        OilPressureLow = 35,         // 油压过低
        TemperatureHigh = 36,        // 温度过高
        VibrationExcessive = 37,     // 振动过大
        DoorOpen = 38,               // 安全门打开
        LightCurtain = 39,           // 光幕遮挡
        SafetyRelay = 40,            // 安全继电器断开
        ContactorFault = 41,         // 接触器故障
        FuseBlown = 42,              // 保险丝熔断
        BreakerTrip = 43,            // 断路器跳闸
        PowerFailure = 44,           // 电源故障
        GroundFault = 45,            // 接地故障
        ShortCircuit = 46,           // 短路故障
        OverVoltageIO = 47,          // IO过压
        UnderVoltageIO = 48,         // IO欠压
        SignalLoss = 49,             // 信号丢失
        WatchdogTimeout = 50,        // 看门狗超时

        // 系统报警 (51-70)
        SystemError = 51,            // 系统错误
        ConfigError = 52,            // 配置错误
        DatabaseError = 53,          // 数据库错误
        MemoryError = 54,            // 内存错误
        DiskFull = 55,               // 磁盘已满
        FileNotFound = 56,           // 文件未找到
        PermissionDenied = 57,       // 权限不足
        Timeout = 58,                // 操作超时
        InvalidOperation = 59,       // 无效操作
        NotImplemented = 60,         // 未实现功能
        LicenseExpired = 61,         // 授权过期
        VersionMismatch = 62,        // 版本不匹配
        ChecksumError = 63,          // 校验和错误
        CalibrationError = 64,       // 校准错误
        InitializationError = 65,    // 初始化错误
        ShutdownError = 66,          // 关机错误
        RestartRequired = 67,        // 需要重启
        UpdateAvailable = 68,        // 有可用更新
        BackupFailed = 69,           // 备份失败
        RestoreFailed = 70,          // 恢复失败

        // 自定义报警 (71-100)
        CustomAlarm1 = 71,
        CustomAlarm2 = 72,
        CustomAlarm3 = 73,
        CustomAlarm4 = 74,
        CustomAlarm5 = 75,
        CustomAlarm6 = 76,
        CustomAlarm7 = 77,
        CustomAlarm8 = 78,
        CustomAlarm9 = 79,
        CustomAlarm10 = 80,
        CustomAlarm11 = 81,
        CustomAlarm12 = 82,
        CustomAlarm13 = 83,
        CustomAlarm14 = 84,
        CustomAlarm15 = 85,
        CustomAlarm16 = 86,
        CustomAlarm17 = 87,
        CustomAlarm18 = 88,
        CustomAlarm19 = 89,
        CustomAlarm20 = 90,
        CustomAlarm21 = 91,
        CustomAlarm22 = 92,
        CustomAlarm23 = 93,
        CustomAlarm24 = 94,
        CustomAlarm25 = 95,
        CustomAlarm26 = 96,
        CustomAlarm27 = 97,
        CustomAlarm28 = 98,
        CustomAlarm29 = 99,
        CustomAlarm30 = 100
    }
}
