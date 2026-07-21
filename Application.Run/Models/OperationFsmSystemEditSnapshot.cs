using Application.Share.Config;
using Hardware.ControlCard.Base;

namespace Application.Run.Models
{
    /// <summary>主流程弹窗编辑用系统标定快照（关弹窗未存储则丢弃）。</summary>
    public sealed class OperationFsmSystemEditSnapshot
    {
        public double ZAxisTableTouchPosition { get; set; }
        public double DressTouchPosition { get; set; }
        public double DressWheelPosition { get; set; }
        public double DressTurnSpeed { get; set; }

        public OperationFsmSystemEditSnapshot Clone()
        {
            return new OperationFsmSystemEditSnapshot
            {
                ZAxisTableTouchPosition = ZAxisTableTouchPosition,
                DressTouchPosition = DressTouchPosition,
                DressWheelPosition = DressWheelPosition,
                DressTurnSpeed = DressTurnSpeed
            };
        }

        public bool ValueEquals(OperationFsmSystemEditSnapshot other)
        {
            if (other == null)
                return false;

            return ZAxisTableTouchPosition == other.ZAxisTableTouchPosition
                && DressTouchPosition == other.DressTouchPosition
                && DressWheelPosition == other.DressWheelPosition
                && DressTurnSpeed == other.DressTurnSpeed;
        }

        public static OperationFsmSystemEditSnapshot FromManager(ISystemConfigManager manager)
        {
            var software = manager.SoftwareConfig;
            return new OperationFsmSystemEditSnapshot
            {
                ZAxisTableTouchPosition = software?.Z_AxisTableTouchPosition ?? 0,
                DressTouchPosition = software?.DressTouchPosition ?? 0,
                DressWheelPosition = software?.DressWheelPosition ?? 0,
                DressTurnSpeed = manager.DressTurnAxisParams?.速度 ?? 0
            };
        }

        /// <summary>写回内存单例；磨刀石转速 &gt;0 时同步轴卡 DressTurn RunSpeed。</summary>
        public void ApplyToManager(ISystemConfigManager manager)
        {
            var software = manager.SoftwareConfig;
            software.Z_AxisTableTouchPosition = ZAxisTableTouchPosition;
            software.DressTouchPosition = DressTouchPosition;
            software.DressWheelPosition = DressWheelPosition;

            if (manager.DressTurnAxisParams != null)
                manager.DressTurnAxisParams.速度 = DressTurnSpeed;

            if (DressTurnSpeed > 0)
            {
                var dressTurn = manager.ControlCardConfig?.ControlCardParameter?[AxisType.DressTurn];
                if (dressTurn != null)
                    dressTurn.RunSpeed = DressTurnSpeed;
            }
        }
    }
}
