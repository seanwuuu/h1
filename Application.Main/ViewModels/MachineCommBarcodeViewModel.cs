using Hardware.Serial.Base;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.ToolTip;

namespace Application.Main.ViewModels
{
    public class MachineCommBarcodeViewModel:ReactiveObject
    {


        private IModbusRtuService ModbusService;

        // 选择的端口
        [Reactive] 
        public string SelectedPort { get; set; } = "COM1";

        // 选择的波特率
        [Reactive]
        public int SelectedBaudRate { get; set; } = 9600;

        // 选择的数据位
        [Reactive] 
        public int SelectedDataBits { get; set; } = 8;

        // 选择的停止位
        [Reactive]
        public string SelectedStopBits { get; set; } = "1";

        // 选择的奇偶校验
        [Reactive] 
        public string SelectedParity { get; set; } = "Even";

        // 输入数据
        [Reactive] 
        public string InputData { get; set; } = "Test Data";

        // 进度条值
        [Reactive] 
        public int ProgressValue { get; set; } = 60;

        // 接收到的数据
        [Reactive]
        public string ReceivedData { get; set; }

        // 连接状态
        [Reactive] 
        public bool IsConnected { get; set; } = false;

        // 连接状态显示文本
        [Reactive]
        public string ConnectionStatus { get; set; } = "Disconnected";


        public ObservableCollection<string> Ports { get; } = new ObservableCollection<string>() { "COM1", "COM2", "COM3", "COM4", "COM5" };
        public ObservableCollection<int> BaudRates { get; } = new ObservableCollection<int>() { 9600, 19200, 38400, 57600, 115200 };
        public ObservableCollection<int> DataBits { get; } = new ObservableCollection<int>() { 7, 8 };
        public ObservableCollection<string> StopBitsOptions { get; } = new ObservableCollection<string> { "1", "1.5", "2" };
        public ObservableCollection<string> ParityModes { get; } = new ObservableCollection<string>() { "None", "Odd", "Even", "Mark", "Space" };

        public ICommand OpenCommand { get; }
        public ICommand CloseCommand { get; }
        public ICommand SendCommand { get; }
        public ICommand ClearCommand { get; }


        public MachineCommBarcodeViewModel(IModbusRtuService modbusService)
        {
                ModbusService = modbusService;

            var canOpen = this.WhenAnyValue(x => x.IsConnected).Select(connected => !connected);
            var canClose = this.WhenAnyValue(x => x.IsConnected).Select(connected => connected);
            var canSend = this.WhenAnyValue(x => x.IsConnected, x => x.InputData)
                .Select(values => values.Item1 && !string.IsNullOrWhiteSpace(values.Item2));


            OpenCommand = ReactiveCommand.CreateFromTask(OnOpenAsync, canOpen);
            CloseCommand = ReactiveCommand.CreateFromTask(OnCloseAsync, canClose);
            SendCommand = ReactiveCommand.CreateFromTask(OnSendAsync, canSend);
            ClearCommand = ReactiveCommand.Create(OnClear);
        }

        private async Task OnOpenAsync()
        {
            Parity parity;
            switch (SelectedParity)
            {
                case "None": parity = Parity.None; break;
                case "Odd": parity = Parity.Odd; break;
                case "Even": parity = Parity.Even; break;
                case "Mark": parity = Parity.Mark; break;
                case "Space": parity = Parity.Space; break;
                default: parity = Parity.None; break;
            }

            StopBits stopBits;
            switch (SelectedStopBits)
            {
                case "1": stopBits = StopBits.One; break;
                case "1.5": stopBits = StopBits.OnePointFive; break;
                case "2": stopBits = StopBits.Two; break;
                default: stopBits = StopBits.One; break;
            }

            try
            {
                bool success = await ModbusService.ConnectAsync(SelectedPort, SelectedBaudRate, parity, SelectedDataBits, stopBits);
                if (success)
                {
                    IsConnected = true;
                    ConnectionStatus = $"已连接 {SelectedPort}";
                    ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 连接成功\n" + ReceivedData;

                }
                else
                {
                    ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 连接失败\n" + ReceivedData;
                    ConnectionStatus = "连接失败";
                }
            }
            catch (Exception ex)
            {
                ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 连接异常: {ex.Message}\n" + ReceivedData;
                ConnectionStatus = "连接异常";
            }
        }

        private async Task OnCloseAsync()
        {
            try
            {
                await Task.Run(() => ModbusService.Disconnect());
                IsConnected = false;
                ConnectionStatus = "已断开";
                ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 已断开连接\n" + ReceivedData;
            }
            catch (Exception ex)
            {
                ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 断开异常: {ex.Message}\n" + ReceivedData;
            }
        }

        private async Task OnSendAsync()
        {
            try
            {
                byte slaveId = 2;
                ushort writeAddress = 25;
                ushort readAddress = 25;
                ushort numberOfPoints = 1;

                if (ushort.TryParse(InputData, out ushort value))
                {
                    await ModbusService.WriteSingleRegisterAsync(slaveId, writeAddress, value);
                    ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 已写入寄存器 {writeAddress}: {value}\n" + ReceivedData;

                    var result = await ModbusService.ReadHoldingRegistersAsync(slaveId, readAddress, numberOfPoints);
                    if (result.Length > 0)
                    {
                        ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 读取寄存器 {readAddress}: {result[0]}\n" + ReceivedData;
                    }
                }
                else
                {
                    ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 输入数据不是有效数字，无法通过 Modbus 写入\n" + ReceivedData;
                }
            }
            catch (Exception ex)
            {
                ReceivedData = $"[{DateTime.Now:HH:mm:ss}] 发送异常: {ex.Message}\n" + ReceivedData;
            }
        }


        private void OnSend()
        {
            ReceivedData = $"[{DateTime.Now:HH:mm:ss}] Sending: {InputData}" + Environment.NewLine +
                          $"[{DateTime.Now:HH:mm:ss}] Data sent successfully" + Environment.NewLine +
                          ReceivedData;
        }

        private void OnClear()
        {
            ReceivedData = "";
        }
    }
}
