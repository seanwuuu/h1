using Application.Main.ViewModels;
using Application.Main.Views;
using Core.Models;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Main
{
    [Module(ModuleName = Names.MainModule,OnDemand = true)]
    [ModuleDependency(Names.RunModule)]
 
    public class MainModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
           
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterForNavigation<MainView>();
            containerRegistry.RegisterDialog<ShutdownDialogView, ShutdownDialogViewModel>();
            containerRegistry.RegisterDialog<StatusDialogView, StatusDialogViewModel>();
            containerRegistry.RegisterForNavigation<MotionPageView, MotionPageViewModel>();
            containerRegistry.RegisterForNavigation<MachinePageView, MachinePageViewModel>();
            containerRegistry.RegisterForNavigation<SystemPageView, SystemPageViewModel>();
            containerRegistry.RegisterForNavigation<ErrorPageView, ErrorPageViewModel>();
            containerRegistry.RegisterForNavigation<MainBottomMenuView>();
            containerRegistry.RegisterForNavigation<MachineBottomMenuView>();
            containerRegistry.RegisterForNavigation<MachineMotionView>();
            containerRegistry.RegisterForNavigation<MachineIOView>();
            containerRegistry.RegisterForNavigation<MachineDeviceView>();
            containerRegistry.RegisterForNavigation<MachineCommView>();
            containerRegistry.RegisterForNavigation<MachineHandlerView>();
            containerRegistry.RegisterForNavigation<MachineConfigView>();
            containerRegistry.RegisterForNavigation<MachineMotionAxisView>();
            containerRegistry.RegisterForNavigation<MachineMotionParameterView>();
            containerRegistry.RegisterForNavigation<MachineMotionSpeedView>();
            containerRegistry.RegisterForNavigation<MachineMotionLimitView>();
            containerRegistry.RegisterForNavigation<MachineMotionHardwareView>();
            containerRegistry.RegisterForNavigation<MachineMotionMPGView>();
            containerRegistry.RegisterForNavigation<MachineMotionScaleView>();
            containerRegistry.RegisterForNavigation<MachineIOFirstInputView>();
            containerRegistry.RegisterForNavigation<MachineIOSecondInputView>();
            containerRegistry.RegisterForNavigation<MachineIOThirdInputView>();
            containerRegistry.RegisterForNavigation<MachineIOPlcInputView>();
            containerRegistry.RegisterForNavigation<MachineIOFirstOutputView>();
            containerRegistry.RegisterForNavigation<MachineIOSecondOutputView>();
            containerRegistry.RegisterForNavigation<MachineIOPlcOutputView>();

            containerRegistry.RegisterForNavigation<MachineDeviceProbeView>();
            containerRegistry.RegisterForNavigation<MachineDeviceAnalogView>();

            containerRegistry.RegisterForNavigation<MachineCommServoView>();
            containerRegistry.RegisterForNavigation<MachineCommInventerView>();
            containerRegistry.RegisterForNavigation<MachineCommBarcodeView>();

            containerRegistry.RegisterForNavigation<MachineConfigOption1View>();
            containerRegistry.RegisterForNavigation<MachineConfigOption2View>();
            containerRegistry.RegisterForNavigation<MachineConfigOption3View>();

         
        }
    }
}
