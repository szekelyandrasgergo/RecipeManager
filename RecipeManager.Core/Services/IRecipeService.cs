using RecipeManager.Core.Models;

namespace RecipeManager.Core.Services;

public interface IRecipeService
{
    Task<List<Recipe>> GetAllRecipesAsync();
    Task<Recipe?> GetRecipeAsync(int id);
    Task<Recipe> CreateRecipeAsync(Recipe recipe);
    Task AddVersionAsync (int recipeId, RecipeVersion version);
    Task<bool> UpdateVersionAsync(int versionId, RecipeVersion updatedVersion);
    Task<RecipeVersion?> GetVersionAsync(int versionId);
    Task<bool> UpdateRecipeAsync(int id, Recipe recipe);
    Task<bool> DeleteVersionAsync(int versionId);
    Task<bool> DeleteRecipeAsync(int id);
    Task ResetVersionsWithNewAsync(int recipeId, RecipeVersion newVersion);
}