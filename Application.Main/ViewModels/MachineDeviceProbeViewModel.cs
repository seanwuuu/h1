using Application.PLC.Interfaces;
using Application.PLC.Models;
using Application.PLC.Services;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Application.Main.ViewModels
{
    /// <summary>PLC 变量探针页：连接状态、缓存轮询显示与手动写入。</summary>
    public class MachineDeviceProbeViewModel : ReactiveObject
    {
        private const int CachePollIntervalMs = 500;

        private readonly IPlcService _plcService;
        private readonly DispatcherTimer _cachePollTimer;
        private bool _isInitialized = false;

        public IPlcService PlcService => _plcService;

        public ObservableCollection<PlcVariableItem> Variables { get; } = new ObservableCollection<PlcVariableItem>();

        [Reactive]
        public string ConnectionStatus { get; set; }

        [Reactive]
        public bool IsBusy { get; set; }

        public ReactiveCommand<PlcVariableItem, Unit> WriteCommand { get; }
        public ReactiveCommand<Unit, Unit> WriteAllCommand { get; }
        public ReactiveCommand<Unit, Unit> RefreshCommand { get; }

        public MachineDeviceProbeViewModel(IPlcService plcService)
        {
            _plcService = plcService;

            WriteCommand = ReactiveCommand.CreateFromTask<PlcVariableItem>(ExecuteWriteAsync,
                this.WhenAnyValue(x => x.PlcService.IsConnected));

            WriteAllCommand = ReactiveCommand.CreateFromTask(ExecuteWriteAllAsync,
                this.WhenAnyValue(x => x.PlcService.IsConnected));

            RefreshCommand = ReactiveCommand.CreateFromTask(ExecuteRefreshAsync,
                this.WhenAnyValue(x => x.PlcService.IsConnected));

            _plcService.ConnectionStatusChanged += OnConnectionStatusChanged;

            // 轮询读缓存刷新 UI；不订 VariableValueChanged，避免双通道
            if (_plcService is KeyencePlcService service)
            {
                service.ConfigurationLoaded += OnConfigurationLoaded;
            }

            _cachePollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(CachePollIntervalMs)
            };
            _cachePollTimer.Tick += OnCachePollTick;
            _cachePollTimer.Start();

            LoadVariablesFromService();
        }

        /// <summary>配置加载完成后重建变量列表。</summary>
        private void OnConfigurationLoaded(object sender, EventArgs e)
        {
            Logs.LogInfo($"[Plc] OnConfigurationLoaded: 配置已加载，重新加载变量列表");
            LoadVariablesFromService();
        }

        /// <summary>定时从 IPlcService 缓存刷新界面显示值。</summary>
        private void OnCachePollTick(object sender, EventArgs e)
        {
            if (!_plcService.IsConnected || Variables.Count == 0)
                return;

            RefreshDisplayValues();
        }

        /// <summary>从 Service 加载变量定义（名称、类型等）。</summary>
        private void LoadVariablesFromService()
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                var allVariables = _plcService.GetAllVariables();
                System.Diagnostics.Debug.WriteLine($"LoadVariablesFromService: 加载了 {allVariables.Count} 个变量");

                bool needRefresh = false;

                if (Variables.Count != allVariables.Count)
                {
                    needRefresh = true;
                }
                else
                {
                    foreach (var item in allVariables)
                    {
                        bool found = false;
                        foreach (var v in Variables)
                        {
                            if (v.Name == item.Key)
                            {
                                found = true;
                                break;
                            }
                        }
                        if (!found)
                        {
                            needRefresh = true;
                            break;
                        }
                    }
                }

                if (needRefresh)
                {
                    Variables.Clear();
                    foreach (var item in allVariables)
                    {
                        System.Diagnostics.Debug.WriteLine($"  添加变量: {item.Key}, DataType: {item.Value.DataType}");
                        Variables.Add(new PlcVariableItem
                        {
                            Name = item.Key,
                            DisplayName = $"{item.Key} ({item.Value.DataType})",
                            DataType = item.Value.DataType,
                            WriteValue = GetDefaultWriteValue(item.Value.DataType),
                            Value = item.Value.Value
                        });
                    }
                }
                else
                {
                    RefreshDisplayValues();
                }
            });
        }

        /// <summary>把缓存中的当前值刷到列表绑定属性。</summary>
        private void RefreshDisplayValues()
        {
            foreach (var variable in Variables)
            {
                var newValue = _plcService[variable.Name];
                if (newValue != null)
                {
                    variable.Value = newValue;
                }
            }
        }

        private async Task ExecuteWriteAsync(PlcVariableItem variable)
        {
            if (!_plcService.IsConnected)
            {
                MessageBox.Show("PLC未连接", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            IsBusy = true;
            try
            {
                var success = await _plcService.WriteVariableAsync(variable.Name, variable.WriteValue);
                if (success)
                {
                    ConnectionStatus = $"{variable.Name} 写入成功: {variable.WriteValue}";
                    Logs.LogInfo($"[Plc] {variable.Name} 写入成功: {variable.WriteValue}");
                    variable.WriteValue = GetDefaultWriteValue(variable.DataType);
                }
                else
                {
                    ConnectionStatus = $"{variable.Name} 写入失败";
                }
            }
            catch (Exception ex)
            {
                ConnectionStatus = $"{variable.Name} 写入异常: {ex.Message}";
                MessageBox.Show($"写入失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>批量写入当前列表中的 WriteValue。</summary>
        private async Task ExecuteWriteAllAsync()
        {
            if (!_plcService.IsConnected)
            {
                MessageBox.Show("PLC未连接", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            IsBusy = true;
            try
            {
                foreach (var variable in Variables)
                {
                    await _plcService.WriteVariableAsync(variable.Name, variable.WriteValue);
                }

                ConnectionStatus = "批量写入成功";
                Logs.LogInfo("[Plc] 批量写入成功");

                foreach (var variable in Variables)
                {
                    variable.WriteValue = GetDefaultWriteValue(variable.DataType);
                }
            }
            catch (Exception ex)
            {
                ConnectionStatus = $"批量写入异常: {ex.Message}";
                MessageBox.Show($"批量写入失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ExecuteRefreshAsync()
        {
            if (!_plcService.IsConnected) return;

            IsBusy = true;
            try
            {
                await _plcService.ReloadConfigurationAsync();
                ConnectionStatus = "刷新成功";
            }
            catch (Exception ex)
            {
                ConnectionStatus = $"刷新失败: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>根据数据类型获取默认写入值。</summary>
        private object GetDefaultWriteValue(string dataType)
        {
            switch (dataType.ToLower())
            {
                case "float":
                    return 0f;
                case "double":
                    return 0.0;
                case "ushort":
                    return (ushort)0;
                case "short":
                    return (short)0;
                case "int":
                    return 0;
                case "uint":
                    return 0U;
                case "bool":
                    return false;
                case "string":
                    return "";
                default:
                    return 0;
            }
        }

        private void OnConnectionStatusChanged(object sender, PlcConnectionStatusEventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                ConnectionStatus = e.Message;

                if (e.IsConnected && !_isInitialized)
                {
                    _isInitialized = true;
                    RefreshDisplayValues();
                }
            });
        }
    }

    /// <summary>PLC 变量列表行：显示值与待写入值。</summary>
    public class PlcVariableItem : ReactiveObject
    {
        [Reactive]
        public string Name { get; set; }

        [Reactive]
        public string DisplayName { get; set; }

        [Reactive]
        public string DataType { get; set; }

        [Reactive]
        public object Value { get; set; }

        [Reactive]
        public object WriteValue { get; set; }
    }
}
