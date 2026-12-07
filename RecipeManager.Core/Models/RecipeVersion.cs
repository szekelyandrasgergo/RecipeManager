namespace RecipeManager.Core.Models;

public class RecipeVersion
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public Recipe Recipe { get; set; } = null!;
    public int VersionNumber { get; set; }
    public string Instructions { get; set; } = string.Empty;
    public int PrepTimeMinutes { get; set; }
    public int CookTimeMinutes { get; set; }
    public List<Ingredient> Ingredients { get; set; } = new();
}