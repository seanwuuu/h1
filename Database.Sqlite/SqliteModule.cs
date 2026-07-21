using Database.Base.Repositories;
using Prism.Ioc;
using Prism.Modularity;

namespace Database.Sqlite
{
    public class SqliteModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
            DefaultUserSeeder.EnsureDefaultUser();
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<IUserRepository, UserRepository>();
        }
    }
}
