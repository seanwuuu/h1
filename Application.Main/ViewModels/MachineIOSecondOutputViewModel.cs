using Application.Share.Models;
using Hardware.ControlCard.Base;
using Logger;
using Prism.Events;
using ReactiveUI;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    /// <summary>MachineIO 第二页输出：单点 DO 点位，以及三路一键建/破真空。</summary>
    public class MachineIOSecondOutputViewModel : ReactiveObject
    {
        private readonly IEventAggregator _eventAggregator;

        public IControlCard ControlCard { get; }

        public ICommand SetSingleOutputOnCommand { get; }

        public ICommand SetSingleOutputOffCommand { get; }

        /// <summary>一键建真空（On）：CommandParameter 为通道号 1~3。</summary>
        public ICommand VacuumChannelOnCommand { get; }

        /// <summary>一键破真空（Off）：CommandParameter 为通道号 1~3。</summary>
        public ICommand VacuumChannelOffCommand { get; }

        public MachineIOSecondOutputViewModel(IControlCard controlCard, IEventAggregator eventAggregator)
        {
            ControlCard = controlCard;
            _eventAggregator = eventAggregator;

            SetSingleOutputOnCommand = ReactiveCommand.Create<string>(OnSetSingleOutputOnCommand);
            SetSingleOutputOffCommand = ReactiveCommand.Create<string>(OnSetSingleOutputOffCommand);
            VacuumChannelOnCommand = ReactiveCommand.Create<string>(OnVacuumChannelOn);
            VacuumChannelOffCommand = ReactiveCommand.Create<string>(OnVacuumChannelOff);
        }

        private void OnSetSingleOutputOnCommand(string bitno)
        {
            if (!ushort.TryParse(bitno, out ushort bitNo))
            {
                Logs.LogError($"无效的输出位号: {bitno}");
                return;
            }

            bool success = ControlCard.SetSingleOutput(bitNo, 0);
            if (success)
                Logs.LogInfo($"成功设置输出位 {bitNo} 为 ON");
            else
                Logs.LogError($"设置输出位 {bitNo} 为 ON 失败");
        }

        private void OnSetSingleOutputOffCommand(string bitno)
        {
            if (!ushort.TryParse(bitno, out ushort bitNo))
            {
                Logs.LogError($"无效的输出位号: {bitno}");
                return;
            }

            bool success = ControlCard.SetSingleOutput(bitNo, 1);
            if (success)
                Logs.LogInfo($"成功设置输出位 {bitNo} 为 Off");
            else
                Logs.LogError($"设置输出位 {bitNo} 为 Off 失败");
        }

        /// <summary>MachineIO On：发布建真空请求（完整阀序）。</summary>
        private void OnVacuumChannelOn(string channelText)
        {
            if (!TryParseVacuumChannel(channelText, out int channel))
                return;

            Logs.LogInfo($"[MachineIO] 一键建真空{channel}（On）");
            _eventAggregator.GetEvent<VacuumStartRequestEvent>().Publish(channel);
        }

        /// <summary>MachineIO Off：发布破真空请求（完整阀序）。</summary>
        private void OnVacuumChannelOff(string channelText)
        {
            if (!TryParseVacuumChannel(channelText, out int channel))
                return;

            Logs.LogInfo($"[MachineIO] 一键破真空{channel}（Off）");
            _eventAggregator.GetEvent<VacuumBreakRequestEvent>().Publish(channel);
        }

        private static bool TryParseVacuumChannel(string channelText, out int channel)
        {
            if (!int.TryParse(channelText, out channel) || channel < 1 || channel > 3)
            {
                Logs.LogError($"[MachineIO] 无效真空通道: {channelText}");
                channel = 0;
                return false;
            }
            return true;
        }
    }
}
