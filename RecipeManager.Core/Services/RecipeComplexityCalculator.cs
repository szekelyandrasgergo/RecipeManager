using RecipeManager.Core.Models;

namespace RecipeManager.Core.Services;

public static class RecipeComplexityCalculator
{
    public static double CalculateScore(Recipe recipe)
    {
        var latest = recipe.Versions
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        if (latest == null) return 0;

        var ingredientCount = latest.Ingredients.Count;
        var totalTime = latest.PrepTimeMinutes + latest.CookTimeMinutes;

        var score = (ingredientCount / 15.0) * 2.5 + (totalTime / 120.0) * 2.5;
        return Math.Clamp(score, 0, 5);
    }

    public static int CalculateStars(Recipe recipe)
    {
        return (int)Math.Round(CalculateScore(recipe));
    }
}