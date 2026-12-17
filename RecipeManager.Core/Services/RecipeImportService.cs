using System.Globalization;
using System.Text.Json;
using System.Xml;
using HtmlAgilityPack;
using RecipeManager.Core.Models;

namespace RecipeManager.Core.Services;

public class RecipeImportService : IRecipeImportService
{
    private readonly HttpClient _httpClient;

    public RecipeImportService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<Recipe?> ImportFromUrlAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        string html;
        try
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            html = await _httpClient.GetStringAsync(url);
        }
        catch (Exception)
        {
            return null;
        }

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var scriptNodes = doc.DocumentNode.SelectNodes("//script[@type='application/ld+json']");
        if (scriptNodes == null)
            return null;

        foreach (var node in scriptNodes)
        {
            try
            {
                using var jsonDoc = JsonDocument.Parse(node.InnerText);
                var recipeElement = FindRecipeElement(jsonDoc.RootElement);
                if (recipeElement != null)
                {
                    return MapToRecipe(recipeElement.Value, url);
                }
            }
            catch (JsonException)
            {
            }
        }

        return null;
    }

    private JsonElement? FindRecipeElement(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("@type", out var typeProp))
            {
                if (typeProp.ValueKind == JsonValueKind.String && typeProp.GetString() == "Recipe")
                    return element;

                if (typeProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var t in typeProp.EnumerateArray())
                    {
                        if (t.ValueKind == JsonValueKind.String && t.GetString() == "Recipe")
                            return element;
                    }
                }
            }

            if (element.TryGetProperty("@graph", out var graphProp) && graphProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in graphProp.EnumerateArray())
                {
                    var found = FindRecipeElement(item);
                    if (found != null) return found;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var found = FindRecipeElement(item);
                if (found != null) return found;
            }
        }

        return null;
    }

    private Recipe MapToRecipe(JsonElement element, string url)
    {
        return new Recipe
        {
            Name = GetString(element, "name") ?? "Névtelen recept",
            SourceUrl = url,
            Versions = new List<RecipeVersion>
            {
                new RecipeVersion
                {
                    VersionNumber = 1,
                    Instructions = ExtractInstructions(element),
                    PrepTimeMinutes = ExtractTimeMinutes(element, "prepTime"),
                    CookTimeMinutes = ExtractTimeMinutes(element, "cookTime"),
                    Ingredients = ExtractIngredients(element)
                }
            }
        };
    }

    private string? GetString(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
            if (prop.ValueKind == JsonValueKind.Array)
                return string.Join(", ", prop.EnumerateArray().Select(e => e.GetString()));
        }
        return null;
    }

    private int ExtractTimeMinutes(JsonElement element, string propertyName)
    {
        var timeStr = GetString(element, propertyName);
        if (string.IsNullOrEmpty(timeStr)) return 0;

        try
        {
            var timeSpan = XmlConvert.ToTimeSpan(timeStr);
            return (int)timeSpan.TotalMinutes;
        }
        catch
        {
            return 0;
        }
    }

    private string ExtractInstructions(JsonElement element)
    {
        if (!element.TryGetProperty("recipeInstructions", out var instructionsProp))
            return string.Empty;

        var parts = new List<string>();

        if (instructionsProp.ValueKind == JsonValueKind.String)
        {
            return instructionsProp.GetString() ?? string.Empty;
        }

        if (instructionsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in instructionsProp.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    parts.Add(item.GetString() ?? "");
                }
                else if (item.ValueKind == JsonValueKind.Object)
                {
                    if (item.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
                    {
                        parts.Add(textProp.GetString() ?? "");
                    }
                    else if (item.TryGetProperty("itemListElement", out var listProp) && listProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var sub in listProp.EnumerateArray())
                        {
                            if (sub.ValueKind == JsonValueKind.String)
                                parts.Add(sub.GetString() ?? "");
                            else if (sub.ValueKind == JsonValueKind.Object &&
                                     sub.TryGetProperty("text", out var subText))
                                parts.Add(subText.GetString() ?? "");
                        }
                    }
                }
            }
        }

        return string.Join("\n", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private List<Ingredient> ExtractIngredients(JsonElement element)
    {
        var ingredients = new List<Ingredient>();

        if (!element.TryGetProperty("recipeIngredient", out var ingProp) &&
            !element.TryGetProperty("recipeInstructions", out _))
        {
            if (!element.TryGetProperty("ingredients", out ingProp))
                return ingredients;
        }

        if (ingProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in ingProp.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    ingredients.Add(ParseIngredient(item.GetString() ?? ""));
                }
            }
        }
        else if (ingProp.ValueKind == JsonValueKind.String)
        {
            ingredients.Add(ParseIngredient(ingProp.GetString() ?? ""));
        }

        return ingredients;
    }

    private Ingredient ParseIngredient(string text)
{
    text = text.Trim();
    if (string.IsNullOrEmpty(text))
        return new Ingredient { Name = "", Quantity = "" };

    var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // 1. "ízlés szerint ..." kezdetű sorok
    if (text.StartsWith("ízlés szerint", StringComparison.OrdinalIgnoreCase))
    {
        var name = text.Substring("ízlés szerint".Length).Trim();
        return new Ingredient { Quantity = "ízlés szerint", Name = name };
    }

    // 2. Számmal kezdődő sorok (pl. "500 g ...", "2 db ...")
    if (words.Length > 0 && IsNumeric(words[0]))
    {
        string quantity = words[0];
        int nameStartIndex = 1;

        if (words.Length > 1 && IsUnit(words[1]))
        {
            quantity += " " + words[1];
            nameStartIndex = 2;
        }

        var name = string.Join(" ", words.Skip(nameStartIndex));
        return new Ingredient { Quantity = quantity, Name = name };
    }

    // 3. Jelző + mértékegység (pl. "nagy db Vöröshagyma")
    if (words.Length > 2 && IsDescriptor(words[0]) && IsUnit(words[1]))
    {
        var quantity = words[0] + " " + words[1];
        var name = string.Join(" ", words.Skip(2));
        return new Ingredient { Quantity = quantity, Name = name };
    }

    // 4. Csak mértékegység (pl. "gerezd Fokhagyma", "dkg Passzírozott paradicsom")
    if (words.Length > 1 && IsUnit(words[0]))
    {
        return new Ingredient { Quantity = words[0], Name = string.Join(" ", words.Skip(1)) };
    }

    // 5. Fallback: az egész szöveg a név
    return new Ingredient { Name = text, Quantity = "" };
}

private bool IsNumeric(string s)
{
    if (decimal.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out _))
        return true;

    if (s.Contains('/'))
    {
        var parts = s.Split('/');
        return parts.Length == 2 &&
               int.TryParse(parts[0], out _) &&
               int.TryParse(parts[1], out _);
    }

    return false;
}

private bool IsUnit(string s)
{
    var units = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "g", "kg", "dkg", "ml", "l", "dl", "db", "csipet", "ek", "tk",
        "gerezd", "fej", "szál", "levél", "csepp", "csomag", "konzerv"
    };
    return units.Contains(s.TrimEnd('.', ',', ';'));
}

private bool IsDescriptor(string s)
{
    var descriptors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "nagy", "kicsi", "közepes", "apró", "óriási"
    };
    return descriptors.Contains(s.TrimEnd('.', ',', ';'));
}
}