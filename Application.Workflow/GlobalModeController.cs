using Application.Share.Run.GlobalMode;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using Stateless;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using System.Text;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public class GlobalModeController : ReactiveObject
    {
        private readonly StateMachine<GlobalMode, GlobalTrigger> _machine;

        [Reactive]
        public GlobalMode CurrentMode { get; private set; }

        [Reactive]
        public bool IsCyclic { get; set; } = true;

        public GlobalModeController()
        {
            CurrentMode = GlobalMode.Idle;
            _machine = new StateMachine<GlobalMode, GlobalTrigger>(GlobalMode.Idle);
            _machine.OnTransitioned(t => CurrentMode = t.Destination);

            _machine.Configure(GlobalMode.Idle)
                .Permit(GlobalTrigger.EnterManual, GlobalMode.Manual)
                .Permit(GlobalTrigger.EnterAuto, GlobalMode.Auto);

            _machine.Configure(GlobalMode.Manual)
                .Permit(GlobalTrigger.EnterIdle, GlobalMode.Idle);

            _machine.Configure(GlobalMode.Auto)
                .Permit(GlobalTrigger.EnterIdle, GlobalMode.Idle)
                .Permit(GlobalTrigger.EmergencyStop, GlobalMode.Idle);

            
        }

        public void Fire(GlobalTrigger trigger)
        {
            if (_machine.CanFire(trigger))
                _machine.Fire(trigger);
            else
                Logs.LogError($"Cannot fire {trigger} from {CurrentMode}");
        }
    }
}