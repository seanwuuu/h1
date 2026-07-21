using Application.Recipe.Models;
using Application.Recipe.Services;
using Core.Config;
using Core.Enum;
using Core.Helpers;
using Logger;
using Newtonsoft.Json.Linq;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Recipe
{
    public class RecipeService : ReactiveObject, IRecipeService
    {
        public const string BaselineGroup = "Default";
        public const string BaselineRecipeName = "OperationBaseline";

        private static readonly string _recipesRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Recipes");

        [Reactive]
        public Rec UsingRecipe { get; set; } = new Rec { Parameters = new RecipeParameter() };

        public RecipeService()
        {
            if (!Directory.Exists(_recipesRoot))
            {
                Directory.CreateDirectory(_recipesRoot);
            }
        }

        public List<RecipeTreeNode> GetTreeData()
        {
            var groups = new List<RecipeTreeNode>();
            var directories = Directory.GetDirectories(_recipesRoot);

            foreach (var dirPath in directories)
            {
                var groupName = Path.GetFileName(dirPath);
                var groupNode = new RecipeTreeNode
                {
                    Name = groupName,
                    Icon = "Folder",
                    IsExpanded = true,
                    NodeType = "Group",
                    FullPath = dirPath,
                    GroupName = groupName
                };

                var recipeFiles = Directory.GetFiles(dirPath, "*.json");
                foreach (var filePath in recipeFiles)
                {
                    var recipeName = Path.GetFileNameWithoutExtension(filePath);
                    groupNode.Children.Add(new RecipeTreeNode
                    {
                        Name = recipeName,
                        Icon = "FileDocument",
                        IsExpanded = true,
                        NodeType = "Recipe",
                        FullPath = filePath,
                        GroupName = groupName,
                        RecipeName = recipeName
                    });
                }

                groups.Add(groupNode);
            }

            return groups;
        }

        public async Task LoadAsync()
        {
            await Task.Run(() => { });
        }

        public async Task<Rec> CreateRecipeAsync(string groupName, string recipeName)
        {
            return await Task.Run(() =>
            {
                var groupPath = Path.Combine(_recipesRoot, groupName);
                if (!Directory.Exists(groupPath))
                {
                    Directory.CreateDirectory(groupPath);
                }

                var filePath = Path.Combine(groupPath, $"{recipeName}.json");
                if (File.Exists(filePath)) return null;

                var recipe = new Rec
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = recipeName,
                    CreateTime = DateTime.Now,
                    ModifyTime = DateTime.Now,
                    Parameters = new RecipeParameter { OriginThick = 0, TotalGrindAmount = 0, TapeThick = 0 }
                };

                JsonHelper.Write(recipe, filePath, true);
                return recipe;
            });
        }

        public async Task<bool> DeleteRecipeAsync(string groupName, string recipeName)
        {
            return await Task.Run(() =>
            {
                var filePath = Path.Combine(_recipesRoot, groupName, $"{recipeName}.json");
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    return true;
                }
                return false;
            });
        }

        /// <summary>按组名/配方名从 Recipes 目录读取 JSON；失败返回 null 并打诊断日志。</summary>
        public async Task<Rec> GetRecipeAsync(string groupName, string recipeName)
        {
            return await Task.Run(() =>
            {
                var filePath = Path.Combine(_recipesRoot, groupName, $"{recipeName}.json");
                Logs.LogInfo($"[Recipe] GetRecipe 路径={filePath}, Root={_recipesRoot}, 文件存在={File.Exists(filePath)}");
                if (!File.Exists(filePath))
                {
                    Logs.LogWarning($"[Recipe] GetRecipe 文件不存在: {groupName}/{recipeName}");
                    return null;
                }

                try
                {
                    var recipe = JsonHelper.Load<Rec>(filePath);
                    if (recipe == null)
                    {
                        Logs.LogWarning($"[Recipe] GetRecipe 反序列化为 null: {filePath}");
                        return null;
                    }

                    MigrateLegacyFinalThick(recipe, filePath);

                    var totalGrind = recipe.Parameters?.TotalGrindAmount;
                    Logs.LogInfo($"[Recipe] GetRecipe 成功: Name={recipe.Name}, FullName={recipe.RecipeFullName}, ParametersNull={recipe.Parameters == null}, TotalGrindAmount={totalGrind}");
                    return recipe;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"[Recipe] GetRecipe 读文件/反序列化异常: {filePath}, {ex}");
                    return null;
                }
            });
        }

        public async Task<bool> CopyRecipeAsync(string sourceGroup, string sourceRecipe, string targetGroup, string newRecipeName)
        {
            return await Task.Run(() =>
            {
                var sourcePath = Path.Combine(_recipesRoot, sourceGroup, $"{sourceRecipe}.json");
                var targetDir = Path.Combine(_recipesRoot, targetGroup);
                var targetPath = Path.Combine(targetDir, $"{newRecipeName}.json");

                if (!File.Exists(sourcePath)) return false;
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                if (File.Exists(targetPath)) return false;

                var recipe = JsonHelper.Load<Rec>(sourcePath);
                MigrateLegacyFinalThick(recipe, sourcePath);
                recipe.Id = Guid.NewGuid().ToString();
                recipe.Name = newRecipeName;
                recipe.CreateTime = DateTime.Now;
                recipe.ModifyTime = DateTime.Now;
                if (recipe.Parameters != null)
                    recipe.Parameters.WheelWearAccumulated = 0;

                JsonHelper.Write(recipe, targetPath, true);
                return true;
            });
        }

        public async Task<bool> MoveRecipeAsync(string recipeGroup, string recipeName, string targetGroup)
        {
            return await Task.Run(() =>
            {
                var sourcePath = Path.Combine(_recipesRoot, recipeGroup, $"{recipeName}.json");
                var targetDir = Path.Combine(_recipesRoot, targetGroup);
                var targetPath = Path.Combine(targetDir, $"{recipeName}.json");

                if (!File.Exists(sourcePath)) return false;
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                if (File.Exists(targetPath)) return false;

                File.Move(sourcePath, targetPath);
                return true;
            });
        }

        public async Task<bool> CreateGroupAsync(string groupName)
        {
            return await Task.Run(() =>
            {
                var groupPath = Path.Combine(_recipesRoot, groupName);
                if (Directory.Exists(groupPath)) return false;

                Directory.CreateDirectory(groupPath);
                return true;
            });
        }

        public async Task<bool> DeleteGroupAsync(string groupName)
        {
            return await Task.Run(() =>
            {
                var groupPath = Path.Combine(_recipesRoot, groupName);
                if (Directory.Exists(groupPath))
                {
                    Directory.Delete(groupPath, true);
                    return true;
                }
                return false;
            });
        }

        public async Task<bool> UpdateRecipeAsync(string groupName, string recipeName, Rec recipe)
        {
            return await Task.Run(() =>
            {
                var filePath = Path.Combine(_recipesRoot, groupName, $"{recipeName}.json");
                if (!File.Exists(filePath)) return false;

                recipe.ModifyTime = DateTime.Now;
                recipe.RecipeFullName = $"{groupName}/{recipeName}";
                JsonHelper.Write(recipe, filePath, true);
                return true;
            });
        }

        // ========== Upload - 将当前配方参数保存到选中的配方 ==========
        public async Task<bool> UploadToCurrentRecipeAsync(string groupName, string recipeName)
        {
            return await Task.Run(async () =>
            {
                var recipe = await GetRecipeAsync(groupName, recipeName);
                if (recipe == null) return false;

                recipe.Parameters.UpdateFrom(UsingRecipe.Parameters);
                // 可选：复制名称、描述等
                recipe.Name = UsingRecipe.Name;
                recipe.Description = UsingRecipe.Description;
                recipe.ModifyTime = DateTime.Now;

                return await UpdateRecipeAsync(groupName, recipeName, recipe);
            });
        }

        // ========== Download - 将选中配方的参数加载到 UsingRecipeParameter ==========
        public async Task<bool> DownloadFromCurrentRecipeAsync(string groupName, string recipeName)
        {
            return await Task.Run(async () =>
            {
                var recipe = await GetRecipeAsync(groupName, recipeName);
                if (recipe == null) return false;
                // 创建新的 Rec 对象，深拷贝所有属性
                var parameters = new RecipeParameter(recipe.Parameters);
                NormalizeWheelWearLimits(parameters);
                UsingRecipe = new Rec
                {
                    Id = recipe.Id,
                    Name = recipe.Name,
                    Description = recipe.Description,
                    CreateTime = recipe.CreateTime,
                    ModifyTime = recipe.ModifyTime,
                    RecipeFullName = $"{groupName}/{recipeName}",
                    Parameters = parameters
                };
                return true;
            });
        }

        public async Task<bool> EnsureBaselineRecipeAsync()
        {
            var groupPath = Path.Combine(_recipesRoot, BaselineGroup);
            if (!Directory.Exists(groupPath))
                Directory.CreateDirectory(groupPath);

            var filePath = Path.Combine(groupPath, $"{BaselineRecipeName}.json");
            if (!File.Exists(filePath))
            {
                var recipe = CreateBaselineRecipe();
                JsonHelper.Write(recipe, filePath, true);
            }

            if (UsingRecipe?.Parameters == null || UsingRecipe.Parameters.TotalGrindAmount <= 0)
                return await DownloadFromCurrentRecipeAsync(BaselineGroup, BaselineRecipeName);

            return true;
        }

        private static Rec CreateBaselineRecipe()
        {
            return new Rec
            {
                Id = Guid.NewGuid().ToString(),
                Name = BaselineRecipeName,
                Description = "Operation主流程基线配方",
                CreateTime = DateTime.Now,
                ModifyTime = DateTime.Now,
                RecipeFullName = $"{BaselineGroup}/{BaselineRecipeName}",
                Parameters = new RecipeParameter
                {
                    OriginThick = 900,
                    TotalGrindAmount = 300,
                    TapeThick = 100,
                    NumberOfProduct = 1,
                    HandlerLoadingPositionDeg = 24.68,
                    HandlerUnloadingPositionDeg = 24.68,
                    RapidMovePos = 50000,
                    RapidMoveSpeed = 1000,
                    FirstWheelSpeed = 3000,
                    SecondWheelSpeed = 3000,
                    ThirdWheelSpeed = 3000,
                    FirstTableSpeed = 30,
                    SecondTableSpeed = 30,
                    ThirdTableSpeed = 30,
                    FirstFeedSpeed = 5,
                    SecondFeedSpeed = 3,
                    ThirdFeedSpeed = 2,
                    FirstWorkWear = 200,
                    SecondWorkWear = 100,
                    ThirdWorkWear = 10,
                    FirstSafetyGap = 50,
                    SecondSafetyGap = 30,
                    ThirdSafetyGap = 20,
                    FirstSafetyGapSpeed = 1,
                    SecondSafetyGapSpeed = 1,
                    ThirdSafetyGapSpeed = 1,
                    FirstSparkOut = 20,
                    SecondSparkOut = 20,
                    ThirdSparkOut = 20,
                    EscapeCutDis = 5,
                    EscapeCutSpeed = 1,
                    RapidSafetyGap = 200,
                    AutoDressWheelSpeed = 3000,
                    AutoDressDressSpeed = 30,
                    AutoDressDressWear = 50,
                    AutoDressSafetyGap = 20,
                    AutoDress2ndFeedSpeed = 1,
                    AutoDress1stGrindUse = false,
                    AutoDress2ndGrindUse = false,
                    AutoDress3rdGrindUse = false,
                    DressTouchPositionPersist = 0,
                    WheelWearAccumulated = 0,
                    WheelWearMaxLimit = 300,
                    Wear2MaxLimit = 10,
                    Wear3MaxLimit = 10,
                    Wear4MaxLimit = 10,
                    GrindRetryMax = 1
                }
            };
        }

        /// <summary>旧配方 FinalThick 内存迁移为 TotalGrindAmount（不写盘）。</summary>
        private static void MigrateLegacyFinalThick(Rec recipe, string filePath)
        {
            if (recipe?.Parameters == null || recipe.Parameters.TotalGrindAmount > 0)
                return;

            try
            {
                var json = JObject.Parse(File.ReadAllText(filePath));
                var legacyFinalThick = json["Parameters"]?["FinalThick"]?.Value<double>() ?? 0;
                if (legacyFinalThick <= 0)
                    return;

                var originThick = recipe.Parameters.OriginThick;
                if (originThick > legacyFinalThick)
                {
                    recipe.Parameters.TotalGrindAmount = originThick - legacyFinalThick;
                    Logs.LogInfo(
                        $"[Recipe] 迁移 FinalThick→TotalGrindAmount: Origin={originThick:F1} Final={legacyFinalThick:F1} → Total={recipe.Parameters.TotalGrindAmount:F1} ({filePath})");
                }
                else
                {
                    Logs.LogWarning(
                        $"[Recipe] 无法自动迁移 FinalThick→TotalGrindAmount：OriginThick={originThick:F1} FinalThick={legacyFinalThick:F1}，请手工填写 TotalGrindAmount ({filePath})");
                }
            }
            catch (Exception ex)
            {
                Logs.LogWarning($"[Recipe] FinalThick 迁移读 JSON 失败: {filePath}, {ex.Message}");
            }
        }

        /// <summary>砂轮/及格上限规范化：累计 Max≤0→300；Wear*Max&lt;0→10（0=关闭保留）；GrindRetryMax&lt;0→0。</summary>
        public static void NormalizeWheelWearLimits(RecipeParameter parameters)
        {
            if (parameters == null)
                return;
            if (parameters.WheelWearMaxLimit <= 0)
                parameters.WheelWearMaxLimit = 300;
            if (parameters.Wear2MaxLimit < 0)
                parameters.Wear2MaxLimit = 10;
            if (parameters.Wear3MaxLimit < 0)
                parameters.Wear3MaxLimit = 10;
            if (parameters.Wear4MaxLimit < 0)
                parameters.Wear4MaxLimit = 10;
            if (parameters.GrindRetryMax < 0)
                parameters.GrindRetryMax = 0;
        }
    }

}
