using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.ModbusTcp.Base
{
    public interface IModbusTcpService
    {
        /// <summary>
        /// 连接状态变化事件
        /// </summary>
        event EventHandler<ConnectionStatusChangedEventArgs> ConnectionStatusChanged;

        /// <summary>
        /// 数据接收事件
        /// </summary>
        event EventHandler<string> DataReceived;

        /// <summary>
        /// 当前连接状态
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// 当前连接状态文本
        /// </summary>
        string ConnectionStatus { get; }

        /// <summary>
        /// 连接到 Modbus TCP 设备
        /// </summary>
        /// <param name="ipAddress">IP 地址</param>
        /// <param name="port">端口</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>连接结果</returns>
        Task<bool> ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken = default);

        /// <summary>
        /// 断开连接
        /// </summary>
        Task DisconnectAsync();

        /// <summary>
        /// 读取保持寄存器
        /// </summary>
        Task<ushort[]> ReadHoldingRegistersAsync(byte slaveId, ushort startAddress, ushort numberOfRegisters, CancellationToken cancellationToken = default);

        /// <summary>
        /// 读取输入寄存器
        /// </summary>
        Task<ushort[]> ReadInputRegistersAsync(byte slaveId, ushort startAddress, ushort numberOfRegisters, CancellationToken cancellationToken = default);

        /// <summary>
        /// 读取线圈状态
        /// </summary>
        Task<bool[]> ReadCoilsAsync(byte slaveId, ushort startAddress, ushort numberOfCoils, CancellationToken cancellationToken = default);

        /// <summary>
        /// 读取离散输入
        /// </summary>
        Task<bool[]> ReadInputsAsync(byte slaveId, ushort startAddress, ushort numberOfInputs, CancellationToken cancellationToken = default);

        /// <summary>
        /// 写入单个寄存器
        /// </summary>
        Task WriteSingleRegisterAsync(byte slaveId, ushort address, ushort value, CancellationToken cancellationToken = default);

        /// <summary>
        /// 写入多个寄存器
        /// </summary>
        Task WriteMultipleRegistersAsync(byte slaveId, ushort startAddress, ushort[] values, CancellationToken cancellationToken = default);

        /// <summary>
        /// 写入单个线圈
        /// </summary>
        Task WriteSingleCoilAsync(byte slaveId, ushort address, bool value, CancellationToken cancellationToken = default);

        /// <summary>
        /// 写入多个线圈
        /// </summary>
        Task WriteMultipleCoilsAsync(byte slaveId, ushort startAddress, bool[] values, CancellationToken cancellationToken = default);
    }

}
