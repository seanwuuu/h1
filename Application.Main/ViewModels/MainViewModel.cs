using Application.Recipe.Services;
using Application.Share.Login;
using Application.Share.Models;
using Core.Models;
using Prism.Events;
using Prism.Regions;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Main.ViewModels
{

    public class MainViewModel:ReactiveObject,IDisposable
    {
        private readonly IRecipeService _recipeService;

        [Reactive]
        public string UsingRecipeFullName { get; set; }

        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        public ICommand LoadedCommand { get; }

        public ICommand LogoutCommand { get; }

        public ICommand ShutdownCommand { get; }

        public ICommand ShowStatusDialogCommand { get; }

        public IRegionManager RegionManager { get; }

        private IEventAggregator EventAggregator { get; }

        private ISession Session { get; }

        [Reactive]
        public string RoleName { get; set; }

        [Reactive]
        public string CurrentDateTime { get; set; }

        private IDialogService DialogService { get; }

        [Reactive] public string DisplayedCompositeStep { get; set; }

        public MainViewModel(IRegionManager regionManager,
                             IEventAggregator eventAggregator,
                             IDialogService dialogService,
                             IRecipeService recipeService,
                             ISession session
                             )
        {

            RegionManager = regionManager;

            DialogService = dialogService;

            Session = session;

            EventAggregator = eventAggregator;

            _recipeService = recipeService;

            LoadedCommand = ReactiveCommand.Create<ContentControl>(OnLoadedCommand);

            LogoutCommand = ReactiveCommand.Create(OnLogoutCommand);

            ShutdownCommand = ReactiveCommand.Create(OnShutdownCommand);

            ShowStatusDialogCommand = ReactiveCommand.Create(OnShowStatusDialogCommand);

            UpdateDateTime();

            Observable.Interval(TimeSpan.FromSeconds(1))
                      .Subscribe(_ => UpdateDateTime())
                      .DisposeWith(_disposables);

            this.WhenAnyValue(x => x._recipeService.UsingRecipe.RecipeFullName)
                .Subscribe(fullName =>
                {
                    UsingRecipeFullName = fullName ?? "";
                })
                .DisposeWith(_disposables);

            EventAggregator.GetEvent<CompositeStepMessageChangedEvent>()
            .Subscribe(message =>
            {
                DisplayedCompositeStep = message;
            });
        }

        private void UpdateDateTime()
        {
            CurrentDateTime = DateTime.Now.ToString("yyyy-MM-dd tt hh:mm");
            
        }

        private void OnShowStatusDialogCommand()
        {
            DialogService.ShowDialog("StatusDialogView");
        }

        private void OnShutdownCommand()
        {
            DialogService.ShowDialog("ShutdownDialogView",null,result =>
            {
                

                var selectedAction = result.Parameters.GetValue<string>("SelectedAction");
                var moveAxis = result.Parameters.GetValue<bool>("MoveAxisToOrigin");

                switch (selectedAction)
                {
                    case "ExitProgram":
                        // 执行退出程序逻辑
                        ExecuteExitProgram(moveAxis);        
                        break;

                    case "LogOff":
                        // 执行注销逻辑
                        ExecuteLogOff(moveAxis);
                        break;
                }
            });
        
        }

        private void ExecuteLogOff(bool moveAxis)
        {
            if (moveAxis)
            {
                // 移动轴到原点
                // MoveAxisToOrigin();
            }
            OnLogoutCommand();


        }

        private void ExecuteExitProgram(bool moveAxis)
        {
            if (moveAxis)
            {
                // 移动轴到原点
               // MoveAxisToOrigin();
            }
            System.Windows.Application.Current.Shutdown();
   
        }


        private void OnLogoutCommand()
        {
            EventAggregator.GetEvent<LogoutEvent>().Publish();
        }

        private void OnLoadedCommand(ContentControl contentControl)
        {
            //if (contentControl.Content == null)
            //{
            RegionManager.RequestNavigate(Names.MainRegion, Names.RunView);
            RegionManager.RequestNavigate("BottomMenuRegion", "MainBottomMenuView");

            var mainWindow = Session.MainWindow;
           
            switch(Session.CurrentUser.Role)
            {
                case 1: RoleName = "Operator"; break;
                case 2: RoleName = "Administrator"; break;
                case 3: RoleName = "Manufacturer"; break;
                default: RoleName = "Operator"; break;
            }
            mainWindow.Width = 1800;
            mainWindow.Height = 1000;
            Rect workArea = SystemParameters.WorkArea;
            mainWindow.Left = (workArea.Width - mainWindow.Width) / 2 + workArea.Left;
            mainWindow.Top = (workArea.Height - mainWindow.Height) / 2 + workArea.Top;
            mainWindow.WindowState = WindowState.Maximized;

        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
