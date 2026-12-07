namespace RecipeManager.Core.Models;

public class Recipe
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<RecipeVersion> Versions { get; set; } = new List<RecipeVersion>();
}