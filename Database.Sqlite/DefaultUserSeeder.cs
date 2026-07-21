using Database.Base.Models;
using Application.Share.Login;
using Logger;
using System;
using System.Linq;

namespace Database.Sqlite
{
    /// <summary>首次启动时确保 SQLite 中存在可登录的默认用户。</summary>
    internal static class DefaultUserSeeder
    {
        internal const string DefaultUserName = LoginDefaults.DefaultUserName;
        internal const string DefaultPassword = LoginDefaults.DefaultPassword;

        /// <summary>与 MainViewModel / Config 菜单一致：Role&gt;2 才显示系统设置；3 = Manufacturer 最高权限。</summary>
        internal const int HighestRole = 3;

        /// <summary>
        /// 确保默认用户存在且为最高权限；缺少 SQLite.Interop.dll 时抛出带修复指引的异常。
        /// </summary>
        internal static void EnsureDefaultUser()
        {
            try
            {
                using (var context = new SqliteDbContext())
                {
                    context.Database.Initialize(false);

                    // ToList 后再查，避免 EF 表达式树触及 EntityBase/ReactiveObject
                    var user = context.Users.ToList().Find(u => u.UserName == DefaultUserName);
                    if (user == null)
                    {
                        context.Users.Add(new UserEntity
                        {
                            UserName = DefaultUserName,
                            Password = DefaultPassword,
                            Role = HighestRole
                        });
                        context.SaveChanges();
                        Logs.LogInfo($"已创建默认用户 {DefaultUserName}（Role={HighestRole}），默认密码 {DefaultPassword}");
                        return;
                    }

                    if (user.Role != HighestRole)
                    {
                        user.Role = HighestRole;
                        context.SaveChanges();
                        Logs.LogInfo($"已将默认用户 {DefaultUserName} 权限提升为 Role={HighestRole}");
                    }
                }
            }
            catch (DllNotFoundException ex) when (ex.Message.IndexOf("SQLite.Interop", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new InvalidOperationException(
                    "缺少 SQLite.Interop.dll（x64）。请先执行 nuget restore Shell.sln，再在 Visual Studio 中重新生成 Shell 项目。",
                    ex);
            }
        }
    }
}
