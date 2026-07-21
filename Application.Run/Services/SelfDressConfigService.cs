using Application.Share.Params;
using Core.Helpers;
using Logger;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace Application.Run.Services
{
    public class SelfDressConfigService : ISelfDressConfigService
    {
        private static readonly string ConfigDirectory =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SelfDress");

        private static readonly string ConfigFilePath =
            Path.Combine(ConfigDirectory, "SelfDressConfig.json");

       

        public static string ResolvedConfigFilePath => ConfigFilePath;

        public Task<DressCompositeStepParameters> LoadAsync()
        {
            if (!Directory.Exists(ConfigDirectory))
            {
                Directory.CreateDirectory(ConfigDirectory);
            }

            Logs.LogInfo(
                $"[SelfDress] Load config BaseDirectory={AppDomain.CurrentDomain.BaseDirectory} path={ConfigFilePath}");

            DressCompositeStepParameters config = null;
            string loadedFrom = null;

            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    loadedFrom = ConfigFilePath;
                    config = JsonHelper.Load<DressCompositeStepParameters>(ConfigFilePath);
                }
               
                else
                {
                    Logs.LogError(
                        $"[SelfDress] Config file not found, using defaults. Expected: {ConfigFilePath}");
                }
            }
            catch (Exception ex)
            {
                Logs.LogError(
                    $"[SelfDress] Failed to load config from {loadedFrom ?? ConfigFilePath}: {ex.Message}");
                config = null;
            }
            if (config == null)
            {
                string errorMsg = "加载修刀配置文件失败，请检查文件是否存在或格式是否正确。";
                throw new InvalidOperationException(errorMsg);
            }
            else
            {
                Logs.LogInfo(
                    $"[SelfDress] Config loaded from {loadedFrom} (WheelSpeed={config.WheelSpeed}, DressSpeed={config.DressSpeed})");
            }

            return Task.FromResult(config);
        }

        public Task SaveAsync(DressCompositeStepParameters config)
        {
        
            if (config == null)
            {
                string errorMsg = "保存修刀配置失败：配置对象为空，无法保存。";
                Logs.LogError($"[SelfDress] {errorMsg}");
                throw new ArgumentNullException(nameof(config), errorMsg);
            }

           
            if (!Directory.Exists(ConfigDirectory))
            {
                Directory.CreateDirectory(ConfigDirectory);
            }

         
            JsonHelper.Write(config, ConfigFilePath, true);
            return Task.CompletedTask;
        }
    }
}
