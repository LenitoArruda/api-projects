using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

public class PostgreDBSettings : DbContext
{
    public PostgreDBSettings(DbContextOptions<PostgreDBSettings> options) : base(options) { }

    public DbSet<Project> Projects { get; set; }
    public DbSet<Skill> Skills { get; set; }
    public DbSet<ProjectSkill> ProjectSkills { get; set; }
    public DbSet<Experience> Experiences { get; set; }
    public DbSet<ExperienceActivity> ExperienceActivities { get; set; }
    public DbSet<ExperienceSkill> ExperienceSkills { get; set; }
    public DbSet<LoginAttempt> LoginAttempts { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>()
            .HasMany(p => p.Skills)
            .WithMany(s => s.Projects)
            .UsingEntity<ProjectSkill>(
                skill => skill
                    .HasOne(ps => ps.Skill)
                    .WithMany(s => s.ProjectSkills)
                    .HasForeignKey(ps => ps.SkillId),
                project => project
                    .HasOne(ps => ps.Project)
                    .WithMany()
                    .HasForeignKey(ps => ps.ProjectId),
                join =>
                {
                    join.ToTable("ProjectSkill");
                    join.HasKey(ps => new { ps.ProjectId, ps.SkillId });
                    join.Property(ps => ps.ProjectId).HasColumnName("ProjectsId");
                    join.Property(ps => ps.SkillId).HasColumnName("SkillsId");
                });

        modelBuilder.Entity<Experience>(experience =>
        {
            experience.HasMany(e => e.Activities)
                .WithOne(a => a.Experience)
                .HasForeignKey(a => a.ExperienceId)
                .OnDelete(DeleteBehavior.Cascade);

            experience.HasMany(e => e.ExperienceSkills)
                .WithOne(es => es.Experience)
                .HasForeignKey(es => es.ExperienceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LoginAttempt>()
            .HasIndex(a => new { a.OriginHash, a.AttemptedAt });

        modelBuilder.Entity<ExperienceSkill>(link =>
        {
            link.HasKey(es => new { es.ExperienceId, es.SkillId });
            link.HasOne(es => es.Skill)
                .WithMany()
                .HasForeignKey(es => es.SkillId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

}
