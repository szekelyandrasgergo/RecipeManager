using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RecipeManager.Core.Models;
using RecipeManager.Core.Services;
using RecipeManager.Data;

namespace RecipeManager.Tests;

public class RecipeServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly RecipeService _service;

    public RecipeServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection).Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _service = new RecipeService(_context);
    }

    [Fact]
    public async Task NewRecipe_CreateRecipeAsyncCalled_RecipeIsPersistedWithVersion1()
    {
        var newRecipe = new Recipe
        {
            Name = "Teszt recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    Instructions = "Keverd össze",
                    PrepTimeMinutes = 10,
                    CookTimeMinutes = 20,
                    Ingredients = new List<Ingredient>
                    {
                        new Ingredient { Name = "Liszt", Quantity = "200g" }
                    }
                }
            }
        };

        var result = await _service.CreateRecipeAsync(newRecipe);

        Assert.NotNull(result);
        Assert.Equal("Teszt recept", result.Name);
        Assert.Single(result.Versions);
        Assert.Equal(1, result.Versions.First().VersionNumber);

        var dbRecipe = await _context.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == result.Id);
        Assert.NotNull(dbRecipe);
        Assert.Equal("Liszt", dbRecipe.Versions.First().Ingredients.First().Name);
    }
    
    [Fact]
    public async Task ExistingRecipe_AddVersionAsyncCalled_VersionNumberIsIncremented()
    {
        var existingRecipe = new Recipe
        {
            Name = "Régi recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    VersionNumber = 1,
                    Instructions = "Első verzió",
                    Ingredients = new List<Ingredient> { new Ingredient { Name = "Alma", Quantity = "1 db" } }
                }
            }
        };
        _context.Recipes.Add(existingRecipe);
        await _context.SaveChangesAsync();

        var newVersion = new RecipeVersion
        {
            Instructions = "Második verzió",
            PrepTimeMinutes = 5,
            CookTimeMinutes = 15,
            Ingredients = new List<Ingredient> { new Ingredient { Name = "Körte", Quantity = "2 db" } }
        };

        await _service.AddVersionAsync(existingRecipe.Id, newVersion);

        var updatedRecipe = await _context.Recipes
            .Include(r => r.Versions)
            .FirstOrDefaultAsync(r => r.Id == existingRecipe.Id);

        Assert.NotNull(updatedRecipe);
        Assert.Equal(2, updatedRecipe.Versions.Count);
        Assert.Contains(updatedRecipe.Versions, v => v.VersionNumber == 2);
        Assert.Equal("Második verzió", updatedRecipe.Versions.First(v => v.VersionNumber == 2).Instructions);
        Assert.Contains(updatedRecipe.Versions, v => v.VersionNumber == 1 && v.Instructions == "Első verzió");
    }

    [Fact]
    public async Task NonExistingRecipe_AddVersionAsyncCalled_NoExceptionIsThrown()
    {
        var newVersion = new RecipeVersion { Instructions = "Valami" };

        var exception = await Record.ExceptionAsync(() => _service.AddVersionAsync(999, newVersion));
        Assert.Null(exception);
    }
    
    [Fact]
    public async Task ExistingRecipe_DeleteRecipeAsyncCalled_RecipeAndRelatedEntitiesAreRemoved()
    {
        var recipe = new Recipe
        {
            Name = "Törlendő recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    VersionNumber = 1,
                    Instructions = "Valami",
                    Ingredients = new List<Ingredient>
                    {
                        new Ingredient { Name = "Cukor", Quantity = "100g" }
                    }
                }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();

        var result = await _service.DeleteRecipeAsync(recipe.Id);

        Assert.True(result);
        Assert.Null(await _context.Recipes.FindAsync(recipe.Id));
        Assert.Empty(_context.RecipeVersions);
        Assert.Empty(_context.Ingredients);
    }

    [Fact]
    public async Task NonExistingRecipe_DeleteRecipeAsyncCalled_ReturnsFalse()
    {
        var result = await _service.DeleteRecipeAsync(999);
        Assert.False(result);
    }
    
    [Fact]
    public async Task ExistingRecipe_GetRecipeAsyncCalled_ReturnsRecipeWithVersionsAndIngredients()
    {
        var recipe = new Recipe
        {
            Name = "Lekérdezendő recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    VersionNumber = 1,
                    Instructions = "Első",
                    Ingredients = new List<Ingredient>
                    {
                        new Ingredient { Name = "Só", Quantity = "1 csipet" }
                    }
                }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();

        var result = await _service.GetRecipeAsync(recipe.Id);

        Assert.NotNull(result);
        Assert.Equal("Lekérdezendő recept", result.Name);
        Assert.Single(result.Versions);
        Assert.Single(result.Versions.First().Ingredients);
        Assert.Equal("Só", result.Versions.First().Ingredients.First().Name);
    }

    [Fact]
    public async Task NonExistingRecipe_GetRecipeAsyncCalled_ReturnsNull()
    {
        var result = await _service.GetRecipeAsync(999);
        Assert.Null(result);
    }

    [Fact]
    public async Task MultipleRecipes_GetAllRecipesAsyncCalled_ReturnsAllRecipes()
    {
        _context.Recipes.AddRange(
            new Recipe { Name = "Első recept" },
            new Recipe { Name = "Második recept" }
        );
        await _context.SaveChangesAsync();

        var result = await _service.GetAllRecipesAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, r => r.Name == "Első recept");
        Assert.Contains(result, r => r.Name == "Második recept");
    }

    [Fact]
    public async Task ExistingRecipe_UpdateRecipeAsyncCalled_DataIsUpdated()
    {
        var recipe = new Recipe
        {
            Name = "Régi név",
            SourceUrl = "https://old.example.com"
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var updatedRecipe = new Recipe
        {
            Id = recipe.Id,
            Name = "Új név",
            SourceUrl = "https://new.example.com"
        };

        var result = await _service.UpdateRecipeAsync(recipe.Id, updatedRecipe);

        Assert.True(result);

        var dbRecipe = await _context.Recipes.FindAsync(recipe.Id);
        Assert.NotNull(dbRecipe);
        Assert.Equal("Új név", dbRecipe.Name);
        Assert.Equal("https://new.example.com", dbRecipe.SourceUrl);
    }

    [Fact]
    public async Task NonExistingRecipe_UpdateRecipeAsyncCalled_ReturnsFalse()
    {
        var updatedRecipe = new Recipe
        {
            Id = 999,
            Name = "Valaki",
            SourceUrl = "https://valaki.example.com"
        };

        var result = await _service.UpdateRecipeAsync(999, updatedRecipe);
        Assert.False(result);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}