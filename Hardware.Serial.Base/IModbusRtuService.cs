using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Serial.Base
{
    public interface IModbusRtuService
    {
        // 连接状态的可观察流，用于UI响应式更新
        IObservable<bool> ConnectionStatus { get; }

        // 连接操作
        Task<bool> ConnectAsync(string portName, int baudRate, Parity parity, int dataBits, StopBits stopBits);

        // 断开连接
        void Disconnect();

        // 读取保持寄存器
        Task<ushort[]> ReadHoldingRegistersAsync(byte slaveId, ushort startAddress, ushort numberOfPoints);

        // 写入单个寄存器
        Task WriteSingleRegisterAsync(byte slaveId, ushort registerAddress, ushort value);

        // ... 可以根据需要扩展更多读写方法
    }
}
