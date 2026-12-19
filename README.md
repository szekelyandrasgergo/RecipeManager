# Recipe Manager

A full-stack recipe management web application built with **ASP.NET Core**, **Blazor Server**, and **Entity Framework Core**. It allows users to store, organize, and version their recipes, either by adding them manually or by importing them automatically from a URL.

---

## Features

- **User authentication** – Register, log in, and log out with ASP.NET Core Identity. Each user sees only their own recipes.
- **Manual recipe creation** – Add recipes with multiple ingredients, preparation/cooking times, and instructions.
- **URL-based recipe import** – Paste a recipe URL and the app extracts the structured data (JSON-LD) from the page. The extracted data is editable before saving.
- **Recipe versioning** – Keep multiple versions of the same recipe (e.g. when you swap an ingredient). Versions are numbered automatically and can be edited, deleted, and renumbered.
- **Automatic re-import on URL change** – If you change the source URL of a recipe, the app re-fetches the content and resets the versions.
- **Complexity rating** – Each recipe gets a 0–5 star complexity score based on the number of ingredients and the total preparation + cooking time.
- **Sorting and filtering** – Sort recipes by name, version count, ingredient count, total time, or complexity. Filter by max ingredients, max time, max complexity, or search by name.
- **Ingredient management** – Add or remove ingredients dynamically in all recipe forms.
- **Unit tests** – Core business logic is covered by xUnit tests using an in-memory SQLite database.

---

## Tech Stack

| Layer | Technology |
|-------|------------|
| Frontend | Blazor Server (Interactive Server render mode) |
| Backend | ASP.NET Core, Razor Pages (for authentication) |
| Database | SQLite via Entity Framework Core 10 |
| Authentication | ASP.NET Core Identity |
| HTML parsing | HtmlAgilityPack |
| Testing | xUnit, in-memory SQLite |

---

## Project Structure

```
RecipeManager/
├── RecipeManager.Core/
│   ├── Data/                    # AppDbContext, DesignTimeDbContextFactory
│   ├── Migrations/              # EF Core migrations
│   ├── Models/                  # Recipe, RecipeVersion, Ingredient
│   └── Services/                # RecipeService, RecipeImportService, RecipeComplexityCalculator
├── RecipeManager.Tests/         # xUnit tests for the Core services
├── RecipeManager.Web/
│   ├── Components/              # Blazor components (Pages, Layout)
│   ├── Pages/Account/           # Login, Register, Logout Razor Pages
│   └── Program.cs               # App configuration, DI, Identity, endpoints
└── RecipeManager.sln
```

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- `dotnet-ef` tool (version 10.x):
  ```bash
  dotnet tool install --global dotnet-ef --version 10.0.15
  ```

### Setup

1. Clone the repository:
   ```bash
   git clone https://github.com/szekelyandrasgergo/RecipeManager.git
   cd RecipeManager
   ```

2. Restore packages and build:
   ```bash
   dotnet restore
   dotnet build
   ```

3. Apply database migrations:
   ```bash
   dotnet ef database update --project RecipeManager.Core/RecipeManager.Core.csproj --startup-project RecipeManager.Core/RecipeManager.Core.csproj
   ```

4. Run the application:
   ```bash
   dotnet run --project RecipeManager.Web
   ```

5. Open your browser at `http://localhost:5059`.

### Running Tests

```bash
dotnet test
```

---

## How It Works

### Recipe Versioning

Each `Recipe` has a collection of `RecipeVersion` entities. Every version stores its own instructions, preparation/cooking times, and a list of `Ingredient` entities. When a new version is created, its version number is set to `max(existing) + 1`. Deleting a version renumbers the remaining ones so the sequence stays continuous (1, 2, 3, …). A recipe always keeps at least one version; the last one can only be removed by deleting the whole recipe.

### URL Import

The `RecipeImportService` downloads the HTML of the given URL, parses it with HtmlAgilityPack, and looks for `<script type="application/ld+json">` blocks containing a schema.org `Recipe` object. It extracts the name, ingredients, instructions, and times, then maps them to the domain model. The user can edit the extracted data before saving.

### Complexity Rating

The complexity score is calculated from the latest version of a recipe:

```
score = clamp( (ingredientCount / 15) * 2.5 + (totalTimeMinutes / 120) * 2.5, 0, 5 )
stars = round(score)
```

- 15+ ingredients or 120+ minutes each contribute the maximum 2.5 points.
- The total is capped at 5 stars.

---

## Known Limitations / Future Improvements

- The URL import relies on JSON-LD; pages without structured data are not supported yet.
- Ingredient parsing is heuristic-based (handles common units and quantities, but not every edge case).
- No recipe sharing between users yet.
- No image upload or recipe photos.
- The app is currently configured for local development with a hard-coded SQLite path; for deployment, the connection string should be moved to `appsettings.json`.

---

## License

This project is for educational purposes. Feel free to use and modify it.