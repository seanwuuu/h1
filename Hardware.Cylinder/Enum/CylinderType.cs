using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder.Enum
{
    public enum CylinderType
    {
        None = 0,
        OMMDoor = 1,
        WaterValve = 4,
        VacuumMainControlValve1_Sol,
        VacuumMainControlValve2_Sol,
        VacuumMainControlValve3_Sol,
        VacuumHandler_Sol,
        TurntableVacuum1Break_Sol,
        TurntableVacuum2Break_Sol,
        TurntableVacuum3Break_Sol,
        VacuumPressureGauge1_Sol,
        VacuumPressureGauge2_Sol,
        VacuumPressureGauge3_Sol,
        HeightMeasurementProbe1_Sol,
        HeightMeasurementProbe2_Sol,
        HeightMeasurementProbe3_Sol,
        HeightMeasurementProbe4_Sol,
        HeightMeasurementDustRemoval_Sol,
        SpindleBlow_Sol,
        AirDamperValve_Sol,
        TurntableCleaningValve_Sol,
        DressingToolCleaningValve_Sol,
        SuctionCupCleaningValve_Sol,
        SpindleCleaningValve_Sol,
        MainControlValve_Sol,
        WaterGunValve,
        VacuumPumpWaterValve,
        VacuumPump1StartStop,
        VacuumPump2StartStop,
        VacuumPump3StartStop,
        SurfaceCleaningValve_Sol,
        RearSafetyDoorCloseLeft,
        RearSafetyDoorCloseRight,
        FrontSafetyDoorClose,
        DoorLockBypass,
        SafetyRelayReset,
        MachineLightControl1,
        MachineLightControl2,
        MachineLightControl3,
        ExhaustFanPowerControl,
        StartButton_GreenLight,
        StopButton_YellowLight,
        PanelVacuum1Suction_WhiteLight,
        PanelVacuum1Break_WhiteLight,
        ThreeColorLight_Green,
        ThreeColorLight_Yellow,
        ThreeColorLight_Red,
        CoolingWaterButton_White,
        WorkBase_White,
        FrontDoorOpenButton_White,
        FrontDoorCloseButton_White,
        PanelVacuum2Suction_WhiteLight,
        PanelVacuum2Break_WhiteLight,
        PanelVacuum3Suction_WhiteLight,
        PanelVacuum3Break_WhiteLight,
        HandwheelLight,

    }
}
