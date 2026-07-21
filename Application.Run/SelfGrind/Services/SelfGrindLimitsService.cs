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
    public class SelfGrindLimitsService : ISelfGrindLimitsService
    {
        private static readonly string LimitsDirectory =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SelfGrind");

        private static readonly string LimitsFilePath =
            Path.Combine(LimitsDirectory, "SelfGrindLimits.json");

        public Task<SelfGrindLimits> LoadAsync()
        {
            if (!Directory.Exists(LimitsDirectory))
            {
                Directory.CreateDirectory(LimitsDirectory);
            }

            if (!File.Exists(LimitsFilePath))
            {
                var defaults = new SelfGrindLimits();
                JsonHelper.Write(defaults, LimitsFilePath, true);
                return Task.FromResult(defaults);
            }

            var limits = JsonHelper.Load<SelfGrindLimits>(LimitsFilePath);
            return Task.FromResult(limits ?? new SelfGrindLimits());
        }
    }
}
