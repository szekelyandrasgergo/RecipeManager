using RecipeManager.Core.Models;

namespace RecipeManager.Core.Services;

public interface IRecipeImportService
{
    Task<Recipe?> ImportFromUrlAsync(string url);
}