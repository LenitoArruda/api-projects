using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

public class PostgreDBSettings : DbContext
{
    public PostgreDBSettings(DbContextOptions<PostgreDBSettings> options) : base(options) { }

    public DbSet<Project> Projects { get; set; }
    public DbSet<Skill> Skills { get; set; }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>()
            .HasMany(p => p.Skills)
            .WithMany(s => s.Projects);
    }

}
