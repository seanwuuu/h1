using Newtonsoft.Json;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Recipe.Models
{
    [JsonObject(MemberSerialization.OptIn)]
    public class RecipeParameter : ReactiveObject
    {
        public RecipeParameter() { }

        public RecipeParameter(RecipeParameter other) : this()
        {
            UpdateFrom(other);
        }

        public void UpdateFrom(RecipeParameter other)
        {
            if (other == null) return;
            OriginThick = other.OriginThick;
            TotalGrindAmount = other.TotalGrindAmount;
            TapeThick = other.TapeThick;
            NumberOfProduct = other.NumberOfProduct;
            AngleOfProduct = other.AngleOfProduct;
            HandlerLoadingPositionDeg = other.HandlerLoadingPositionDeg;
            HandlerUnloadingPositionDeg = other.HandlerUnloadingPositionDeg;
            OriginThickMaxLimit = other.OriginThickMaxLimit;
            OriginThickMinLimit = other.OriginThickMinLimit;
            MiniThickLimit = other.MiniThickLimit;
            WorkMode = other.WorkMode;
            RapidMovePos = other.RapidMovePos;
            RapidMoveSpeed = other.RapidMoveSpeed;
            FirstWheelSpeed = other.FirstWheelSpeed;
            SecondWheelSpeed = other.SecondWheelSpeed;
            ThirdWheelSpeed = other.ThirdWheelSpeed;
            FirstTableSpeed = other.FirstTableSpeed;
            SecondTableSpeed = other.SecondTableSpeed;
            ThirdTableSpeed = other.ThirdTableSpeed;
            FirstFeedSpeed = other.FirstFeedSpeed;
            SecondFeedSpeed = other.SecondFeedSpeed;
            ThirdFeedSpeed = other.ThirdFeedSpeed;
            FirstWorkWear = other.FirstWorkWear;
            SecondWorkWear = other.SecondWorkWear;
            ThirdWorkWear = other.ThirdWorkWear;
            FirstSafetyGap = other.FirstSafetyGap;
            SecondSafetyGap = other.SecondSafetyGap;
            ThirdSafetyGap = other.ThirdSafetyGap;
            FirstSafetyGapSpeed = other.FirstSafetyGapSpeed;
            SecondSafetyGapSpeed = other.SecondSafetyGapSpeed;
            ThirdSafetyGapSpeed = other.ThirdSafetyGapSpeed;
            FirstSparkOut = other.FirstSparkOut;
            SecondSparkOut = other.SecondSparkOut;
            ThirdSparkOut = other.ThirdSparkOut;
            EscapeCutDis = other.EscapeCutDis;
            EscapeCutSpeed = other.EscapeCutSpeed;
            RapidSafetyGap = other.RapidSafetyGap;
            AutoDressWheelSpeed = other.AutoDressWheelSpeed;
            AutoDressDressSpeed = other.AutoDressDressSpeed;
            AutoDressDressWear = other.AutoDressDressWear;
            AutoDressSafetyGap = other.AutoDressSafetyGap;
            AutoDress2ndFeedSpeed = other.AutoDress2ndFeedSpeed;
            AutoDress1stGrindUse = other.AutoDress1stGrindUse;
            AutoDress2ndGrindUse = other.AutoDress2ndGrindUse;
            AutoDress3rdGrindUse = other.AutoDress3rdGrindUse;
            DressTouchPositionPersist = other.DressTouchPositionPersist;
            WheelWearAccumulated = other.WheelWearAccumulated;
            WheelWearMaxLimit = other.WheelWearMaxLimit;
            Wear2MaxLimit = other.Wear2MaxLimit;
            Wear3MaxLimit = other.Wear3MaxLimit;
            Wear4MaxLimit = other.Wear4MaxLimit;
            GrindRetryMax = other.GrindRetryMax;
        }




        [JsonProperty]
        [Reactive] public double OriginThick { get; set; }

        /// <summary>总磨量（μm）；目标厚度由测高1 T0 减去本值在 FSM 内计算。</summary>
        [JsonProperty]
        [Reactive] public double TotalGrindAmount { get; set; }

        [JsonProperty]
        [Reactive] public double TapeThick { get; set; }

        [JsonProperty]
        [Reactive] public int  NumberOfProduct { get; set; }


        [JsonProperty]
        [Reactive] public double  AngleOfProduct { get; set; }

        /// <summary>转台 Handler 上料位（与 Table 轴绝对位置同单位，默认 24.68）。</summary>
        [JsonProperty]
        [Reactive] public double HandlerLoadingPositionDeg { get; set; } = 24.68;

        /// <summary>转台 Handler 下料位（与 Table 轴绝对位置同单位，默认 24.68）。</summary>
        [JsonProperty]
        [Reactive] public double HandlerUnloadingPositionDeg { get; set; } = 24.68;

        [JsonProperty]
        [Reactive] public double OriginThickMaxLimit { get; set; }

        [JsonProperty]
        [Reactive] public double OriginThickMinLimit { get; set; }

        [JsonProperty]
        [Reactive] public double MiniThickLimit { get; set; }

        [JsonProperty]
        [Reactive] public int  WorkMode { get; set; }

        [JsonProperty]
        [Reactive] public double RapidMovePos { get; set; }

        [JsonProperty]
        [Reactive] public double RapidMoveSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double FirstWheelSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double SecondWheelSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdWheelSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double FirstTableSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double SecondTableSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdTableSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double FirstFeedSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double SecondFeedSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdFeedSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double FirstWorkWear { get; set; }

        [JsonProperty]
        [Reactive] public double SecondWorkWear { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdWorkWear { get; set; }

        [JsonProperty]
        [Reactive] public double FirstSafetyGap { get; set; }

        [JsonProperty]
        [Reactive] public double SecondSafetyGap { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdSafetyGap { get; set; }

        [JsonProperty]
        [Reactive] public double FirstSafetyGapSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double SecondSafetyGapSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdSafetyGapSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double FirstSparkOut { get; set; }

        [JsonProperty]
        [Reactive] public double SecondSparkOut { get; set; }

        [JsonProperty]
        [Reactive] public double ThirdSparkOut { get; set; }


        [JsonProperty]
        [Reactive] public double EscapeCutDis { get; set; }

        [JsonProperty]
        [Reactive] public double EscapeCutSpeed { get; set; }

        /// <summary>Rapid 相对 Safety 的余量（μm）；RapidZ = SafetyZ − 本值。默认 200。</summary>
        [JsonProperty]
        [Reactive] public double RapidSafetyGap { get; set; } = 200;

        [JsonProperty]
        [Reactive] public double AutoDressWheelSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double AutoDressDressSpeed { get; set; }

        [JsonProperty]
        [Reactive] public double AutoDressDressWear { get; set; }

        [JsonProperty]
        [Reactive] public double AutoDressSafetyGap { get; set; }

        [JsonProperty]
        [Reactive] public double AutoDress2ndFeedSpeed { get; set; }

        [JsonProperty]
        [Reactive] public bool AutoDress1stGrindUse { get; set; }

        [JsonProperty]
        [Reactive] public bool AutoDress2ndGrindUse { get; set; }

        [JsonProperty]
        [Reactive] public bool AutoDress3rdGrindUse { get; set; }

        /// <summary>Dress 轴触点持久化（μm）；≤0 时用 SystemConfig.DressTouchPosition。</summary>
        [JsonProperty]
        [Reactive] public double DressTouchPositionPersist { get; set; }

        /// <summary>砂轮累计磨损（μm）；跨片持久化，预分配 TouchZ 叠加。</summary>
        [JsonProperty]
        [Reactive] public double WheelWearAccumulated { get; set; }

        /// <summary>砂轮累计磨损上限（μm）；≥ 此值弹窗提醒换砂轮；0=不检查。</summary>
        [JsonProperty]
        [Reactive] public double WheelWearMaxLimit { get; set; } = 300;

        /// <summary>Wear2 少磨及格上限（μm）；Wear2&gt;本值则重磨 1st；0=关闭该段检查。</summary>
        [JsonProperty]
        [Reactive] public double Wear2MaxLimit { get; set; } = 10;

        /// <summary>Wear3 少磨及格上限（μm）；Wear3&gt;本值则重磨 2nd；0=关闭该段检查。</summary>
        [JsonProperty]
        [Reactive] public double Wear3MaxLimit { get; set; } = 10;

        /// <summary>Wear4 少磨及格上限（μm）；Wear4&gt;本值则重磨 3rd；0=关闭该段检查。</summary>
        [JsonProperty]
        [Reactive] public double Wear4MaxLimit { get; set; } = 10;

        /// <summary>每段允许重磨次数；≤0=关闭全部及格检查。</summary>
        [JsonProperty]
        [Reactive] public int GrindRetryMax { get; set; } = 1;

    }
}
