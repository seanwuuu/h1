using Hardware.Cylinder;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Services;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    public class MachineHandlerViewModel : ReactiveObject
    {
        private readonly ICylinderManager _cylinderManager;

        public ObservableCollection<CylinderItem> CylinderItems => _cylinderManager.CylinderItems;

        [Reactive]
        public CylinderType SelectedCylinderType { get; set; } = CylinderType.OMMDoor;
        [Reactive] public string StatusMessage { get; set; } = "就绪";

        public Array CylinderTypes => Enum.GetValues(typeof(CylinderType));

        public ICommand ExtendCommand { get; }
        public ICommand RetractCommand { get; }
        public ICommand ResetCommand { get; }

        public MachineHandlerViewModel(ICylinderManager cylinderManager)
        {
            _cylinderManager = cylinderManager;

            ExtendCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                var cylinder = _cylinderManager.GetCylinder(SelectedCylinderType);
                if (cylinder == null)
                {
                    StatusMessage = $"未找到气缸: {SelectedCylinderType}";
                    return false;
                }
                StatusMessage = $"正在伸出: {cylinder.CylinderId}";
                var result = await cylinder.ExtendAsync();
                if (result)
                {
                    await Task.Delay(10);
                    StatusMessage = $"伸出完成: {cylinder.CylinderId}";
                }
                else
                {

                    StatusMessage = $"伸出失败: {cylinder.Status.StatusMessage}";
                }
                return result;
            });

            RetractCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                var cylinder = _cylinderManager.GetCylinder(SelectedCylinderType);
                if (cylinder == null)
                {
                    StatusMessage = $"未找到气缸: {SelectedCylinderType}";
                    return false;
                }
                StatusMessage = $"正在缩回: {cylinder.CylinderId}";
                var result = await cylinder.RetractAsync();
                if (result)
                {
                    await Task.Delay(10);
                    StatusMessage = $"缩回完成: {cylinder.CylinderId}";
                }
                else
                {

                    StatusMessage = $"缩回失败: {cylinder.Status.StatusMessage}";
                }
                return result;
            });

            ResetCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                var cylinder = _cylinderManager.GetCylinder(SelectedCylinderType);
                if (cylinder == null)
                {
                    StatusMessage = $"未找到气缸: {SelectedCylinderType}";
                    return false;
                }
                StatusMessage = $"正在复位: {cylinder.CylinderId}";
                var result = await cylinder.ResetAsync();
                if (result)
                {
                    await Task.Delay(1000);
                    StatusMessage = $"复位完成: {cylinder.CylinderId}";
                }
                else
                {

                    StatusMessage = $"复位失败: {cylinder.Status.StatusMessage}";
                }
                return result;
            });


        }
    }
}
