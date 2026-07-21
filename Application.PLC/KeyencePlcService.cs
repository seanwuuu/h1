using Application.PLC.Interfaces;
using Application.PLC.Models;
using Logger;
using Newtonsoft.Json;
using Opc.Ua;
using Opc.Ua.Client;
using OpcUaHelper;
using ReactiveUI;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;

namespace Application.PLC.Services
{
    /// <summary>Keyence OPC UA 客户端：加载 plc_variables.json、连接/订阅缓存、按名读写。</summary>
    public class KeyencePlcService : ReactiveObject, IPlcService
    {
        private OpcUaClient _opcUaClient;
        private bool _isConnected;

        // 变量配置和值存储
        private PlcVariableConfig _currentConfig;
        private readonly ConcurrentDictionary<string, PlcVariableDefinition> _variableDefinitions = new ConcurrentDictionary<string, PlcVariableDefinition>();
        private readonly ConcurrentDictionary<string, PlcVariableValue> _variableValues = new ConcurrentDictionary<string, PlcVariableValue>();

        // 索引器值存储字典
        private readonly ConcurrentDictionary<string, object> _values = new ConcurrentDictionary<string, object>();

        // 订阅管理
        private readonly ConcurrentDictionary<string, string> _activeSubscriptions = new ConcurrentDictionary<string, string>();
        private string _currentSubscriptionKey = "PlcVariablesSubscription";

        // 配置文件路径
        private const string DefaultConfigPath = "Config/plc_variables.json";

        public bool IsConnected
        {
            get => _isConnected;
            private set => this.RaiseAndSetIfChanged(ref _isConnected, value);
        }

        public event EventHandler<PlcConnectionStatusEventArgs> ConnectionStatusChanged;


        public event EventHandler<PlcVariableValueChangedEventArgs> VariableValueChanged;

  
        public event EventHandler ConfigurationLoaded;

        private const string DefaultServerUrl = "opc.tcp://192.168.0.10:4840";

        public KeyencePlcService()
        {
            _opcUaClient = new OpcUaClient();
        }

        // ========== 索引器实现 ==========

        public object this[string key]
        {
            get => _values.TryGetValue(key, out var value) ? value : null;
            set
            {
                if (_values.TryGetValue(key, out var currentValue) && Equals(currentValue, value))
                    return;

                _values[key] = value;
                this.RaisePropertyChanged(Binding.IndexerName);
                this.RaisePropertyChanged($"Item[{key}]");
            }
        }

        // ========== 配置管理 ==========

        public async Task<bool> LoadConfigurationAsync(string configFilePath = null)
        {
            var path = configFilePath ?? DefaultConfigPath;

            try
            {
               
                if (!File.Exists(path))
                {
                    Logs.LogError($"配置文件不存在: {path}");
                    OnConnectionStatusChanged(false, $"配置文件不存在: {path}");
                    return false;
                }

                var json = await Task.Run(() => File.ReadAllText(path));
                _currentConfig = JsonConvert.DeserializeObject<PlcVariableConfig>(json);

                if (_currentConfig == null)
                {
                    Logs.LogError("配置文件解析失败");
                    OnConnectionStatusChanged(false, "配置文件解析失败");
                    return false;
                }

                _variableDefinitions.Clear();
                _variableValues.Clear();
                _values.Clear();

                var enabledCount = 0;
                var disabledCount = 0;
                foreach (var variable in _currentConfig.Variables)
                {
                    if (!variable.Enabled)
                    {
                        disabledCount++;
                        continue;
                    }

                    enabledCount++;
                    _variableDefinitions[variable.Name] = variable;
                    _variableValues[variable.Name] = new PlcVariableValue
                    {
                        Name = variable.Name,
                        DataType = variable.DataType,
                        IsValid = false,
                        LastUpdateTime = DateTime.Now
                    };
                    _values[variable.Name] = null;
                }

                if (IsConnected)
                {
                    await RefreshSubscriptionsAsync();
                }

                // 配置加载完成后触发事件
                ConfigurationLoaded?.Invoke(this, EventArgs.Empty);
                Logs.LogInfo(
                    $"[Plc] 配置加载完成 path={path} Enabled={enabledCount} Disabled占位={disabledCount} SamplingInterval={_currentConfig.SamplingInterval}ms");

                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"加载配置失败: {ex.Message}");
                OnConnectionStatusChanged(false, $"加载配置失败: {ex.Message}");
                return false;
            }
        }

 
        public async Task<bool> ReloadConfigurationAsync()
        {
            return await LoadConfigurationAsync();
        }

        // ========== 订阅管理 ==========

        private async Task RefreshSubscriptionsAsync()
        {
            if (!IsConnected || _opcUaClient == null)
                return;

            try
            {
                if (_activeSubscriptions.ContainsKey(_currentSubscriptionKey))
                {
                    _opcUaClient.RemoveSubscription(_currentSubscriptionKey);
                    _activeSubscriptions.TryRemove(_currentSubscriptionKey, out _);
                }

                var subscriptions = new Dictionary<string, string>();
                foreach (var variable in _variableDefinitions.Values)
                {
                    subscriptions[variable.Name] = variable.NodeId;
                }

                if (subscriptions.Count == 0)
                    return;

                var nodeIds = subscriptions.Values.ToArray();
                var variableList = subscriptions.ToArray();

                _opcUaClient.AddSubscription(_currentSubscriptionKey, nodeIds, (key, item, args) =>
                {
                    var notification = args.NotificationValue as MonitoredItemNotification;
                    if (notification != null && notification.Value != null)
                    {
                        var nodeIdStr = item.StartNodeId.ToString();
                        foreach (var variable in variableList)
                        {
                            if (variable.Value == nodeIdStr)
                            {
                                UpdateVariableValue(variable.Key, notification.Value.WrappedValue.Value);
                                break;
                            }
                        }
                    }
                });

                _activeSubscriptions[_currentSubscriptionKey] = "batch";
                // OpcUaHelper.AddSubscription 当前重载无采样间隔参数，配置值仅记录不接线
                Logs.LogInfo(
                    $"[Plc] 订阅已建立 nodes={nodeIds.Length} SamplingInterval配置={_currentConfig?.SamplingInterval ?? 0}ms（未接线，使用库默认）");
                await ReadAllVariableValuesAsync();
            }
            catch (Exception ex)
            {
                // 订阅失败不拆除 TCP 连接标志，避免占位/坏点拖垮整页
                Logs.LogError($"[Plc] 订阅刷新失败（保持已连接）: {ex.Message}");
            }
        }

        private void UpdateVariableValue(string variableName, object rawValue)
        {
            if (!_variableValues.TryGetValue(variableName, out var variableValue))
                return;

            if (!_variableDefinitions.TryGetValue(variableName, out var definition))
                return;

            try
            {
                object convertedValue = ConvertByDataType(rawValue, definition.DataType);

                variableValue.Value = convertedValue;
                variableValue.IsValid = true;
                variableValue.LastUpdateTime = DateTime.Now;
                variableValue.ErrorMessage = null;

                this[variableName] = convertedValue;

                VariableValueChanged?.Invoke(this, new PlcVariableValueChangedEventArgs
                {
                    VariableName = variableName,
                    Value = convertedValue,
                    DataType = definition.DataType,
                    Timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                Logs.LogError($"更新变量值失败 [{variableName}]: {ex.Message}");
                variableValue.IsValid = false;
                variableValue.ErrorMessage = ex.Message;
            }
        }

        private object ConvertByDataType(object rawValue, string dataType)
        {
            switch (dataType.ToLower())
            {
                case "bool":
                    if (rawValue is bool b) return b;
                    if (rawValue is byte by) return by != 0;
                    return Convert.ToBoolean(rawValue);

                case "byte":
                    return Convert.ToByte(rawValue);

                case "short":
                    return Convert.ToInt16(rawValue);

                case "ushort":
                    return Convert.ToUInt16(rawValue);

                case "int":
                    return Convert.ToInt32(rawValue);

                case "uint":
                    return Convert.ToUInt32(rawValue);

                case "float":
                    if (rawValue is float f) return f;
                    if (rawValue is double d) return (float)d;
                    return Convert.ToSingle(rawValue);

                case "double":
                    return Convert.ToDouble(rawValue);

                case "string":
                    return rawValue?.ToString() ?? "";

                default:
                    return rawValue;
            }
        }

        private async Task ReadAllVariableValuesAsync()
        {
            if (!IsConnected || _variableDefinitions.Count == 0)
                return;

            try
            {
                var nodeIds = new Dictionary<string, string>();
                foreach (var variable in _variableDefinitions.Values)
                {
                    nodeIds[variable.Name] = variable.NodeId;
                }

                var results = await ReadNodesAsync(nodeIds);

                foreach (var result in results)
                {
                    if (_variableDefinitions.TryGetValue(result.Key, out var definition))
                    {
                        var convertedValue = ConvertByDataType(result.Value, definition.DataType);

                        if (_variableValues.TryGetValue(result.Key, out var variableValue))
                        {
                            variableValue.Value = convertedValue;
                            variableValue.IsValid = true;
                            variableValue.LastUpdateTime = DateTime.Now;
                        }

                        this[result.Key] = convertedValue;
                    }
                }
            }
            catch (Exception ex)
            {
                // 批量初读失败常见于个别 NodeId 无效；不断开连接，便于 Test* 仍可写
                Logs.LogError($"[Plc] 初始读取失败（保持已连接）: {ex.Message}");
            }
        }

        // ========== 变量值获取 ==========

        public IReadOnlyDictionary<string, PlcVariableValue> GetAllVariables()
        {
            return _variableValues;
        }

        public PlcVariableValue GetVariable(string variableName)
        {
            _variableValues.TryGetValue(variableName, out var value);
            return value;
        }

        public T GetVariableValue<T>(string variableName)
        {
            if (_variableValues.TryGetValue(variableName, out var variableValue) && variableValue.IsValid)
            {
                return variableValue.GetValue<T>();
            }
            return default;
        }

        public async Task<bool> WriteVariableAsync(string variableName, object value)
        {
            if (!_variableDefinitions.TryGetValue(variableName, out var definition))
            {
                Logs.LogError($"变量不存在: {variableName}");
                throw new ArgumentException($"变量不存在: {variableName}");
            }

            if (!IsConnected)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            try
            {
                var convertedValue = ConvertByDataType(value, definition.DataType);
                var success = await WriteNodeAsync(definition.NodeId, convertedValue);

                if (success)
                {
                    await Task.Delay(100);
                    var readValue = await ReadNodeAsync<object>(definition.NodeId);
                    UpdateVariableValue(variableName, readValue);
                }

                return success;
            }
            catch (Exception ex)
            {
                Logs.LogError($"写入变量失败 [{variableName}]: {ex.Message}");
                throw new Exception($"写入变量失败 [{variableName}]: {ex.Message}", ex);
            }
        }

        public bool HasVariable(string variableName)
        {
            return _variableDefinitions.ContainsKey(variableName);
        }

        // ========== 连接管理 ==========

        public async Task<bool> ConnectAsync(string serverUrl = null, string username = null, string password = null)
        {
            try
            {
                var endpointUrl = !string.IsNullOrEmpty(serverUrl) ? serverUrl
                    : (_currentConfig?.ServerUrl ?? DefaultServerUrl);

                var useUsername = !string.IsNullOrEmpty(username) ? username
                    : (_currentConfig?.Username);
                var usePassword = !string.IsNullOrEmpty(password) ? password
                    : (_currentConfig?.Password);

                if (!string.IsNullOrEmpty(useUsername) && !string.IsNullOrEmpty(usePassword))
                {
                    _opcUaClient.UserIdentity = new UserIdentity(useUsername, usePassword);
                }
                else
                {
                    _opcUaClient.UserIdentity = new UserIdentity(new AnonymousIdentityToken());
                }

                await _opcUaClient.ConnectServer(endpointUrl);

                IsConnected = true;
                Logs.LogInfo($"[Plc] 连接成功: {endpointUrl}");
                OnConnectionStatusChanged(true, $"连接成功: {endpointUrl}");

                if (_currentConfig != null && _variableDefinitions.Count > 0)
                {
                    await RefreshSubscriptionsAsync();
                }

                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"[Plc] 连接失败: {ex.Message}");
                OnConnectionStatusChanged(false, $"连接失败: {ex.Message}");
                return false;
            }
        }

        public async Task DisconnectAsync()
        {
            try
            {
                foreach (var key in _activeSubscriptions.Keys)
                {
                    _opcUaClient.RemoveSubscription(key);
                }
                _activeSubscriptions.Clear();

                _opcUaClient.Disconnect();
                IsConnected = false;
                OnConnectionStatusChanged(false, "已断开连接");
            }
            catch (Exception ex)
            {
                Logs.LogError($"断开连接失败: {ex.Message}");
                OnConnectionStatusChanged(false, $"断开连接失败: {ex.Message}");
            }

            await Task.CompletedTask;
        }

        private void OnConnectionStatusChanged(bool isConnected, string message)
        {
            IsConnected = isConnected;
            ConnectionStatusChanged?.Invoke(this, new PlcConnectionStatusEventArgs(isConnected, message));
        }

        // ========== 原有读写方法 ==========

        public async Task<T> ReadNodeAsync<T>(string nodeId)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            try
            {
                object value = await _opcUaClient.ReadNodeAsync<object>(nodeId);
                return SafeConvert<T>(value);
            }
            catch (Exception ex)
            {
                Logs.LogError($"读取节点失败 [{nodeId}]: {ex.Message}");
                throw new Exception($"读取节点失败 [{nodeId}]: {ex.Message}", ex);
            }
        }

        private T SafeConvert<T>(object value)
        {
            if (value == null)
                return default;

            Type targetType = typeof(T);
            Type sourceType = value.GetType();

            if (targetType == sourceType)
                return (T)value;

            if (targetType == typeof(double)) return (T)(object)Convert.ToDouble(value);
            if (targetType == typeof(float)) return (T)(object)Convert.ToSingle(value);
            if (targetType == typeof(int)) return (T)(object)Convert.ToInt32(value);
            if (targetType == typeof(ushort)) return (T)(object)Convert.ToUInt16(value);
            if (targetType == typeof(short)) return (T)(object)Convert.ToInt16(value);
            if (targetType == typeof(uint)) return (T)(object)Convert.ToUInt32(value);
            if (targetType == typeof(string)) return (T)(object)value.ToString();

            return (T)Convert.ChangeType(value, targetType);
        }

        public async Task<bool> WriteNodeAsync<T>(string nodeId, T value)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            try
            {
                await Task.Run(() => _opcUaClient.WriteNode(nodeId, value));
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"写入节点失败 [{nodeId}]: {ex.Message}");
                throw new Exception($"写入节点失败 [{nodeId}]: {ex.Message}", ex);
            }
        }

        public async Task<double> ReadDoubleAsync(string nodeId) => await ReadNodeAsync<double>(nodeId);
        public async Task<int> ReadIntAsync(string nodeId) => await ReadNodeAsync<int>(nodeId);
        public async Task<bool> ReadBoolAsync(string nodeId) => await ReadNodeAsync<bool>(nodeId);
        public async Task<string> ReadStringAsync(string nodeId) => await ReadNodeAsync<string>(nodeId);

        public async Task<bool> WriteDoubleAsync(string nodeId, double value) => await WriteNodeAsync(nodeId, value);
        public async Task<bool> WriteIntAsync(string nodeId, int value) => await WriteNodeAsync(nodeId, value);
        public async Task<bool> WriteBoolAsync(string nodeId, bool value) => await WriteNodeAsync(nodeId, value);
        public async Task<bool> WriteStringAsync(string nodeId, string value) => await WriteNodeAsync(nodeId, value);

        public async Task<Dictionary<string, object>> ReadNodesAsync(Dictionary<string, string> nodeIds)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            var results = new Dictionary<string, object>();

            try
            {
                var nodeIdList = nodeIds.Values.Select(v => new NodeId(v)).ToList();
                var dataValues = await Task.Run(() => _opcUaClient.ReadNodes(nodeIdList.ToArray()));

                int index = 0;
                foreach (var kv in nodeIds)
                {
                    if (index < dataValues.Count && dataValues[index] != null)
                    {
                        results[kv.Key] = dataValues[index].Value;
                    }
                    index++;
                }

                return results;
            }
            catch (Exception ex)
            {
                Logs.LogError($"批量读取失败: {ex.Message}");
                throw new Exception($"批量读取失败: {ex.Message}", ex);
            }
        }

        public async Task<bool> WriteNodesAsync(Dictionary<string, object> values)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            try
            {
                var nodeIds = values.Keys.ToArray();
                var writeValues = values.Values.ToArray();
                return await Task.Run(() => _opcUaClient.WriteNodes(nodeIds, writeValues));
            }
            catch (Exception ex)
            {
                Logs.LogError($"批量写入失败: {ex.Message}");
                throw new Exception($"批量写入失败: {ex.Message}", ex);
            }
        }

        public async Task<List<T>> ReadNodesOfSameTypeAsync<T>(params string[] nodeIds)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            try
            {
                return await Task.Run(() => _opcUaClient.ReadNodes<T>(nodeIds));
            }
            catch (Exception ex)
            {
                Logs.LogError($"批量读取失败: {ex.Message}");
                throw new Exception($"批量读取失败: {ex.Message}", ex);
            }
        }

        public async Task<bool> WriteNodesOfSameTypeAsync<T>(string[] nodeIds, T[] values)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                throw new InvalidOperationException("PLC未连接");
            }

            if (nodeIds.Length != values.Length)
            {
                Logs.LogError("节点ID数组和值数组长度必须一致");
                throw new ArgumentException("节点ID数组和值数组长度必须一致");
            }

            try
            {
                object[] objectValues = values.Cast<object>().ToArray();
                return await Task.Run(() => _opcUaClient.WriteNodes(nodeIds, objectValues));
            }
            catch (Exception ex)
            {
                Logs.LogError($"批量写入失败: {ex.Message}");
                throw new Exception($"批量写入失败: {ex.Message}", ex);
            }
        }

        public async Task<List<PlcNode>> BrowseNodesAsync(string nodeId = null)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                return new List<PlcNode>();
            }

            var nodes = new List<PlcNode>();

            try
            {
                var rootId = string.IsNullOrEmpty(nodeId) ? "Root" : nodeId;
                var references = await Task.Run(() => _opcUaClient.BrowseNodeReference(rootId));

                if (references != null)
                {
                    foreach (var reference in references)
                    {
                        nodes.Add(new PlcNode
                        {
                            NodeId = reference.NodeId?.ToString() ?? "",
                            DisplayName = reference.DisplayName?.ToString() ?? "",
                            BrowseName = reference.BrowseName?.ToString() ?? "",
                            IsWritable = true
                        });
                    }
                }

                return nodes;
            }
            catch (Exception ex)
            {
                Logs.LogError($"浏览节点失败: {ex.Message}");
                return nodes;
            }
        }

        public void ShowNodeBrowser(string serverUrl = null)
        {
            var endpointUrl = string.IsNullOrEmpty(serverUrl) ? DefaultServerUrl : serverUrl;
            var browser = new OpcUaHelper.Forms.FormBrowseServer(endpointUrl);
            browser.ShowDialog();
        }

        // ========== 订阅操作 ==========

        public async Task<bool> SubscribeAsync(string key, string nodeId, Action<object> callback, int samplingInterval = 100)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                return false;
            }

            try
            {
                if (_activeSubscriptions.ContainsKey(key))
                {
                    _opcUaClient.RemoveSubscription(key);
                }

                await Task.Run(() =>
                {
                    _opcUaClient.AddSubscription(key, nodeId, (k, item, args) =>
                    {
                        var notification = args.NotificationValue as MonitoredItemNotification;
                        if (notification != null)
                        {
                            callback?.Invoke(notification.Value.WrappedValue.Value);
                        }
                    });
                });

                _activeSubscriptions[key] = nodeId;
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"订阅节点失败 [{nodeId}]: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> BatchSubscribeAsync(Dictionary<string, string> subscriptions, Action<string, object> callback, int samplingInterval = 100)
        {
            if (!IsConnected || _opcUaClient == null)
            {
                Logs.LogError("PLC未连接");
                return false;
            }

            try
            {
                var key = "BatchSubscription_" + Guid.NewGuid().ToString("N");
                var nodeIds = subscriptions.Values.ToArray();
                var nodeList = subscriptions.ToArray();

                await Task.Run(() =>
                {
                    _opcUaClient.AddSubscription(key, nodeIds, (k, item, args) =>
                    {
                        var notification = args.NotificationValue as MonitoredItemNotification;
                        if (notification != null)
                        {
                            var nodeIdStr = item.StartNodeId.ToString();
                            foreach (var sub in nodeList)
                            {
                                if (sub.Value == nodeIdStr)
                                {
                                    callback?.Invoke(sub.Key, notification.Value.WrappedValue.Value);
                                    break;
                                }
                            }
                        }
                    });
                });

                foreach (var kv in subscriptions)
                {
                    _activeSubscriptions[kv.Key] = kv.Value;
                }

                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"批量订阅失败: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> UnsubscribeAsync(string key)
        {
            try
            {
                if (_activeSubscriptions.ContainsKey(key))
                {
                    await Task.Run(() => _opcUaClient.RemoveSubscription(key));
                    _activeSubscriptions.TryRemove(key, out _);
                }
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"取消订阅失败: {ex.Message}");
                return false;
            }
        }

        public void Dispose()
        {
            try
            {
                DisconnectAsync().Wait(5000);
                _opcUaClient?.Disconnect();
                _opcUaClient = null;
            }
            catch (Exception ex)
            {
                Logs.LogError($"Dispose 异常: {ex.Message}");
            }
        }
    }


    public class PlcVariableValueChangedEventArgs : EventArgs
    {
        public string VariableName { get; set; }
        public object Value { get; set; }
        public string DataType { get; set; }
        public DateTime Timestamp { get; set; }
    }
}