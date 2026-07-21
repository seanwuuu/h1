using Database.Base.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace Application.Share.Login
{
    public interface ISession
    {
        UserEntity CurrentUser { get; set; }
        Window MainWindow { get; }
    }
}
