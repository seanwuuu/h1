using Application.Run.SelfGrind.Models;
using Core.Helpers;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Services
{
    public class SelfGrindConfigService : ISelfGrindConfigService
    {
        private const string SafetyEndBufferJsonKey = "safetyEndBuffer";

        private static readonly string ConfigDirectory =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SelfGrind");

        private static readonly string ConfigFilePath =
            Path.Combine(ConfigDirectory, "SelfGrindConfig.json");

        private static readonly string LegacyConfigFilePath =
            Path.Combine(ConfigDirectory, "SelfGrindRecipe.json");

        public static string ResolvedConfigFilePath => ConfigFilePath;

        public Task<SelfGrindConfig> LoadAsync()
        {
            if (!Directory.Exists(ConfigDirectory))
            {
                Directory.CreateDirectory(ConfigDirectory);
            }

            Logger.Logs.LogInfo(
                $"[SelfGrind] Load config BaseDirectory={AppDomain.CurrentDomain.BaseDirectory} path={ConfigFilePath}");

            SelfGrindConfig config = null;
            string loadedFrom = null;

            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    loadedFrom = ConfigFilePath;
                    config = JsonHelper.Load<SelfGrindConfig>(ConfigFilePath);
                }
                else if (File.Exists(LegacyConfigFilePath))
                {
                    loadedFrom = LegacyConfigFilePath;
                    config = JsonHelper.Load<SelfGrindConfig>(LegacyConfigFilePath);
                }
                else
                {
                    Logger.Logs.LogInfo(
                        $"[SelfGrind] Config file not found, using defaults. Expected: {ConfigFilePath}");
                }
            }
            catch (Exception ex)
            {
                Logger.Logs.LogError(
                    $"[SelfGrind] Failed to load config from {loadedFrom ?? ConfigFilePath}: {ex.Message}");
                config = null;
            }

            if (config == null)
            {
                config = new SelfGrindConfig();
            }
            else
            {
                Logger.Logs.LogInfo(
                    $"[SelfGrind] Config loaded from {loadedFrom} (WheelRpm={config.WheelRpm}, GrindSpeed={config.GrindSpeed})");

                if (loadedFrom != null && !JsonFileContainsKey(loadedFrom, SafetyEndBufferJsonKey))
                {
                    ApplyLegacyMotionDefaults(config);
                    TryPersistMigratedConfig(config, loadedFrom);
                }
            }

            return Task.FromResult(config);
        }

        public Task SaveAsync(SelfGrindConfig config)
        {
            if (!Directory.Exists(ConfigDirectory))
            {
                Directory.CreateDirectory(ConfigDirectory);
            }

            JsonHelper.Write(config ?? new SelfGrindConfig(), ConfigFilePath, true);
            return Task.CompletedTask;
        }

        private static void ApplyLegacyMotionDefaults(SelfGrindConfig config)
        {
            config.SafetyEndBuffer = 20;
            config.RapidApproachOffset = 1000;
            config.SafetyGapSpeed = 10;
            Logger.Logs.LogInfo(
                "[SelfGrind] Legacy config missing safetyEndBuffer; applied motion defaults " +
                "(SafetyEndBuffer=20, RapidApproachOffset=1000, SafetyGapSpeed=10).");
        }

        private static void TryPersistMigratedConfig(SelfGrindConfig config, string loadedFrom)
        {
            try
            {
                JsonHelper.Write(config, ConfigFilePath, true);
                Logger.Logs.LogInfo(
                    $"[SelfGrind] Migrated legacy motion fields saved to {ConfigFilePath} (loaded from {loadedFrom}).");
            }
            catch (Exception ex)
            {
                Logger.Logs.LogError(
                    $"[SelfGrind] Failed to save migrated config to {ConfigFilePath}: {ex.Message}");
            }
        }

        private static bool JsonFileContainsKey(string filePath, string key)
        {
            if (!File.Exists(filePath))
            {
                return false;
            }

            try
            {
                var json = JObject.Parse(File.ReadAllText(filePath));
                return json.Property(key, StringComparison.OrdinalIgnoreCase) != null;
            }
            catch (Exception ex)
            {
                Logger.Logs.LogError(
                    $"[SelfGrind] Failed to inspect JSON keys in {filePath}: {ex.Message}");
                return false;
            }
        }
    }
}