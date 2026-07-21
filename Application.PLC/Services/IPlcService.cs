using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.PLC.Models;

namespace Application.PLC.Interfaces
{
    public interface IPlcService : IDisposable
    {

        object this[string key] { get; }

        // ========== 连接管理 ==========
        bool IsConnected { get; }
        event EventHandler<PlcConnectionStatusEventArgs> ConnectionStatusChanged;

        Task<bool> ConnectAsync(string serverUrl = null, string username = null, string password = null);
        Task DisconnectAsync();

        // ========== 配置管理 ==========
        /// <summary>
        /// 从 JSON 文件加载变量配置
        /// </summary>
        Task<bool> LoadConfigurationAsync(string configFilePath = null);

        /// <summary>
        /// 重新加载配置并刷新订阅
        /// </summary>
        Task<bool> ReloadConfigurationAsync();

        // ========== 变量值获取 ==========
        /// <summary>
        /// 获取所有变量值字典
        /// </summary>
        IReadOnlyDictionary<string, PlcVariableValue> GetAllVariables();

        /// <summary>
        /// 获取指定变量的值
        /// </summary>
        PlcVariableValue GetVariable(string variableName);

        /// <summary>
        /// 获取指定变量的值（泛型）
        /// </summary>
        T GetVariableValue<T>(string variableName);

        /// <summary>
        /// 写入变量值
        /// </summary>
        Task<bool> WriteVariableAsync(string variableName, object value);

        /// <summary>
        /// 检查变量是否存在
        /// </summary>
        bool HasVariable(string variableName);

        // ========== 原有读写方法（保留兼容性）==========
        Task<T> ReadNodeAsync<T>(string nodeId);
        Task<bool> WriteNodeAsync<T>(string nodeId, T value);

        Task<double> ReadDoubleAsync(string nodeId);
        Task<int> ReadIntAsync(string nodeId);
        Task<bool> ReadBoolAsync(string nodeId);
        Task<string> ReadStringAsync(string nodeId);

        Task<bool> WriteDoubleAsync(string nodeId, double value);
        Task<bool> WriteIntAsync(string nodeId, int value);
        Task<bool> WriteBoolAsync(string nodeId, bool value);
        Task<bool> WriteStringAsync(string nodeId, string value);

        // ========== 批量操作 ==========
        Task<Dictionary<string, object>> ReadNodesAsync(Dictionary<string, string> nodeIds);
        Task<bool> WriteNodesAsync(Dictionary<string, object> values);

        Task<List<T>> ReadNodesOfSameTypeAsync<T>(params string[] nodeIds);
        Task<bool> WriteNodesOfSameTypeAsync<T>(string[] nodeIds, T[] values);

        // ========== 其他 ==========
        Task<List<PlcNode>> BrowseNodesAsync(string nodeId = null);
        void ShowNodeBrowser(string serverUrl = null);

        // 在 IPlcService.cs 的订阅操作区域添加
        Task<bool> BatchSubscribeAsync(Dictionary<string, string> subscriptions, Action<string, object> callback, int samplingInterval = 100);
    }
}