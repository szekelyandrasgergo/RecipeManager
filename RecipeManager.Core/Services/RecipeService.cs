using Microsoft.EntityFrameworkCore;
using RecipeManager.Core.Models;
using RecipeManager.Data;

namespace RecipeManager.Core.Services;

public class RecipeService : IRecipeService
{
    private readonly IDbContextFactory<AppDbContext> _factory;

    public RecipeService(IDbContextFactory<AppDbContext> factory)
    {
        _factory = factory;
    }

    public async Task<List<Recipe>> GetAllRecipesAsync(string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();
        return await context.Recipes
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .AsSplitQuery()
            .ToListAsync();
    }

    public async Task<Recipe?> GetRecipeAsync(int id, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();
        return await context.Recipes
            .AsNoTracking()
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
    }

    public async Task<Recipe> CreateRecipeAsync(Recipe recipe, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        recipe.UserId = userId;

        var firstVersion = recipe.Versions.FirstOrDefault();
        if (firstVersion != null)
        {
            firstVersion.VersionNumber = 1;
        }

        context.Recipes.Add(recipe);
        await context.SaveChangesAsync();
        return recipe;
    }

    public async Task AddVersionAsync(int recipeId, RecipeVersion newVersion, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        var recipeExists = await context.Recipes
            .AnyAsync(r => r.Id == recipeId && r.UserId == userId);
        if (!recipeExists) return;

        var maxVersionNumber = await context.RecipeVersions
            .Where(v => v.RecipeId == recipeId)
            .Select(v => (int?)v.VersionNumber)
            .MaxAsync() ?? 0;

        newVersion.VersionNumber = maxVersionNumber + 1;
        newVersion.RecipeId = recipeId;

        context.RecipeVersions.Add(newVersion);
        await context.SaveChangesAsync();
    }

    public async Task<bool> UpdateVersionAsync(int versionId, RecipeVersion updatedVersion, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        var existingVersion = await context.RecipeVersions
            .Include(v => v.Ingredients)
            .Include(v => v.Recipe)
            .FirstOrDefaultAsync(v => v.Id == versionId && v.Recipe.UserId == userId);

        if (existingVersion == null) return false;

        existingVersion.Instructions = updatedVersion.Instructions;
        existingVersion.PrepTimeMinutes = updatedVersion.PrepTimeMinutes;
        existingVersion.CookTimeMinutes = updatedVersion.CookTimeMinutes;

        var incoming = updatedVersion.Ingredients
            .Where(i => !string.IsNullOrWhiteSpace(i.Name) || !string.IsNullOrWhiteSpace(i.Quantity))
            .ToList();

        var incomingIds = incoming.Where(i => i.Id != 0).Select(i => i.Id).ToHashSet();
        var toRemove = existingVersion.Ingredients
            .Where(e => !incomingIds.Contains(e.Id))
            .ToList();
        context.Ingredients.RemoveRange(toRemove);

        foreach (var ing in incoming)
        {
            if (ing.Id == 0)
            {
                existingVersion.Ingredients.Add(new Ingredient
                {
                    Name = ing.Name,
                    Quantity = ing.Quantity
                });
            }
            else
            {
                var target = existingVersion.Ingredients.FirstOrDefault(e => e.Id == ing.Id);
                if (target != null)
                {
                    target.Name = ing.Name;
                    target.Quantity = ing.Quantity;
                }
            }
        }

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<RecipeVersion?> GetVersionAsync(int versionId, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();
        return await context.RecipeVersions
            .AsNoTracking()
            .Include(v => v.Ingredients)
            .Include(v => v.Recipe)
            .FirstOrDefaultAsync(v => v.Id == versionId && v.Recipe.UserId == userId);
    }

    public async Task<bool> DeleteVersionAsync(int versionId, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        var version = await context.RecipeVersions
            .Include(v => v.Ingredients)
            .Include(v => v.Recipe)
            .FirstOrDefaultAsync(v => v.Id == versionId && v.Recipe.UserId == userId);

        if (version == null) return false;

        var recipeId = version.RecipeId;

        var versionCount = await context.RecipeVersions
            .CountAsync(v => v.RecipeId == recipeId);

        if (versionCount <= 1) return false;

        context.Ingredients.RemoveRange(version.Ingredients);
        context.RecipeVersions.Remove(version);
        await context.SaveChangesAsync();

        var remainingVersions = await context.RecipeVersions
            .Where(v => v.RecipeId == recipeId)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync();

        var newNumber = 1;
        foreach (var v in remainingVersions)
        {
            v.VersionNumber = newNumber++;
        }

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateRecipeAsync(int id, Recipe updatedRecipe, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        var existingRecipe = await context.Recipes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

        if (existingRecipe == null) return false;

        existingRecipe.Name = updatedRecipe.Name;
        existingRecipe.SourceUrl = updatedRecipe.SourceUrl;

        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteRecipeAsync(int id, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        var recipe = await context.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

        if (recipe == null) return false;

        context.Recipes.Remove(recipe);
        await context.SaveChangesAsync();
        return true;
    }

    public async Task ResetVersionsWithNewAsync(int recipeId, RecipeVersion newVersion, string userId)
    {
        await using var context = await _factory.CreateDbContextAsync();

        var recipe = await context.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == recipeId && r.UserId == userId);

        if (recipe == null) return;

        foreach (var oldVersion in recipe.Versions.ToList())
        {
            context.Ingredients.RemoveRange(oldVersion.Ingredients);
            context.RecipeVersions.Remove(oldVersion);
        }

        newVersion.VersionNumber = 1;
        newVersion.RecipeId = recipeId;
        context.RecipeVersions.Add(newVersion);

        await context.SaveChangesAsync();
    }
}