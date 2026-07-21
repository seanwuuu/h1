using Application.Run.Models;
using System.Globalization;

namespace Application.Run.Services
{
    /// <summary>系统标定快照与 UI 字符串互转。</summary>
    public static class OperationFsmSystemConfigMapper
    {
        public static string ReadField(OperationFsmSystemEditSnapshot snapshot, OperationFsmSystemFieldDescriptor descriptor)
        {
            if (snapshot == null || descriptor == null)
                return string.Empty;

            var value = GetValue(snapshot, descriptor.Key);
            return value.ToString("G", CultureInfo.InvariantCulture);
        }

        public static bool TryWriteField(
            OperationFsmSystemEditSnapshot snapshot,
            OperationFsmSystemFieldDescriptor descriptor,
            string text,
            out string error)
        {
            error = null;
            if (snapshot == null || descriptor == null)
            {
                error = "系统标定为空";
                return false;
            }

            if (!double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                error = $"{descriptor.Label} 须为数字";
                return false;
            }

            SetValue(snapshot, descriptor.Key, value);
            return true;
        }

        private static double GetValue(OperationFsmSystemEditSnapshot snapshot, OperationFsmSystemFieldKey key)
        {
            switch (key)
            {
                case OperationFsmSystemFieldKey.ZAxisTableTouchPosition:
                    return snapshot.ZAxisTableTouchPosition;
                case OperationFsmSystemFieldKey.DressTouchPosition:
                    return snapshot.DressTouchPosition;
                case OperationFsmSystemFieldKey.DressWheelPosition:
                    return snapshot.DressWheelPosition;
                case OperationFsmSystemFieldKey.DressTurnSpeed:
                    return snapshot.DressTurnSpeed;
                default:
                    return 0;
            }
        }

        private static void SetValue(OperationFsmSystemEditSnapshot snapshot, OperationFsmSystemFieldKey key, double value)
        {
            switch (key)
            {
                case OperationFsmSystemFieldKey.ZAxisTableTouchPosition:
                    snapshot.ZAxisTableTouchPosition = value;
                    break;
                case OperationFsmSystemFieldKey.DressTouchPosition:
                    snapshot.DressTouchPosition = value;
                    break;
                case OperationFsmSystemFieldKey.DressWheelPosition:
                    snapshot.DressWheelPosition = value;
                    break;
                case OperationFsmSystemFieldKey.DressTurnSpeed:
                    snapshot.DressTurnSpeed = value;
                    break;
            }
        }
    }
}
