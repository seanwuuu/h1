using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder.Models
{
    public static class CylinderRegistry
    {
        public static IEnumerable<CylinderConfig> GetAllCylinderConfigs()
        {
            return new List<CylinderConfig>
            {
                 
                    #region 双阀
                new CylinderConfig
                {
                    CylinderType = CylinderType.OMMDoor,
                    SensorType = SensorType.DualSensor,
                    MoveDurationMs = 50,
                    SensorTimeoutMs = 5000,//有气的情况下开关门很快1秒足以
                    ExtendOutput = 24,
                    RetractOutput = 25,
                    ExtendSensor = 30,
                    RetractSensor = 29,
                    IsDebugNoSensor = false,
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumMainControlValve1_Sol,
                    SensorType = SensorType.DualSensor,
                    MoveDurationMs = 50,
                    SensorTimeoutMs = 5000,
                    ExtendOutput = 32,
                    RetractOutput = null,
                    ExtendSensor = 65,
                    RetractSensor = 64,
                    IsDebugNoSensor = false,
                    IsNormalClosed = true,
                },
                 new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumMainControlValve2_Sol,
                    SensorType = SensorType.DualSensor,
                    MoveDurationMs = 50,
                    SensorTimeoutMs = 5000,
                    ExtendOutput = 33,
                    RetractOutput = null,
                    ExtendSensor = 67,
                    RetractSensor = 66,
                    IsDebugNoSensor = false,
                    IsNormalClosed = true,
                },
                   new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumMainControlValve3_Sol,
                    SensorType = SensorType.DualSensor,
                    MoveDurationMs = 50,
                    SensorTimeoutMs = 5000,
                    ExtendOutput = 34,
                    RetractOutput = null,
                    ExtendSensor = 69,
                    RetractSensor = 68,
                    IsDebugNoSensor = false,
                    IsNormalClosed = true,
                },

                    new CylinderConfig
                {
                    CylinderType = CylinderType. VacuumHandler_Sol,
                    SensorType = SensorType.DualSensor,
                    MoveDurationMs = 50,
                    SensorTimeoutMs = 5000,
                    ExtendOutput = 35,
                    RetractOutput = null,
                    ExtendSensor = 70,
                    RetractSensor = 71,
                    IsDebugNoSensor = false,
                    IsNormalClosed = true,
                },

                #endregion

                    #region 单阀
                  
 
                new CylinderConfig
                {
                    CylinderType = CylinderType.TurntableVacuum1Break_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 13
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.TurntableVacuum2Break_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 14
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.TurntableVacuum3Break_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 15
                },
               
                new CylinderConfig
                {
                    CylinderType = CylinderType.HeightMeasurementProbe1_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 26
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.HeightMeasurementProbe2_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 27
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.HeightMeasurementProbe3_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 28
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.HeightMeasurementProbe4_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 29
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.HeightMeasurementDustRemoval_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 30
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.SpindleBlow_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 31
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPressureGauge1_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 37
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPressureGauge2_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 38
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPressureGauge3_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 39
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.AirDamperValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 40
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.TurntableCleaningValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 41
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.DressingToolCleaningValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 42
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.SurfaceCleaningValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 43
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.SuctionCupCleaningValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 44
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.SpindleCleaningValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 45
                },
                new CylinderConfig
                {
                    CylinderType = CylinderType.MainControlValve_Sol,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 46
                },


                #endregion
 
                    #region 灯
                    
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.StartButton_GreenLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 0,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.StopButton_YellowLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 1,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.PanelVacuum1Suction_WhiteLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 2,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.PanelVacuum1Break_WhiteLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 3,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.ThreeColorLight_Green,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 4,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.ThreeColorLight_Yellow,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 5,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.ThreeColorLight_Red,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 6,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.CoolingWaterButton_White,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 7,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.WorkBase_White,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 8,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.FrontDoorOpenButton_White,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 9,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.FrontDoorCloseButton_White,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 10,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.PanelVacuum2Suction_WhiteLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 11,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.PanelVacuum2Break_WhiteLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 12,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.PanelVacuum3Suction_WhiteLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 17,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.PanelVacuum3Break_WhiteLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 18,
                      },
                      new CylinderConfig
                      {
                          CylinderType = CylinderType.HandwheelLight,
                          SensorType = SensorType.None,
                          MoveDurationMs = 50,
                          SingleOutput = 56,
                      },


	                #endregion

                    #region 门

                // 安全继电器复位 (Y13, 十进制19)
                new CylinderConfig
                 {
                     CylinderType = CylinderType.SafetyRelayReset,
                     SensorType = SensorType.None,
                     MoveDurationMs = 50,
                     SingleOutput = 19,
                 },
                 // 后安全门开左 (Y30, 十进制48)
                 new CylinderConfig
                 {
                     CylinderType = CylinderType.RearSafetyDoorCloseLeft,
                     SensorType = SensorType.None,
                     MoveDurationMs = 50,
                     SingleOutput = 48,
                 },
                 // 后安全门开右 (Y31, 十进制49)
                 new CylinderConfig
                 {
                     CylinderType = CylinderType.RearSafetyDoorCloseRight,
                     SensorType = SensorType.None,
                     MoveDurationMs = 50,
                     SingleOutput = 49,
                 },
                 // 前安全门开 (Y32, 十进制50)
                 new CylinderConfig
                 {
                     CylinderType = CylinderType.FrontSafetyDoorClose,
                     SensorType = SensorType.None,
                     MoveDurationMs = 50,
                     SingleOutput = 50,
                 },
                 // 门锁屏蔽 (Y14, 十进制20)
                 new CylinderConfig
                 {
                     CylinderType = CylinderType.DoorLockBypass,
                     SensorType = SensorType.None,
                     MoveDurationMs = 50,
                     SingleOutput = 20,
                 },



                #endregion

                    #region 照明
                         new CylinderConfig
                        {
                            CylinderType = CylinderType.MachineLightControl1,
                            SensorType = SensorType.None,
                            MoveDurationMs = 50,
                            SingleOutput = 54,
                        },
                        new CylinderConfig
                        {
                            CylinderType = CylinderType.MachineLightControl2,
                            SensorType = SensorType.None,
                            MoveDurationMs = 50,
                            SingleOutput = 55,
                        },
                        new CylinderConfig
                        {
                            CylinderType = CylinderType.MachineLightControl3,
                            SensorType = SensorType.None,
                            MoveDurationMs = 50,
                            SingleOutput = 51,
                        },
                #endregion

                    #region 设备启停

                   new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPumpWaterValve,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 16
                },

                    new CylinderConfig
                {
                    CylinderType = CylinderType.WaterGunValve,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 47
                },


                    new CylinderConfig
                {
                    CylinderType = CylinderType.ExhaustFanPowerControl,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 53
                },

                    new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPump1StartStop,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 57
                },

                    new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPump2StartStop,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 58
                },

                    new CylinderConfig
                {
                    CylinderType = CylinderType.VacuumPump3StartStop,
                    SensorType = SensorType.None,
                    MoveDurationMs = 50,
                    SingleOutput = 59
                },

                  
	                 #endregion

            };
        }

        public static void RegisterAllCylinders(ICylinderManager manager)
        {
            foreach (var config in GetAllCylinderConfigs())
            {
                try
                {
                    manager.AddCylinder(config);
                }
                catch
                {
                }
            }
        }
    }
}
