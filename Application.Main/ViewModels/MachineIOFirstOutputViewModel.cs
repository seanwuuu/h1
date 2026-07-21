using Core.Models;
using Hardware.ControlCard.Base;
using Logger;
using Prism.Regions;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    internal class MachineIOFirstOutputViewModel
    {
        public ICommand SetSingleOutputOnCommand { get; }

        public ICommand SetSingleOutputOffCommand { get; }

        public IControlCard ControlCard { get; }

        public MachineIOFirstOutputViewModel(IControlCard controlCard)
        {
            ControlCard = controlCard;

            SetSingleOutputOnCommand = ReactiveCommand.Create<string>(OnSetSingleOutputOnCommand);

            SetSingleOutputOffCommand = ReactiveCommand.Create<string>(OnSetSingleOutputOffCommand);
        }

        private void OnSetSingleOutputOnCommand(string bitno)
        {

            if (!ushort.TryParse(bitno, out ushort bitNo))
            {
                Logs.LogError($"无效的输出位号: {bitno}");
                return;
            }

            ushort actualBitNo = (ushort)(bitNo);

            bool success = ControlCard.SetSingleOutput(actualBitNo, 0); // 1 表示 ON
            if (success)
            {
                
                Logs.LogInfo($"成功设置输出位 {bitNo} 为 ON");
            }
            else
            {
                Logs.LogError($"设置输出位 {bitNo} 为 ON 失败");
            }

        }

        private void OnSetSingleOutputOffCommand(string bitno)
        {

            if (!ushort.TryParse(bitno, out ushort bitNo))
            {
                Logs.LogError($"无效的输出位号: {bitno}");
                return;
            }

            ushort actualBitNo = (ushort)(bitNo); //

            bool success = ControlCard.SetSingleOutput(actualBitNo, 1); // 1 表示 ON
            if (success)
            {

                Logs.LogInfo($"成功设置输出位 {bitNo} 为 Off");
            }
            else
            {
                Logs.LogError($"设置输出位 {bitNo} 为 Off 失败");
            }

        }

      
    }
}
