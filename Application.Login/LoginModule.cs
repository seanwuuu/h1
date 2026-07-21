using Application.Login.Services;
using Application.Login.Views;
using Application.Share.Login;
using Core.Models;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Login
{
    [Module(ModuleName = Names.LoginModule, OnDemand = false)]
    public class LoginModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
           
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterForNavigation<LoginView>();
            containerRegistry.RegisterSingleton<ISession,Session>();
        }
    }
}
