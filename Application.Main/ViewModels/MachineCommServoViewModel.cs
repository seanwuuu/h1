using Hardware.ModbusTcp.Base;
using MahApps.Metro.Controls.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    public class MachineCommServoViewModel : ReactiveObject
    {

        private readonly IModbusTcpService ModbusService;

        private readonly IDialogCoordinator _dialogCoordinator;

        private  CancellationTokenSource _pollingCancellationTokenSource = new CancellationTokenSource();

        // 属性定义
        [Reactive]
        public string IpAddress { get; set; } = "127.0.0.1";
        [Reactive]
        public int Port { get; set; } = 502;
        [Reactive]
        public byte SlaveId { get; set; } = 1;
        [Reactive]
        public ushort StartAddress { get; set; } = 0;
        [Reactive]
        public ushort NumberOfRegisters { get; set; } = 10;
        [Reactive]
        public bool IsConnected { get; set; }
        [Reactive]
        public bool IsPolling { get; set; }
        [Reactive]
        public int PollingInterval { get; set; } = 100;
        [Reactive]
        public string ReceivedData { get; set; } = "";
        [Reactive]
        public string StatusMessage { get; set; } = "Ready";
        [Reactive]
        public ushort WriteAddress { get; set; } = 0;
        [Reactive]
        public string WriteData { get; set; } = "0";
        [Reactive]
        public bool WriteAsCoil { get; set; } = false;

        [Reactive]
        public string ConnectionStatusColor { get; set; } = "#FFD32F2F"; // 红色

        public ICommand ConnectCommand { get; private set; }
        public ICommand DisconnectCommand { get; private set; }
        public ICommand ReadHoldingRegistersCommand { get; private set; }
        public ICommand ReadInputRegistersCommand { get; private set; }
        public ICommand ReadCoilsCommand { get; private set; }
        public ICommand ReadInputsCommand { get; private set; }
        public ICommand WriteRegisterCommand { get; private set; }
        public ICommand StartPollingCommand { get; private set; }
        public ICommand StopPollingCommand { get; private set; }
        public ICommand ClearLogCommand { get; private set; }


        public MachineCommServoViewModel(IModbusTcpService modbusService,
                                        IDialogCoordinator dialogCoordinator = null)
        {
            ModbusService = modbusService;

            _dialogCoordinator = dialogCoordinator;

            ConnectCommand = ReactiveCommand.CreateFromTask(ConnectAsync);

            DisconnectCommand = ReactiveCommand.CreateFromTask(DisconnectAsync);

            ReadHoldingRegistersCommand = ReactiveCommand.CreateFromTask(ReadHoldingRegistersAsync);

            ClearLogCommand = ReactiveCommand.Create(ClearLog);

            WriteRegisterCommand = ReactiveCommand.CreateFromTask(WriteAsync);

            ReadCoilsCommand = ReactiveCommand.CreateFromTask(ReadCoilsAsync);

            StartPollingCommand = ReactiveCommand.CreateFromTask(StartPollingAsync);

            StopPollingCommand = ReactiveCommand.Create(StopPolling);


        }

        private async Task ReadHoldingRegistersAsync()
        {
            try
            {
                var data = await ModbusService.ReadHoldingRegistersAsync(
                    SlaveId,
                    StartAddress,
                    NumberOfRegisters
                );

                DisplayRegisterData("Holding Registers", data);
            }
            catch (Exception ex)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Read holding registers error: {ex.Message}");
                await ShowErrorDialogAsync("Read Error", $"Failed to read holding registers: {ex.Message}");
            }
        }

        private void DisplayRegisterData(string registerType, ushort[] data)
        {
            var hexString = string.Join(" ", data.Select(x => x.ToString("X4")));
            var decimalString = string.Join(", ", data);

            var logMessage = $"[{DateTime.Now:HH:mm:ss}] {registerType} [{StartAddress}-{StartAddress + data.Length - 1}]\n" +
                           $"  Hex: {hexString}\n" +
                           $"  Dec: {decimalString}\n";
                    

            AddLogMessage(logMessage);

        }

        private void AddLogMessage(string message)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                ReceivedData = message + "\n\n" + ReceivedData;

                // 限制日志长度
                if (ReceivedData.Length > 10000)
                {
                    var lines = ReceivedData.Split(new[] { "\n\n" }, StringSplitOptions.None);
                    ReceivedData = string.Join("\n\n", lines.Take(20));
                }
            });
        }

        private void ClearLog()
        {
            ReceivedData = "";

            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Log cleared");
        }

        private async Task ConnectAsync()
        {
            try
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                {
                    var result = await ModbusService.ConnectAsync(IpAddress, Port, cts.Token);

                    if (!result)
                    {
                        await ShowErrorDialogAsync("Connection Failed", "Unable to connect to the Modbus device.");
                    }
                    else
                    {
                        AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Server Connected");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Connection timeout");
                await ShowErrorDialogAsync("Connection Timeout", "Connection attempt timed out after 10 seconds.");
            }
            catch (Exception ex)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Connection error: {ex.Message}");
                await ShowErrorDialogAsync("Connection Error", $"Failed to connect: {ex.Message}");
            }
        }

        private async Task DisconnectAsync()
        {
            try
            {
                // StopPolling();
                await ModbusService.DisconnectAsync();
            }
            catch (Exception ex)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Disconnect error: {ex.Message}");
                await ShowErrorDialogAsync("Disconnect Error", $"Error while disconnecting: {ex.Message}");
            }
        }

        private async Task ShowErrorDialogAsync(string title, string message)
        {
            if (_dialogCoordinator != null)
            {
                await _dialogCoordinator.ShowMessageAsync(this, title, message, MessageDialogStyle.Affirmative);
            }
            else
            {
                // Fallback to MessageBox
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
            }

        }

        private bool TryParseCoilValue(string input, out bool result)
        {
            result = false;

            if (string.IsNullOrWhiteSpace(input))
                return false;

            input = input.Trim().ToLower();

            switch (input)
            {
                case "true":
                case "1":
                case "on":
                case "yes":
                case "t":
                case "y":
                    result = true;
                    return true;

                case "false":
                case "0":
                case "off":
                case "no":
                case "f":
                case "n":
                    result = false;
                    return true;

                default:
                    return false;
            }
        }

        private bool IsRangeSyntax(string input, out int count, out bool value)
        {
            count = 0;
            value = false;

            if (string.IsNullOrWhiteSpace(input))
                return false;

            var starIndex = input.IndexOf('*');
            if (starIndex <= 0 || starIndex >= input.Length - 1)
                return false;

            var countPart = input.Substring(0, starIndex).Trim();
            var valuePart = input.Substring(starIndex + 1).Trim();

            if (!int.TryParse(countPart, out count) || count <= 0)
                return false;

            if (!TryParseCoilValue(valuePart, out value))
                return false;

            return true;
        }

        private bool[] ParseMultipleCoilValues(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return Array.Empty<bool>();

            var values = new List<bool>();
            var parts = input.Split(',');

            foreach (var part in parts)
            {
                var trimmedPart = part.Trim();

                if (TryParseCoilValue(trimmedPart, out bool value))
                {
                    values.Add(value);
                }
                // 支持范围语法: 5*true 或 3*false
                else if (IsRangeSyntax(trimmedPart, out int count, out bool rangeValue))
                {
                    for (int i = 0; i < count; i++)
                    {
                        values.Add(rangeValue);
                    }
                }
            }

            return values.ToArray();
        }

        private async Task WriteAsync()
        {
            try
            {
                if (WriteAsCoil)
                {
                    if (WriteData.Contains(','))
                    {
                        try
                        {
                            var coilValues = ParseMultipleCoilValues(WriteData);
                            if (coilValues.Length == 0)
                            {
                                await ShowErrorDialogAsync("Invalid Input",
                                    "No valid coil values found. Please enter comma-separated boolean values.\n" +
                                    "Example: true,false,1,0,on,off,yes,no");
                                return;
                            }

                            // 确认对话框
                            var result = await ShowConfirmationDialogAsync("Multiple Coils Write",
                                $"Write {coilValues.Length} coils starting at address {WriteAddress}?\n\n" +
                                $"Values: {string.Join(", ", coilValues.Select(v => v.ToString()))}");

                            if (result != true) return;

                            await ModbusService.WriteMultipleCoilsAsync(SlaveId, WriteAddress, coilValues);

                            var endAddress = WriteAddress + coilValues.Length - 1;
                            var trueCount = coilValues.Count(v => v);
                            var falseCount = coilValues.Length - trueCount;

                            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Wrote {coilValues.Length} coils [{WriteAddress}-{endAddress}]\n" +
                                         $"  TRUE: {trueCount}, FALSE: {falseCount}\n" +
                                         $"  Values: {string.Join(" ", coilValues.Select(v => v ? "1" : "0"))}");

                            // 批量更新UI状态显示
                            UpdateMultipleCoilDisplayStates(WriteAddress, coilValues);
                        }
                        catch (Exception ex)
                        {
                            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Error writing multiple coils: {ex.Message}");
                            throw;
                        }
                    }
                    else
                    {
                        // 写入线圈
                        if (bool.TryParse(WriteData, out var boolValue) ||
                            WriteData == "1" || WriteData == "0")
                        {
                            boolValue = WriteData == "1" || WriteData.ToLower() == "true";
                            await ModbusService.WriteSingleCoilAsync(SlaveId, WriteAddress, boolValue);
                            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Wrote coil {WriteAddress} = {boolValue}");
                        }
                        else
                        {
                            await ShowErrorDialogAsync("Invalid Input", "For coil write, please use 'true/false' or '1/0'.");
                        }
                    }
                   
                }
                else
                {
                    // 写入寄存器
                    if (WriteData.Contains(','))
                    {
                        // 写入多个寄存器
                        var values = WriteData.Split(',')
                            .Select(s => ushort.TryParse(s.Trim(), out var result) ? result : (ushort)0)
                            .ToArray();

                        await ModbusService.WriteMultipleRegistersAsync(SlaveId, WriteAddress, values);
                        AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Wrote {values.Length} registers starting at {WriteAddress}");
                    }
                    else
                    {
                        // 写入单个寄存器
                        if (ushort.TryParse(WriteData, out var value))
                        {
                            await ModbusService.WriteSingleRegisterAsync(SlaveId, WriteAddress, value);
                            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Wrote register {WriteAddress} = {value}");
                        }
                        else
                        {
                            await ShowErrorDialogAsync("Invalid Input", "For register write, please enter a valid number (0-65535) or comma-separated numbers.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Write error: {ex.Message}");
                await ShowErrorDialogAsync("Write Error", $"Failed to write: {ex.Message}");
            }
        }

        private async Task ReadCoilsAsync()
        {
            try
            {
                var data = await ModbusService.ReadCoilsAsync(
                    SlaveId,
                    StartAddress,
                    (ushort)NumberOfRegisters
                );

                DisplayCoilData("Coils", data);
            }
            catch (Exception ex)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Read coils error: {ex.Message}");
                await ShowErrorDialogAsync("Read Error", $"Failed to read coils: {ex.Message}");
            }
        }

        private void DisplayCoilData(string coilType, bool[] data)
        {
            var binaryString = string.Join("", data.Select(b => b ? "1" : "0"));
            var hexString = "";

            if (data.Length > 0)
            {
                var paddedBinary = binaryString.PadLeft(((data.Length + 7) / 8) * 8, '0');
                var bytes = new byte[(data.Length + 7) / 8];
                for (int i = 0; i < bytes.Length; i++)
                {
                    var byteStr = paddedBinary.Substring(i * 8, Math.Min(8, paddedBinary.Length - i * 8));
                    bytes[i] = Convert.ToByte(byteStr, 2);
                }
                hexString = BitConverter.ToString(bytes).Replace("-", " ");
            }

            var logMessage = $"[{DateTime.Now:HH:mm:ss}] {coilType} [{StartAddress}-{StartAddress + data.Length - 1}]\n" +
                           $"  Binary: {binaryString}\n" +
                           $"  Hex: {hexString}";

            AddLogMessage(logMessage);
        }

        private async Task StartPollingAsync()
        {
         
            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Started polling with interval {PollingInterval}ms");

            _ = Task.Run(async () =>
            {
                while (IsPolling && ModbusService.IsConnected && !_pollingCancellationTokenSource.Token.IsCancellationRequested)
                {
                    try
                    {
                        await ReadHoldingRegistersAsync();
                        await Task.Delay(PollingInterval, _pollingCancellationTokenSource.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Polling error: {ex.Message}");
                        await Task.Delay(1000, _pollingCancellationTokenSource.Token);
                    }
                }

                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Stopped polling");
            });

            await Task.CompletedTask;
        }

        private void StopPolling()
        {
            if (!IsPolling) return;

            _pollingCancellationTokenSource.Cancel();
            _pollingCancellationTokenSource.Dispose();
            // 重新创建 CancellationTokenSource
            _pollingCancellationTokenSource = new CancellationTokenSource();

            AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Polling stopped");
        }

        private void UpdateMultipleCoilDisplayStates(ushort startAddress, bool[] values)
        {
            if (values == null || values.Length == 0) return;

            try
            {
                // 生成二进制字符串
                var binaryString = string.Join("", values.Select(b => b ? "1" : "0"));
                var endAddress = startAddress + values.Length - 1;

                // 记录到日志
                var logMessage = $"[{DateTime.Now:HH:mm:ss}] Coils [{startAddress}-{endAddress}]: {binaryString}";
                AddLogMessage(logMessage);
            }
            catch (Exception ex)
            {
                AddLogMessage($"[{DateTime.Now:HH:mm:ss}] Error: {ex.Message}");
            }
        }

        private async Task<bool> ShowConfirmationDialogAsync(string title, string message)
        {
            if (_dialogCoordinator != null)
            {
                var result = await _dialogCoordinator.ShowMessageAsync(
                    this,
                    title,
                    message,
                    MessageDialogStyle.AffirmativeAndNegative,
                    new MetroDialogSettings
                    {
                        AffirmativeButtonText = "Yes",
                        NegativeButtonText = "No",
                        AnimateShow = true,
                        AnimateHide = true
                    });

                return result == MessageDialogResult.Affirmative;
            }
            else
            {
                var result = MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question);
                return result == MessageBoxResult.Yes;
            }
        }


    }
}
