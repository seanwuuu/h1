using Application.Share.Config;
using Hardware.ControlCard.Base;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Config.ViewModels
{
    public class ConfigSoftwareViewModel : ReactiveObject
    {
        private readonly ISystemConfigManager _systemConfigManager;

        public ISystemConfigManager SystemConfigManager => _systemConfigManager;

        // 直接暴露轴参数集合
        public ObservableCollection<AxisParameter> AxisParameters =>
            _systemConfigManager.ControlCardConfig.ControlCardParameter.AxisParameters;

        // 轴类型列表（用于显示标题）
        public ObservableCollection<string> AxisTypes { get; } = new ObservableCollection<string>();

        public ConfigSoftwareViewModel(ISystemConfigManager systemConfigManager)
        {
            _systemConfigManager = systemConfigManager;

            foreach (var param in AxisParameters)
            {
                AxisTypes.Add(param.AxisType.ToString());
            }
        }
    }
}
