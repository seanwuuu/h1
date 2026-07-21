using Application.Share.Init;
using Application.Share.Login;
using Application.Share.Models;
using Application.Share.Run;
using Core.Models;
using Database.Base.Models;
using Hardware.ControlCard.Base;
using Logger;
using Prism.Events;
using Prism.Regions;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
    public class RunViewModel:ReactiveObject
    {

      

        public ICommand SelectCameraCommand { get; }
        public ICommand CanSelectRectCommand { get; }


        public IRegionManager RegionManager { get; }
        public ICommand NavigationgToVewCommand { get; }

        private IEventAggregator EventAggregator { get; }

        private ISession Session { get; }

        [Reactive]
        public int Role {  get; set; }

        [Reactive]
        public bool CanSelect { get; set; }

        public RunViewModel(
                              IControlCard controlCard,
                               IEventAggregator eventAggregator,
                               ISession session,
                            IRegionManager regionManager)
        {


            RegionManager = regionManager;

            EventAggregator = eventAggregator;

            Session = session;

            Role = Session.CurrentUser.Role;

            EventAggregator.GetEvent<LoginEvent>()
           .Subscribe(user => Role = user.Role);
    

            NavigationgToVewCommand = ReactiveCommand.Create<string>(OnNavigationgToVewCommand);

        }

        private void OnNavigationgToVewCommand(string view)
        {
            if (view == "MachineMotionView")
            {
                RegionManager.RequestNavigate("BottomMenuRegion", "MachineBottomMenuView");
            }
            RegionManager.RequestNavigate(Names.MainRegion, view);
           
        }

       





    }

}
