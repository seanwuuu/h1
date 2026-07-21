using Application.Run.SelfGrind.Models;
using Core.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Services
{
    public class SelfGrindMessagesService : ISelfGrindMessagesService
    {
        private static readonly string MessagesDirectory =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SelfGrind");

        private static readonly string MessagesFilePath =
            Path.Combine(MessagesDirectory, "SelfGrindMessages.json");

        public Task<SelfGrindMessages> LoadAsync()
        {
            if (!Directory.Exists(MessagesDirectory))
            {
                Directory.CreateDirectory(MessagesDirectory);
            }

            if (!File.Exists(MessagesFilePath))
            {
                var defaults = new SelfGrindMessages();
                JsonHelper.Write(defaults, MessagesFilePath, true);
                return Task.FromResult(defaults);
            }

            var messages = JsonHelper.Load<SelfGrindMessages>(MessagesFilePath) ?? new SelfGrindMessages();
            if (string.IsNullOrWhiteSpace(messages.ProcessCompleteText))
            {
                messages.ProcessCompleteText = new SelfGrindMessages().ProcessCompleteText;
                JsonHelper.Write(messages, MessagesFilePath, true);
            }

            return Task.FromResult(messages);
        }
    }
}
