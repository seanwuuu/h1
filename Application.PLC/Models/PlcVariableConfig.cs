using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.PLC.Models
{
    public class PlcVariableConfig
    {
        /// <summary>
        /// PLC 服务器地址
        /// </summary>
        public string ServerUrl { get; set; } = "opc.tcp://192.168.0.10:4840";

        /// <summary>
        /// 用户名（可选）
        /// </summary>
        public string Username { get; set; }

        /// <summary>
        /// 密码（可选）
        /// </summary>
        public string Password { get; set; }

        /// <summary>
        /// 订阅间隔（毫秒）
        /// </summary>
        public int SamplingInterval { get; set; } = 500;

        /// <summary>
        /// 变量定义列表
        /// </summary>
        public List<PlcVariableDefinition> Variables { get; set; } = new List<PlcVariableDefinition>();
    }

    public class PlcVariableDefinition
    {
        /// <summary>
        /// 变量名称（用于字典键名）
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// 节点 ID
        /// </summary>
        public string NodeId { get; set; }

        /// <summary>
        /// 数据类型: Bool, Byte, Short, UShort, Int, UInt, Float, Double, String
        /// </summary>
        public string DataType { get; set; }

        /// <summary>
        /// 描述（可选）
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool Enabled { get; set; } = true;
    }

}
