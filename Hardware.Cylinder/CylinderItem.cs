using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Models;
using Hardware.Cylinder.Services;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Hardware.Cylinder
{
    public class CylinderItem : ReactiveObject
    {
        private readonly ICylinderService _cylinderService;

        public string CylinderId => _cylinderService.CylinderId;
        public CylinderType CylinderType => _cylinderService.CylinderType;
        public bool HasSensor => _cylinderService.SensorType == SensorType.DualSensor;

        [Reactive] public CylinderStatus Status { get; set; }

        public ICommand ExtendCommand { get; }
        public ICommand RetractCommand { get; }
        public ICommand ResetCommand { get; }

        public CylinderItem(ICylinderService cylinderService)
        {
            _cylinderService = cylinderService;

            Status = _cylinderService.Status;

            // 监听 Service 状态变化
            _cylinderService.WhenAnyValue(x => x.Status)
                .Subscribe(s => Status = s);

            ExtendCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                return await _cylinderService.ExtendAsync();
            });

            RetractCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                return await _cylinderService.RetractAsync();
            });

            if (HasSensor)
            {
                ResetCommand = ReactiveCommand.CreateFromTask(async () =>
                {
                    return await _cylinderService.ResetAsync();
                });
            }
        }
    }
}
