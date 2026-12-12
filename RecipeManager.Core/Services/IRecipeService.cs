using RecipeManager.Core.Models;

namespace RecipeManager.Core.Services;

public interface IRecipeService
{
    Task<List<Recipe>> GetAllRecipesAsync();
    Task<Recipe?> GetRecipeAsync(int id);
    Task<Recipe> CreateRecipeAsync(Recipe recipe);
    Task AddVersionAsync (int recipeId, RecipeVersion version);
    Task<bool> UpdateRecipeAsync(int id, Recipe recipe);
    Task<bool> DeleteRecipeAsync(int id);
}