using Application.Share.Config;
using Application.Share.Login;
using Application.Share.Models;
using Core.Models;
using Hardware.ControlCard.Base;
using Prism.Events;
using Prism.Regions;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Application.Config.ViewModels
{
    public class ConfigViewModel:ReactiveObject
    {
        public ICommand LoadedCommand { get; }
        public ICommand NavigatonToViewCommand { get; }
        public ICommand SaveConfigCommand { get; }

        private IRegionManager RegionManager { get; }
        private ISystemConfigManager SystemConfigManager { get; }
        private IEventAggregator EventAggregator { get; }

        public IControlCard ControlCard { get; }

        [Reactive]
        public ISession Session { get; private set; }

        [Reactive]
        public int Role { get; set; }

        public ConfigViewModel(
            ISession session,
            IRegionManager regionManager,
            IEventAggregator eventAggregator,
             IControlCard controlCard,
            ISystemConfigManager systemConfigManager)
        {
            EventAggregator = eventAggregator;
            ControlCard = controlCard;
            Session = session;
            Role = Session.CurrentUser.Role;
            EventAggregator.GetEvent<LoginEvent>()
           .Subscribe(user => Role = user.Role);
            RegionManager = regionManager;
            SystemConfigManager = systemConfigManager;
            LoadedCommand = ReactiveCommand.Create(OnRegionManager);
            NavigatonToViewCommand = ReactiveCommand.Create<string>(OnNavigatonToViewCommand);
            SaveConfigCommand = ReactiveCommand.Create(OnSaveConfigCommand);
        }

        private void OnSaveConfigCommand()
        {
            SystemConfigManager.Save();

           var res = ControlCard.Setting();

            if (res)
            {
                MessageBox.Show("保存成功");
            }
            else
            {
                MessageBox.Show("参数设置失败");
            }

        }

        private void OnNavigatonToViewCommand(string view)
        {
            RegionManager.RequestNavigate(Names.ConfigRegion, view);
        }

        private bool loaded = false;
        private void OnRegionManager()
        {
            if (loaded) return;
            RegionManager.RequestNavigate(Names.ConfigRegion, Names.ConfigOperationView);
            loaded = true;
        }
    }
}
