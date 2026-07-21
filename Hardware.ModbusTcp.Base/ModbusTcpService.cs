using NModbus;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.ModbusTcp.Base
{
    public class ModbusTcpService : IModbusTcpService, IDisposable
    {
        private TcpClient _tcpClient;
        private IModbusMaster _master;
        private readonly SemaphoreSlim _connectionSemaphore = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _operationSemaphore = new SemaphoreSlim(1, 1);

        public bool IsConnected { get; private set; }
        public string ConnectionStatus { get; private set; } = "Disconnected";

        public event EventHandler<ConnectionStatusChangedEventArgs> ConnectionStatusChanged;
        public event EventHandler<string> DataReceived;

        /// <summary>
        /// 连接到 Modbus TCP 设备
        /// </summary>
        public async Task<bool> ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken = default)
        {
            await _connectionSemaphore.WaitAsync(cancellationToken);

            try
            {
                if (IsConnected)
                {
                    return true;
                }

                UpdateConnectionStatus(false, $"Connecting to {ipAddress}:{port}...");

                // 释放旧的连接
                DisposeResources();

                // 创建新的 TCP 客户端
                _tcpClient = new TcpClient
                {
                    SendTimeout = 5000,
                    ReceiveTimeout = 5000
                };

                // 异步连接
                var connectTask = _tcpClient.ConnectAsync(ipAddress, port);
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);

                var completedTask = await Task.WhenAny(connectTask, timeoutTask);

                if (completedTask == timeoutTask)
                {
                    UpdateConnectionStatus(false, "Connection timeout!");
                    return false;
                }

                await connectTask; // 确保连接完成

                // 创建 Modbus 工厂和 Master
                var factory = new ModbusFactory();
                _master = factory.CreateMaster(_tcpClient);

                // 设置传输设置
                _master.Transport.ReadTimeout = 5000;
                _master.Transport.WriteTimeout = 5000;
                _master.Transport.Retries = 3;

                IsConnected = true;
                UpdateConnectionStatus(true, $"Connected to {ipAddress}:{port}");

                return true;
            }
            catch (OperationCanceledException)
            {
                UpdateConnectionStatus(false, "Connection cancelled");
                throw;
            }
            catch (Exception ex)
            {
                UpdateConnectionStatus(false, $"Connection failed: {ex.Message}");
                DisposeResources();
                return false;
            }
            finally
            {
                _connectionSemaphore.Release();
            }
        }

        /// <summary>
        /// 断开连接
        /// </summary>
        public async Task DisconnectAsync()
        {
            await _connectionSemaphore.WaitAsync();

            try
            {
                if (!IsConnected)
                {
                    return;
                }

                DisposeResources();
                IsConnected = false;
                UpdateConnectionStatus(false, "Disconnected");
            }
            finally
            {
                _connectionSemaphore.Release();
            }
        }

        /// <summary>
        /// 读取保持寄存器
        /// </summary>
        public async Task<ushort[]> ReadHoldingRegistersAsync(byte slaveId, ushort startAddress, ushort numberOfRegisters, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                var data = await Task.Run(() =>
                    _master.ReadHoldingRegisters(slaveId, startAddress, numberOfRegisters),
                    cancellationToken
                );

                OnDataReceived($"Read holding registers [{startAddress}-{startAddress + numberOfRegisters - 1}]: " +
                              string.Join(", ", data));

                return data;
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error reading holding registers: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 读取输入寄存器
        /// </summary>
        public async Task<ushort[]> ReadInputRegistersAsync(byte slaveId, ushort startAddress, ushort numberOfRegisters, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                var data = await Task.Run(() =>
                    _master.ReadInputRegisters(slaveId, startAddress, numberOfRegisters),
                    cancellationToken
                );

                OnDataReceived($"Read input registers [{startAddress}-{startAddress + numberOfRegisters - 1}]: " +
                              string.Join(", ", data));

                return data;
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error reading input registers: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 读取线圈状态
        /// </summary>
        public async Task<bool[]> ReadCoilsAsync(byte slaveId, ushort startAddress, ushort numberOfCoils, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                var data = await Task.Run(() =>
                    _master.ReadCoils(slaveId, startAddress, numberOfCoils),
                    cancellationToken
                );

                OnDataReceived($"Read coils [{startAddress}-{startAddress + numberOfCoils - 1}]: " +
                              string.Join(", ", data));

                return data;
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error reading coils: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 读取离散输入
        /// </summary>
        public async Task<bool[]> ReadInputsAsync(byte slaveId, ushort startAddress, ushort numberOfInputs, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                var data = await Task.Run(() =>
                    _master.ReadInputs(slaveId, startAddress, numberOfInputs),
                    cancellationToken
                );

                OnDataReceived($"Read discrete inputs [{startAddress}-{startAddress + numberOfInputs - 1}]: " +
                              string.Join(", ", data));

                return data;
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error reading discrete inputs: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 写入单个寄存器
        /// </summary>
        public async Task WriteSingleRegisterAsync(byte slaveId, ushort address, ushort value, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                await Task.Run(() =>
                    _master.WriteSingleRegister(slaveId, address, value),
                    cancellationToken
                );

                OnDataReceived($"Write single register [{address}] = {value}");
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error writing single register: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 写入多个寄存器
        /// </summary>
        public async Task WriteMultipleRegistersAsync(byte slaveId, ushort startAddress, ushort[] values, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                await Task.Run(() =>
                    _master.WriteMultipleRegisters(slaveId, startAddress, values),
                    cancellationToken
                );

                OnDataReceived($"Write multiple registers [{startAddress}-{startAddress + values.Length - 1}]");
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error writing multiple registers: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 写入单个线圈
        /// </summary>
        public async Task WriteSingleCoilAsync(byte slaveId, ushort address, bool value, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                await Task.Run(() =>
                    _master.WriteSingleCoil(slaveId, address, value),
                    cancellationToken
                );

                OnDataReceived($"Write single coil [{address}] = {value}");
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error writing single coil: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 写入多个线圈
        /// </summary>
        public async Task WriteMultipleCoilsAsync(byte slaveId, ushort startAddress, bool[] values, CancellationToken cancellationToken = default)
        {
            await EnsureConnectedAsync();
            await _operationSemaphore.WaitAsync(cancellationToken);

            try
            {
                await Task.Run(() =>
                    _master.WriteMultipleCoils(slaveId, startAddress, values),
                    cancellationToken
                );

                OnDataReceived($"Write multiple coils [{startAddress}-{startAddress + values.Length - 1}]");
            }
            catch (Exception ex)
            {
                OnDataReceived($"Error writing multiple coils: {ex.Message}");
                throw;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// 确保已连接
        /// </summary>
        private async Task EnsureConnectedAsync()
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Not connected to Modbus device");
            }

            if (_tcpClient == null || _master == null)
            {
                throw new InvalidOperationException("Modbus client is not initialized");
            }

            await Task.CompletedTask;
        }

        /// <summary>
        /// 更新连接状态
        /// </summary>
        private void UpdateConnectionStatus(bool isConnected, string message)
        {
            IsConnected = isConnected;
            ConnectionStatus = isConnected ? "Connected" : "Disconnected";

            ConnectionStatusChanged?.Invoke(this,
                new ConnectionStatusChangedEventArgs(isConnected, message));

            OnDataReceived($"[{DateTime.Now:HH:mm:ss}] {message}");
        }

        /// <summary>
        /// 触发数据接收事件
        /// </summary>
        private void OnDataReceived(string message)
        {
            DataReceived?.Invoke(this, message);
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        private void DisposeResources()
        {
            try
            {
                _master?.Dispose();
                _tcpClient?.Close();
                _tcpClient?.Dispose();
            }
            catch
            {
                // 忽略资源释放时的异常
            }
            finally
            {
                _master = null;
                _tcpClient = null;
            }
        }

        /// <summary>
        /// 实现 IDisposable
        /// </summary>
        public void Dispose()
        {
            _connectionSemaphore?.Dispose();
            _operationSemaphore?.Dispose();
            DisposeResources();
        }
    }
}
