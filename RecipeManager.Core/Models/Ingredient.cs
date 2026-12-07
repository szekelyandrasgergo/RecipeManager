namespace RecipeManager.Core.Models;

public class Ingredient
{
    public int Id { get; set; }
    public int RecipeVersionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Quantity { get; set; } = string.Empty;
}