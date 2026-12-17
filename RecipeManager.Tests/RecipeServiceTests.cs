using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RecipeManager.Core.Models;
using RecipeManager.Core.Services;
using RecipeManager.Data;

namespace RecipeManager.Tests;

public class RecipeServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly AppDbContext _context;
    private readonly RecipeService _service;

    public RecipeServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection).Options;

        _context = new AppDbContext(_options);
        _context.Database.EnsureCreated();

        var factory = new TestDbContextFactory(_options);
        _service = new RecipeService(factory);
    }
    
    [Fact]
    public async Task NewRecipe_CreateRecipeAsync_RecipeIsPersistedWithVersion1()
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

        await using var verifyContext = new AppDbContext(_options);
        var dbRecipe = await verifyContext.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == result.Id);
        Assert.NotNull(dbRecipe);
        Assert.Equal("Liszt", dbRecipe.Versions.First().Ingredients.First().Name);
    }

    [Fact]
    public async Task ExistingRecipe_AddVersionAsync_VersionNumberIsIncremented()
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
        _context.ChangeTracker.Clear();

        var newVersion = new RecipeVersion
        {
            Instructions = "Második verzió",
            PrepTimeMinutes = 5,
            CookTimeMinutes = 15,
            Ingredients = new List<Ingredient> { new Ingredient { Name = "Körte", Quantity = "2 db" } }
        };

        await _service.AddVersionAsync(existingRecipe.Id, newVersion);

        await using var verifyContext = new AppDbContext(_options);
        var updatedRecipe = await verifyContext.Recipes
            .Include(r => r.Versions)
            .FirstOrDefaultAsync(r => r.Id == existingRecipe.Id);

        Assert.NotNull(updatedRecipe);
        Assert.Equal(2, updatedRecipe.Versions.Count);
        Assert.Contains(updatedRecipe.Versions, v => v.VersionNumber == 2);
        Assert.Equal("Második verzió", updatedRecipe.Versions.First(v => v.VersionNumber == 2).Instructions);
        Assert.Contains(updatedRecipe.Versions, v => v.VersionNumber == 1 && v.Instructions == "Első verzió");
    }

    [Fact]
    public async Task NonExistingRecipe_AddVersionAsync_NoExceptionIsThrown()
    {
        var newVersion = new RecipeVersion { Instructions = "Valami" };

        var exception = await Record.ExceptionAsync(() => _service.AddVersionAsync(999, newVersion));
        Assert.Null(exception);
    }
    
    [Fact]
    public async Task ExistingRecipe_DeleteRecipeAsync_RecipeAndRelatedEntitiesAreRemoved()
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
        _context.ChangeTracker.Clear();

        var result = await _service.DeleteRecipeAsync(recipe.Id);

        Assert.True(result);

        await using var verifyContext = new AppDbContext(_options);
        Assert.Null(await verifyContext.Recipes.FindAsync(recipe.Id));
        Assert.Empty(verifyContext.RecipeVersions);
        Assert.Empty(verifyContext.Ingredients);
    }

    [Fact]
    public async Task NonExistingRecipe_DeleteRecipeAsync_ReturnsFalse()
    {
        var result = await _service.DeleteRecipeAsync(999);
        Assert.False(result);
    }
    
    [Fact]
    public async Task ExistingRecipe_GetRecipeAsync_ReturnsRecipeWithVersionsAndIngredients()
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
        _context.ChangeTracker.Clear();

        var result = await _service.GetRecipeAsync(recipe.Id);

        Assert.NotNull(result);
        Assert.Equal("Lekérdezendő recept", result.Name);
        Assert.Single(result.Versions);
        Assert.Single(result.Versions.First().Ingredients);
        Assert.Equal("Só", result.Versions.First().Ingredients.First().Name);
    }

    [Fact]
    public async Task NonExistingRecipe_GetRecipeAsync_ReturnsNull()
    {
        var result = await _service.GetRecipeAsync(999);
        Assert.Null(result);
    }

    [Fact]
    public async Task MultipleRecipes_GetAllRecipesAsync_ReturnsAllRecipes()
    {
        _context.Recipes.AddRange(
            new Recipe { Name = "Első recept" },
            new Recipe { Name = "Második recept" }
        );
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _service.GetAllRecipesAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, r => r.Name == "Első recept");
        Assert.Contains(result, r => r.Name == "Második recept");
    }

    [Fact]
    public async Task ExistingRecipe_UpdateRecipeAsync_DataIsUpdated()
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

        await using var verifyContext = new AppDbContext(_options);
        var dbRecipe = await verifyContext.Recipes.FindAsync(recipe.Id);
        Assert.NotNull(dbRecipe);
        Assert.Equal("Új név", dbRecipe.Name);
        Assert.Equal("https://new.example.com", dbRecipe.SourceUrl);
    }

    [Fact]
    public async Task NonExistingRecipe_UpdateRecipeAsync_ReturnsFalse()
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


    [Fact]
    public async Task ExistingVersion_UpdateVersionAsync_VersionAndIngredientsAreUpdated()
    {
        var recipe = new Recipe
        {
            Name = "Teszt recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    VersionNumber = 1,
                    Instructions = "Régi útmutató",
                    PrepTimeMinutes = 10,
                    CookTimeMinutes = 20,
                    Ingredients = new List<Ingredient>
                    {
                        new Ingredient { Name = "Régi összetevő", Quantity = "100g" }
                    }
                }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var versionId = recipe.Versions.First().Id;

        var updatedVersion = new RecipeVersion
        {
            Id = versionId,
            Instructions = "Új útmutató",
            PrepTimeMinutes = 15,
            CookTimeMinutes = 30,
            Ingredients = new List<Ingredient>
            {
                new Ingredient { Name = "Új összetevő 1", Quantity = "200g" },
                new Ingredient { Name = "Új összetevő 2", Quantity = "1 db" }
            }
        };

        var result = await _service.UpdateVersionAsync(versionId, updatedVersion);

        Assert.True(result);

        await using var verifyContext = new AppDbContext(_options);
        var dbVersion = await verifyContext.RecipeVersions
            .Include(v => v.Ingredients)
            .FirstOrDefaultAsync(v => v.Id == versionId);

        Assert.NotNull(dbVersion);
        Assert.Equal("Új útmutató", dbVersion.Instructions);
        Assert.Equal(15, dbVersion.PrepTimeMinutes);
        Assert.Equal(30, dbVersion.CookTimeMinutes);
        Assert.Equal(2, dbVersion.Ingredients.Count);
        Assert.Contains(dbVersion.Ingredients, i => i.Name == "Új összetevő 1");
        Assert.DoesNotContain(dbVersion.Ingredients, i => i.Name == "Régi összetevő");
    }

    [Fact]
    public async Task NonExistingVersion_UpdateVersionAsync_ReturnsFalse()
    {
        var updatedVersion = new RecipeVersion { Instructions = "Valami" };

        var result = await _service.UpdateVersionAsync(999, updatedVersion);

        Assert.False(result);
    }

    [Fact]
    public async Task ExistingVersion_GetVersionAsync_ReturnsVersionWithIngredients()
    {
        var recipe = new Recipe
        {
            Name = "Teszt recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    VersionNumber = 1,
                    Instructions = "Valami",
                    Ingredients = new List<Ingredient>
                    {
                        new Ingredient { Name = "Só", Quantity = "1 csipet" }
                    }
                }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var versionId = recipe.Versions.First().Id;

        var result = await _service.GetVersionAsync(versionId);

        Assert.NotNull(result);
        Assert.Single(result.Ingredients);
        Assert.Equal("Só", result.Ingredients.First().Name);
    }

    [Fact]
    public async Task NonExistingVersion_GetVersionAsync_ReturnsNull()
    {
        var result = await _service.GetVersionAsync(999);
        Assert.Null(result);
    }

    [Fact]
    public async Task RecipeWithMultipleVersions_DeleteVersionAsync_VersionIsRemovedAndOthersRenumbered()
    {
        var recipe = new Recipe
        {
            Name = "Teszt recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion { VersionNumber = 1, Instructions = "Első" },
                new RecipeVersion { VersionNumber = 2, Instructions = "Második" },
                new RecipeVersion { VersionNumber = 3, Instructions = "Harmadik" }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var versionToDelete = recipe.Versions.First(v => v.VersionNumber == 2);

        var result = await _service.DeleteVersionAsync(versionToDelete.Id);

        Assert.True(result);

        await using var verifyContext = new AppDbContext(_options);
        var remainingVersions = await verifyContext.RecipeVersions
            .Where(v => v.RecipeId == recipe.Id)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync();

        Assert.Equal(2, remainingVersions.Count);
        Assert.Equal(1, remainingVersions[0].VersionNumber);
        Assert.Equal(2, remainingVersions[1].VersionNumber);
        Assert.DoesNotContain(remainingVersions, v => v.VersionNumber == 3);
    }

    [Fact]
    public async Task RecipeWithSingleVersion_DeleteVersionAsync_ReturnsFalseAndVersionRemains()
    {
        var recipe = new Recipe
        {
            Name = "Teszt recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion { VersionNumber = 1, Instructions = "Első" }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var versionId = recipe.Versions.First().Id;

        var result = await _service.DeleteVersionAsync(versionId);

        Assert.False(result);

        await using var verifyContext = new AppDbContext(_options);
        Assert.NotNull(await verifyContext.RecipeVersions.FindAsync(versionId));
    }

    [Fact]
    public async Task NonExistingVersion_DeleteVersionAsync_ReturnsFalse()
    {
        var result = await _service.DeleteVersionAsync(999);
        Assert.False(result);
    }
    
    [Fact]
    public async Task ExistingRecipe_ResetVersionsWithNewAsync_OldVersionsRemovedAndNewVersionAdded()
    {
        var recipe = new Recipe
        {
            Name = "Teszt recept",
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion { VersionNumber = 1, Instructions = "Első" },
                new RecipeVersion { VersionNumber = 2, Instructions = "Második" }
            }
        };
        _context.Recipes.Add(recipe);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var newVersion = new RecipeVersion
        {
            Instructions = "Új verzió",
            PrepTimeMinutes = 5,
            CookTimeMinutes = 10,
            Ingredients = new List<Ingredient>
            {
                new Ingredient { Name = "Új összetevő", Quantity = "1 db" }
            }
        };

        await _service.ResetVersionsWithNewAsync(recipe.Id, newVersion);

        await using var verifyContext = new AppDbContext(_options);
        var updatedRecipe = await verifyContext.Recipes
            .Include(r => r.Versions)
            .ThenInclude(v => v.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == recipe.Id);

        Assert.NotNull(updatedRecipe);
        Assert.Single(updatedRecipe.Versions);
        Assert.Equal(1, updatedRecipe.Versions.First().VersionNumber);
        Assert.Equal("Új verzió", updatedRecipe.Versions.First().Instructions);
        Assert.Single(updatedRecipe.Versions.First().Ingredients);
    }

    [Fact]
    public async Task NonExistingRecipe_ResetVersionsWithNewAsync_NoExceptionIsThrown()
    {
        var newVersion = new RecipeVersion { Instructions = "Valami" };

        var exception = await Record.ExceptionAsync(() =>
            _service.ResetVersionsWithNewAsync(999, newVersion));

        Assert.Null(exception);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}

public class TestDbContextFactory : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options;

    public TestDbContextFactory(DbContextOptions<AppDbContext> options)
    {
        _options = options;
    }

    public AppDbContext CreateDbContext()
    {
        return new AppDbContext(_options);
    }
}