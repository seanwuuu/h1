using Application.Share.Login;
using Application.Share.Models;
using Database.Base.Models;
using Database.Base.Repositories;
using Logger;
using Prism.Events;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Application.Login.ViewModels
{
    public class LoginViewModel : ReactiveObject
    {
#if DEBUG
        private readonly StringBuilder _password = new StringBuilder(LoginDefaults.DefaultPassword);
        [Reactive]
        public string PasswordDisplay { get; set; } = "******";
#else
        private readonly StringBuilder _password = new StringBuilder();
        [Reactive]
        public string PasswordDisplay { get; set; } = "";
#endif

        public ICommand NumberCommand { get; }
        public ICommand BackCommand { get; }
        public ICommand EscCommand { get; }
        public ICommand LockCommand { get; }

        [Reactive]
        public UserEntity User { get; set; } = new UserEntity();

        public ICommand LoginCommand { get; }

        private IUserRepository UserRepository;
        private IEventAggregator EventAggregator;
        private ISession Session { get; }

        public LoginViewModel(
            IUserRepository userRepository,
            ISession session,
            IEventAggregator eventAggregator)
        {
            UserRepository = userRepository;
            EventAggregator = eventAggregator;
            Session = session;

#if DEBUG
            User.UserName = LoginDefaults.DefaultUserName;
#endif

            LoginCommand = ReactiveCommand.CreateFromTask(OnLoginCommand);
            NumberCommand = ReactiveCommand.Create<string>(OnNumberCommand);
            BackCommand = ReactiveCommand.Create(OnBackCommand);
            EscCommand = ReactiveCommand.Create(OnEscCommand);
            LockCommand = ReactiveCommand.Create(OnLockCommand);
        }

        private void OnLockCommand()
        {
            System.Windows.Application.Current.Shutdown();
        }

        private void OnEscCommand()
        {
            _password.Clear();
            PasswordDisplay = "";
        }

        private void OnBackCommand()
        {
            if (_password.Length > 0)
            {
                _password.Remove(_password.Length - 1, 1);
                PasswordDisplay = new string('*', _password.Length);
            }
        }

        private void OnNumberCommand(string number)
        {
            _password.Append(number);
            PasswordDisplay = new string('*', _password.Length);
        }

        private Task OnLoginCommand()
        {
            var password = _password.ToString();
            return Task.Run(() =>
            {
                try
                {
                    var user = UserRepository.Select(password);
                    if (user != null)
                    {
                        Session.CurrentUser = user;
                        _password.Clear();
                        PasswordDisplay = "";
                        Logs.LogInfo($"登录成功: {user.UserName}");
                        EventAggregator.GetEvent<LoginEvent>().Publish(user);
                        return;
                    }

                    var userCount = UserRepository.GetAll()?.Count ?? 0;
                    Logs.LogWarning($"登录失败: 密码不匹配 (用户数={userCount})");
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        MessageBox.Show("密码错误", "登录", MessageBoxButton.OK, MessageBoxImage.Warning));
                }
                catch (Exception ex)
                {
                    Logs.LogError(ex);
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        MessageBox.Show("登录失败，请查看日志", "登录", MessageBoxButton.OK, MessageBoxImage.Error));
                }
            });
        }
    }
}
