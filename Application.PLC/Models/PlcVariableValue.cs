using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.PLC.Models
{
    public class PlcVariableValue
    {
        /// <summary>
        /// 变量名称
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// 当前值（object 类型，使用时需要转换）
        /// </summary>
        public object Value { get; set; }

        /// <summary>
        /// 数据类型
        /// </summary>
        public string DataType { get; set; }

        /// <summary>
        /// 最后更新时间
        /// </summary>
        public DateTime LastUpdateTime { get; set; }

        /// <summary>
        /// 是否有效
        /// </summary>
        public bool IsValid { get; set; }

        /// <summary>
        /// 错误信息
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// 获取值并转换为指定类型
        /// </summary>
        public T GetValue<T>()
        {
            if (!IsValid || Value == null)
                return default;

            try
            {
                return (T)Convert.ChangeType(Value, typeof(T));
            }
            catch
            {
                return default;
            }
        }

        /// <summary>
        /// 获取值（float）
        /// </summary>
        public float GetFloat() => GetValue<float>();

        /// <summary>
        /// 获取值（double）
        /// </summary>
        public double GetDouble() => GetValue<double>();

        /// <summary>
        /// 获取值（int）
        /// </summary>
        public int GetInt() => GetValue<int>();

        /// <summary>
        /// 获取值（uint）
        /// </summary>
        public uint GetUInt() => GetValue<uint>();

        /// <summary>
        /// 获取值（ushort）
        /// </summary>
        public ushort GetUShort() => GetValue<ushort>();

        /// <summary>
        /// 获取值（bool）
        /// </summary>
        public bool GetBool() => GetValue<bool>();

        /// <summary>
        /// 获取值（string）
        /// </summary>
        public string GetString() => Value?.ToString() ?? "";
    }
}
