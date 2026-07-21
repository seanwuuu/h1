using System;
using System.IO.Ports;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading;
using System.Threading.Tasks;
using NModbus;
using NModbus.Serial;
using Logger;

namespace Hardware.Serial.Base
{
    public class ModbusRtuService : IModbusRtuService, IDisposable
    {
        private readonly SemaphoreSlim _masterLock = new SemaphoreSlim(1, 1);
        private readonly BehaviorSubject<bool> _connectionStatusSubject = new BehaviorSubject<bool>(false);
        private SerialPort _serialPort;
        private IModbusMaster _master;
        private CancellationTokenSource _pollingCts;
        private bool _disposed = false;

        public IObservable<bool> ConnectionStatus => _connectionStatusSubject.AsObservable();

        public async Task<bool> ConnectAsync(string portName, int baudRate, Parity parity, int dataBits, StopBits stopBits)
        {
            await DisconnectAsync();
            try
            {
                _serialPort = new SerialPort(portName, baudRate, parity, dataBits, stopBits);
                _serialPort.ReadTimeout = 1000;
                _serialPort.WriteTimeout = 1000;
                _serialPort.Open();

                var adapter = new SerialPortAdapter(_serialPort);
                var factory = new ModbusFactory();
                _master = factory.CreateRtuMaster(adapter);

                _connectionStatusSubject.OnNext(true);
                Logs.LogInfo($"成功连接到 {portName}");
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogInfo($"连接失败: {ex.Message}");
                _connectionStatusSubject.OnNext(false);
                return false;
            }
        }

        private async Task DisconnectAsync()
        {
            StopPolling();
            if (_master != null)
            {
                await Task.Run(() => _master.Dispose());
                _master = null;
            }
            if (_serialPort != null && _serialPort.IsOpen)
            {
                await Task.Run(() => _serialPort.Close());
                _serialPort.Dispose();
            }
            _connectionStatusSubject.OnNext(false);
            Logs.LogInfo("串口已断开连接");
        }

        public void Disconnect()
        {
            DisconnectAsync().GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pollingCts?.Cancel();
            _masterLock?.Dispose();
            _master?.Dispose();
            _serialPort?.Dispose();
            _connectionStatusSubject?.Dispose();
        }

        public async Task<ushort[]> ReadHoldingRegistersAsync(byte slaveId, ushort startAddress, ushort numberOfPoints)
        {
            if (_master == null || _serialPort?.IsOpen != true)
                throw new InvalidOperationException("设备未连接。");

            await _masterLock.WaitAsync();
            try
            {
                return await _master.ReadHoldingRegistersAsync(slaveId, startAddress, numberOfPoints);
            }
            finally
            {
                _masterLock.Release();
            }
        }

        public async Task WriteSingleRegisterAsync(byte slaveId, ushort registerAddress, ushort value)
        {
            if (_master == null || _serialPort?.IsOpen != true)
                throw new InvalidOperationException("设备未连接。");

            await _masterLock.WaitAsync();
            try
            {
                await _master.WriteSingleRegisterAsync(slaveId, registerAddress, value);
            }
            finally
            {
                _masterLock.Release();
            }
        }

        public void StartPolling(byte slaveId, ushort startAddress, ushort numberOfPoints, int intervalMs, Action<ushort[]> onDataReceived)
        {
            StopPolling();
            _pollingCts = new CancellationTokenSource();
            _ = Task.Run(async () =>
            {
                while (!_pollingCts.Token.IsCancellationRequested)
                {
                    try
                    {
                        var data = await ReadHoldingRegistersAsync(slaveId, startAddress, numberOfPoints);
                        onDataReceived?.Invoke(data);
                    }
                    catch (Exception ex)
                    {
                        Logs.LogInfo($"轮询数据时出错: {ex.Message}");
                    }
                    await Task.Delay(intervalMs, _pollingCts.Token);
                }
            }, _pollingCts.Token);
        }

        public void StopPolling()
        {
            _pollingCts?.Cancel();
        }
    }
}