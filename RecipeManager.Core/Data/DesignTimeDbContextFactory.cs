using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RecipeManager.Data;

namespace RecipeManager.Core.Data;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseSqlite("Data Source=C:\\Users\\szeke\\Documents\\Projects\\RecipeManager\\recipes.db");
        return new AppDbContext(optionsBuilder.Options);
    }
}