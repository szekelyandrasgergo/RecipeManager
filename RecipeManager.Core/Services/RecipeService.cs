using Microsoft.EntityFrameworkCore;
using RecipeManager.Core.Models;
using RecipeManager.Data;

namespace RecipeManager.Core.Services;

public class RecipeService : IRecipeService
{
    public readonly AppDbContext _context;
    
    public RecipeService(AppDbContext context)
    {
        _context = context;
    }
    
    public async Task<List<Recipe>> GetAllRecipesAsync()
    {
        return await  _context.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .ToListAsync();
            
    }

    public async Task<Recipe?> GetRecipeAsync(int id)
    {
        return await _context.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<Recipe> CreateRecipeAsync(Recipe recipe)
    {
        var firstVersion = recipe.Versions.FirstOrDefault();
        if (firstVersion != null)
        {
            firstVersion.VersionNumber = 1;
        }
        
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        return recipe;
    }

    public async Task AddVersionAsync(int recipeId, RecipeVersion newVersion)
    {
        var recipe = _context.Recipes
            .Include(r => r.Versions)
            .FirstOrDefault(r => r.Id == recipeId);

        if (recipe == null) return;

        var maxVersionNumber = recipe.Versions.Any()
            ? recipe.Versions.Max(v => v.VersionNumber)
            : 0;

        newVersion.VersionNumber = maxVersionNumber + 1;
        newVersion.RecipeId =  recipeId;
        
        _context.RecipeVersions.Add(newVersion);
        await _context.SaveChangesAsync();
        
        
    }
    
    public async Task<bool> UpdateVersionAsync(int versionId, RecipeVersion updatedVersion)
    {
        var existingVersion = await _context.RecipeVersions
            .Include(v => v.Ingredients)
            .FirstOrDefaultAsync(v => v.Id == versionId);

        if (existingVersion == null) return false;

        existingVersion.Instructions = updatedVersion.Instructions;
        existingVersion.PrepTimeMinutes = updatedVersion.PrepTimeMinutes;
        existingVersion.CookTimeMinutes = updatedVersion.CookTimeMinutes;

        _context.Ingredients.RemoveRange(existingVersion.Ingredients);
        existingVersion.Ingredients = updatedVersion.Ingredients
            .Select(i => new Ingredient
            {
                Name = i.Name,
                Quantity = i.Quantity
            })
            .ToList();

        await _context.SaveChangesAsync();
        return true;
    }
    
    public async Task<RecipeVersion?> GetVersionAsync(int versionId)
    {
        return await _context.RecipeVersions
            .Include(v => v.Ingredients)
            .FirstOrDefaultAsync(v => v.Id == versionId);
    }

    public async Task<bool> UpdateRecipeAsync(int id, Recipe updatedRecipe)
    {
        var existingRecipe =  await _context.Recipes.FindAsync(id);
        if (existingRecipe == null) return false;
        
        existingRecipe.Name =  updatedRecipe.Name;
        existingRecipe.SourceUrl = updatedRecipe.SourceUrl;
        
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteRecipeAsync(int id)
    {
        var recipe = await _context.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recipe == null) return false;
        
        _context.Recipes.Remove(recipe);
        await _context.SaveChangesAsync();
        return true;
    }
}