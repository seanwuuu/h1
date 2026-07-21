using Hardware.ControlCard.Base;
using Hardware.Handwheel.Services;
using Prism.Regions;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Text;
using System.Threading.Tasks;

namespace Application.Config.ViewModels
{
    internal class ConfigMPGViewModel : ReactiveObject, INavigationAware, IDisposable
    {
        private readonly IHandwheelService _handwheelService;
        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        public IControlCard ControlCard { get; }

        public IHandwheelService HandwheelService => _handwheelService;

        [Reactive]
        public string EnableStatus { get; set; } = "未启用";

        [Reactive]
        public string RunStatus { get; set; } = "未运行";

        [Reactive]
        public string AxisDisplay { get; set; } = "无";

        [Reactive]
        public string MultiplierDisplay { get; set; } = "1";

        public ConfigMPGViewModel(IHandwheelService handwheelService, IControlCard controlCard)
        {
            _handwheelService = handwheelService;

            ControlCard = controlCard;

            this.WhenAnyValue(x => x.HandwheelService.IsEnabled)
                .Subscribe(isEnabled => EnableStatus = isEnabled ? "已启用" : "已禁用")
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.HandwheelService.IsRunning)
                .Subscribe(isRunning => RunStatus = isRunning ? "运行中" : "停止")
                .DisposeWith(_disposables);

       
            this.WhenAnyValue(x => x.HandwheelService.SelectedAxis)
                .Subscribe(axis =>
                {
                    string display;
                    switch (axis)
                    {
                        case 0: display = "X轴"; break;
                        case 1: display = "4轴"; break;
                        case 3: display = "Y轴"; break;
                        case 5: display = "Z轴"; break;
                        default: display = "无"; break;
                    }
                    AxisDisplay = display;
                })
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.HandwheelService.Multiplier)
                .Subscribe(mult => MultiplierDisplay = mult > 0 ? $"×{mult}" : "无")
                .DisposeWith(_disposables);
        }

        public void OnNavigatedTo(NavigationContext navigationContext)
        {
            _handwheelService.Enable();
        }

        public void OnNavigatedFrom(NavigationContext navigationContext)
        {
            _handwheelService.Disable();
        }

        public bool IsNavigationTarget(NavigationContext navigationContext) => false;

        public void Dispose()
        {
            _disposables.Dispose();
        }

        public void OnViewVisible()
        {
            _handwheelService.Enable();
        }

        public void OnViewHidden()
        {
            _handwheelService.Disable();
        }
    }
}
