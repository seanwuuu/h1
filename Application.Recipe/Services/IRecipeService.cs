using Application.Recipe.Models;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Recipe.Services
{
    public interface IRecipeService
    {
       
        List<RecipeTreeNode> GetTreeData();

        Task LoadAsync();

        Task<Rec> CreateRecipeAsync(string groupName, string recipeName);
        Task<bool> DeleteRecipeAsync(string groupName, string recipeName);
        Task<Rec> GetRecipeAsync(string groupName, string recipeName);
        Task<bool> CopyRecipeAsync(string sourceGroup, string sourceRecipe, string targetGroup, string newRecipeName);
        Task<bool> MoveRecipeAsync(string recipeGroup, string recipeName, string targetGroup);

        Task<bool> CreateGroupAsync(string groupName);
        Task<bool> DeleteGroupAsync(string groupName);

        Task<bool> UpdateRecipeAsync(string groupName, string recipeName, Rec recipe);

        // ========== 新增：当前使用的配方参数 ==========
        //RecipeParameter UsingRecipeParameter { get; set; }


          Rec UsingRecipe { get; set; }

        // ========== 新增：Upload/Download 方法 ==========
        Task<bool> UploadToCurrentRecipeAsync(string groupName, string recipeName);
        Task<bool> DownloadFromCurrentRecipeAsync(string groupName, string recipeName);

        Task<bool> EnsureBaselineRecipeAsync();
    }
}
