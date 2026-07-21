using Application.Share.Login;
using Database.Base.Models;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Login.Services
{
       class Session: ReactiveObject, ISession
    {
        [Reactive]
        public UserEntity CurrentUser { get; set; }
        public System.Windows.Window MainWindow => System.Windows.Application.Current.MainWindow;
    }
}
