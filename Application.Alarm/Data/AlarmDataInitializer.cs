using Application.Alarm.Enum;
using Application.Alarm.Models;
using Core.Enum;
using Core.Helpers;
using Logger;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Alarm.Data
{
    public static class AlarmDataInitializer
    {
        private static readonly string _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AlarmConfig.json");
        public static void InitializeActiveAlarms(AlarmDbContext db)
        {
            var alarmDataList = GetDefaultAlarmData();
            foreach (var alarm in alarmDataList)
            {
                db.ActiveAlarms.Add(alarm);
            }
            db.SaveChanges();
        }

        private static List<ActiveAlarmRecord> GetDefaultAlarmData()
        {
            try
            {
                var configAlarms = LoadFromJsonFile();
                if (configAlarms != null && configAlarms.Any())
                {
                    Logs.LogInfo($"报警配置文件 {_configPath} 加载成功");
                    return configAlarms;
                }

                // JSON 文件存在但没有数据
                if (File.Exists(_configPath))
                {
                 
                    Logs.LogError($"报警配置文件 {_configPath} 存在但没有有效的报警数据，使用硬编码数据");
                }
                else
                {
                   
                    Logs.LogError($"报警配置文件 {_configPath} 不存在，使用硬编码数据");
                }
            }
            catch (Exception ex)
            {
         
                Logs.LogError($"加载报警配置文件失败: {ex.Message}");
            }

            return GetHardcodedAlarmData();
        }

        private static AlarmLevel ParseAlarmLevel(string level)
        {
            switch (level?.ToLower())
            {
                case "critical":
                    return AlarmLevel.Critical;
                case "error":
                    return AlarmLevel.Error;
                case "warning":
                    return AlarmLevel.Warning;
                case "info":
                    return AlarmLevel.Info;
                default:
                    return AlarmLevel.Info;
            }
        }

        private class AlarmConfig
        {
            public int AlarmId { get; set; }
            public string Name { get; set; }
            public string Cause { get; set; }
            public string Solution { get; set; }
            public string Source { get; set; }
            public string Level { get; set; }
        }


        private static List<ActiveAlarmRecord> LoadFromJsonFile()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var jsonContent = File.ReadAllText(_configPath);
                    var alarmConfigs = JsonHelper.Deserialize<List<AlarmConfig>>(jsonContent);

                    if (alarmConfigs != null && alarmConfigs.Any())
                    {
                        return alarmConfigs.Select(config => new ActiveAlarmRecord
                        {
                            AlarmId = config.AlarmId,
                            Name = config.Name,
                            Cause = config.Cause,
                            Solution = config.Solution,
                            Source = config.Source,
                            Level = ParseAlarmLevel(config.Level),
                            OccurrenceTime = DateTime.MinValue,
                            Value = 0
                        }).ToList();
                    }
                }
            }
            catch (Exception ex)
            {
              
                Logs.LogError($"加载报警配置文件失败: {ex.Message}");
            }
            return null;
        }

        private static List<ActiveAlarmRecord> GetHardcodedAlarmData()
        {
            var list = new List<ActiveAlarmRecord>();

            // 变频器报警 (1-15)
            list.Add(new ActiveAlarmRecord { AlarmId = 1, Name = "OverSpeed", Cause = "频率设定过高或编码器异常", Solution = "检查频率设定和编码器连接", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 2, Name = "OverCurrent", Cause = "负载过大或加速时间过短", Solution = "检查负载并延长加速时间", Source = "变频器", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 3, Name = "OverVoltage", Cause = "电源电压过高或减速时间过短", Solution = "检查输入电压和减速时间", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 4, Name = "UnderVoltage", Cause = "电源电压过低或电源容量不足", Solution = "检查输入电源", Source = "变频器", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 5, Name = "Overload", Cause = "负载过大或电机故障", Solution = "检查负载和电机", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 6, Name = "OverHeat", Cause = "环境温度过高或风扇故障", Solution = "改善通风或检查风扇", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 7, Name = "PhaseLoss", Cause = "输入电源缺相或线路接触不良", Solution = "检查输入电源和接线", Source = "变频器", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 8, Name = "MotorStall", Cause = "机械卡死或负载过大", Solution = "检查机械部分和负载", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 9, Name = "EncoderFault", Cause = "编码器连接松动或损坏", Solution = "检查编码器接线和更换", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 10, Name = "BrakeUnitFault", Cause = "制动电阻短路或制动单元过载", Solution = "检查制动电阻和制动单元", Source = "变频器", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 11, Name = "CommunicationTimeout", Cause = "通信线缆松动或干扰过大", Solution = "检查通信线缆和屏蔽接地", Source = "通讯", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 12, Name = "SpeedDeviation", Cause = "负载突变或参数设置不当", Solution = "检查负载和调整参数", Source = "变频器", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 13, Name = "TorqueLimit", Cause = "负载过大或转矩限制设置过低", Solution = "检查负载和转矩限制设置", Source = "变频器", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 14, Name = "PowerModuleFault", Cause = "功率模块损坏或过热", Solution = "更换功率模块或检查散热", Source = "变频器", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 15, Name = "CoolingFanFault", Cause = "风扇损坏或卡死", Solution = "检查或更换冷却风扇", Source = "变频器", Level = AlarmLevel.Error });

            // 伺服报警 (16-30)
            list.Add(new ActiveAlarmRecord { AlarmId = 16, Name = "ServoOverload", Cause = "负载过大", Solution = "检查负载", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 17, Name = "ServoOverspeed", Cause = "速度指令过高", Solution = "检查速度指令", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 18, Name = "ServoPositionError", Cause = "机械卡死或增益不当", Solution = "检查机械和调整增益", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 19, Name = "ServoAlarm", Cause = "伺服驱动器故障", Solution = "查看伺服报警代码", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 20, Name = "ServoDriverOverheat", Cause = "环境温度过高或负载过大", Solution = "改善通风或降低负载", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 21, Name = "ServoRegenerationError", Cause = "再生电阻故障或制动能量过大", Solution = "检查再生电阻和减速时间", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 22, Name = "ServoEncoderError", Cause = "编码器连接松动或损坏", Solution = "检查编码器接线和更换", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 23, Name = "ServoOvercurrent", Cause = "电机短路或驱动故障", Solution = "检查电机和驱动器", Source = "伺服", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 24, Name = "ServoUndervoltage", Cause = "电源电压过低", Solution = "检查输入电源", Source = "伺服", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 25, Name = "ServoParameterError", Cause = "参数设置不正确", Solution = "检查并修正参数", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 26, Name = "ServoEmergencyStop", Cause = "急停信号触发", Solution = "松开急停按钮", Source = "伺服", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 27, Name = "ServoSoftwareLimit", Cause = "运动超出软件设定范围", Solution = "检查限位设置和运动范围", Source = "伺服", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 28, Name = "ServoHardwareLimit", Cause = "运动超出硬件限位开关", Solution = "反向运动离开限位", Source = "伺服", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 29, Name = "ServoTrackingError", Cause = "负载过大或增益不足", Solution = "检查负载或调整增益", Source = "伺服", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 30, Name = "ServoCommunicationError", Cause = "通信线缆松动或干扰", Solution = "检查通信线缆和屏蔽", Source = "伺服", Level = AlarmLevel.Warning });

            // IO报警 (31-50)
            list.Add(new ActiveAlarmRecord { AlarmId = 31, Name = "EmergencyStop", Cause = "急停按钮被按下", Solution = "松开急停按钮", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 32, Name = "LimitPositive", Cause = "轴运动到正限位", Solution = "反向运动离开限位", Source = "IO", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 33, Name = "LimitNegative", Cause = "轴运动到负限位", Solution = "正向运动离开限位", Source = "IO", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 34, Name = "AirPressureLow", Cause = "气源压力不足", Solution = "检查气源", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 35, Name = "OilPressureLow", Cause = "油源压力不足", Solution = "检查油源", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 36, Name = "TemperatureHigh", Cause = "环境温度过高或散热不良", Solution = "改善通风条件", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 37, Name = "VibrationExcessive", Cause = "机械不平衡或松动", Solution = "检查机械安装", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 38, Name = "DoorOpen", Cause = "安全门未关闭", Solution = "关闭安全门", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 39, Name = "LightCurtain", Cause = "光幕被遮挡", Solution = "清除遮挡物", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 40, Name = "SafetyRelay", Cause = "安全回路断开", Solution = "检查安全回路", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 41, Name = "ContactorFault", Cause = "接触器损坏或粘连", Solution = "检查或更换接触器", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 42, Name = "FuseBlown", Cause = "过流或短路", Solution = "检查电路并更换保险丝", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 43, Name = "BreakerTrip", Cause = "过载或短路", Solution = "检查电路并复位断路器", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 44, Name = "PowerFailure", Cause = "输入电源异常", Solution = "检查输入电源", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 45, Name = "GroundFault", Cause = "线路对地短路", Solution = "检查线路绝缘", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 46, Name = "ShortCircuit", Cause = "线路短路", Solution = "检查线路", Source = "IO", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 47, Name = "OverVoltageIO", Cause = "输入电压过高", Solution = "检查输入电源", Source = "IO", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 48, Name = "UnderVoltageIO", Cause = "输入电压过低", Solution = "检查输入电源", Source = "IO", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 49, Name = "SignalLoss", Cause = "传感器信号丢失", Solution = "检查传感器连接", Source = "IO", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 50, Name = "WatchdogTimeout", Cause = "程序死循环或硬件故障", Solution = "重启系统", Source = "IO", Level = AlarmLevel.Error });

            // 系统报警 (51-70)
            list.Add(new ActiveAlarmRecord { AlarmId = 51, Name = "SystemError", Cause = "软件内部错误", Solution = "重启系统", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 52, Name = "ConfigError", Cause = "配置文件损坏", Solution = "恢复配置", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 53, Name = "DatabaseError", Cause = "数据库连接失败", Solution = "检查数据库连接", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 54, Name = "MemoryError", Cause = "内存不足或损坏", Solution = "检查内存使用", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 55, Name = "DiskFull", Cause = "磁盘空间不足", Solution = "清理磁盘空间", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 56, Name = "FileNotFound", Cause = "文件被删除或路径错误", Solution = "检查文件路径", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 57, Name = "PermissionDenied", Cause = "用户权限不足", Solution = "联系管理员", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 58, Name = "Timeout", Cause = "操作响应超时", Solution = "检查网络或重试", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 59, Name = "InvalidOperation", Cause = "操作顺序错误", Solution = "检查操作流程", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 60, Name = "NotImplemented", Cause = "功能未实现", Solution = "等待版本更新", Source = "系统", Level = AlarmLevel.Info });
            list.Add(new ActiveAlarmRecord { AlarmId = 61, Name = "LicenseExpired", Cause = "软件授权已过期", Solution = "更新授权", Source = "系统", Level = AlarmLevel.Critical });
            list.Add(new ActiveAlarmRecord { AlarmId = 62, Name = "VersionMismatch", Cause = "组件版本不一致", Solution = "更新组件", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 63, Name = "ChecksumError", Cause = "数据损坏", Solution = "重新加载数据", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 64, Name = "CalibrationError", Cause = "校准数据无效", Solution = "重新校准", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 65, Name = "InitializationError", Cause = "初始化失败", Solution = "检查配置", Source = "系统", Level = AlarmLevel.Error });
            list.Add(new ActiveAlarmRecord { AlarmId = 66, Name = "ShutdownError", Cause = "关机过程异常", Solution = "强制关机", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 67, Name = "RestartRequired", Cause = "系统需要重启", Solution = "重启系统", Source = "系统", Level = AlarmLevel.Info });
            list.Add(new ActiveAlarmRecord { AlarmId = 68, Name = "UpdateAvailable", Cause = "新版本可用", Solution = "更新系统", Source = "系统", Level = AlarmLevel.Info });
            list.Add(new ActiveAlarmRecord { AlarmId = 69, Name = "BackupFailed", Cause = "备份过程出错", Solution = "检查备份设置", Source = "系统", Level = AlarmLevel.Warning });
            list.Add(new ActiveAlarmRecord { AlarmId = 70, Name = "RestoreFailed", Cause = "恢复过程出错", Solution = "检查备份文件", Source = "系统", Level = AlarmLevel.Error });

            // 自定义报警 (71-100)
            for (int i = 71; i <= 100; i++)
            {
                list.Add(new ActiveAlarmRecord
                {
                    AlarmId = i,
                    Name = $"CustomAlarm{i}",
                    Cause = "待配置",
                    Solution = "待配置",
                    Source = "自定义",
                    Level = AlarmLevel.Info
                });
            }

            return list;
        }
    }
}
