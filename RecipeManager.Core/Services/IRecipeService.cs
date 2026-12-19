using RecipeManager.Core.Models;

namespace RecipeManager.Core.Services;

public interface IRecipeService
{
    Task<List<Recipe>> GetAllRecipesAsync(string userId);
    Task<Recipe?> GetRecipeAsync(int id, string userId);
    Task<Recipe> CreateRecipeAsync(Recipe recipe, string userId);
    Task AddVersionAsync(int recipeId, RecipeVersion newVersion, string userId);
    Task<bool> UpdateVersionAsync(int versionId, RecipeVersion updatedVersion, string userId);
    Task<RecipeVersion?> GetVersionAsync(int versionId, string userId);
    Task<bool> DeleteVersionAsync(int versionId, string userId);
    Task<bool> UpdateRecipeAsync(int id, Recipe recipe, string userId);
    Task<bool> DeleteRecipeAsync(int id, string userId);
    Task ResetVersionsWithNewAsync(int recipeId, RecipeVersion newVersion, string userId);
}