using IntegrationAssistant.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IntegrationAssistant.Infrastructure.Data;

public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Company> Companies { get; set; }
    public DbSet<SyncJob> SyncJobs { get; set; }
    public DbSet<SyncJobResult> SyncJobResults { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<IdentityUserPasskey<string>>(entity =>
        {
            entity.HasKey(passkey => passkey.CredentialId);
            entity.ToTable("AspNetUserPasskeys");
            entity.Property(passkey => passkey.CredentialId).HasMaxLength(1024);
            entity.OwnsOne(passkey => passkey.Data).ToJson();
            entity.HasOne<IdentityUser>()
                .WithMany()
                .HasForeignKey(passkey => passkey.UserId)
                .IsRequired();
        });

        modelBuilder.Entity<SyncJobResult>()
            .HasOne(r => r.Job)
            .WithMany(j => j.JobResults)
            .HasForeignKey(r => r.JobId);

        var companies = new List<Company>();
        int idCounter = 1;

        for (int i = 1; i <= 20; i++)
        {
            companies.Add(new Company 
            { 
                Id = idCounter++, 
                Name = $"Tech Innovators {i}", 
                Domain = $"techinnovators{i}.com", 
                NormalizedDomain = $"techinnovators{i}.com", 
                Score = 80,
                LastSuccessfulSyncAt = new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc)
            });
        }

        for (int i = 1; i <= 5; i++)
        {
            companies.Add(new Company 
            { 
                Id = idCounter++, 
                Name = $"Local Vendor {i}", 
                Domain = $"localvendor{i}.com", 
                NormalizedDomain = $"localvendor{i}.com", 
                Score = 40,
                LastSuccessfulSyncAt = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc)
            });
        }

        for (int i = 1; i <= 5; i++)
        {
            companies.Add(new Company 
            { 
                Id = idCounter++, 
                Name = $"Problematic Corp {i}", 
                Domain = $"  www.problematic-corp{i}.com.tr.  ", // Temizleme testleri için[cite: 3]
                NormalizedDomain = $"problematic-corp{i}.com.tr", 
                Score = 15,
                LastSuccessfulSyncAt = null
            });
        }

        modelBuilder.Entity<Company>().HasData(companies);
    }
}