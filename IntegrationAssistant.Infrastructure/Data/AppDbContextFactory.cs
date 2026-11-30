using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using OpenIddict.EntityFrameworkCore;

namespace IntegrationAssistant.Infrastructure.Data;


public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();


        optionsBuilder
            .UseSqlServer("Server=localhost\\SQLEXPRESS;Database=IntegrationAssistantDb;Trusted_Connection=True;TrustServerCertificate=True;")
            .UseOpenIddict();

        return new AppDbContext(optionsBuilder.Options);
    }
}