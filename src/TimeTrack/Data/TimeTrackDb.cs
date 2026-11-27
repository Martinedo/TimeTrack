using Microsoft.EntityFrameworkCore;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.Data;

public class TimeTrackDb : DbContext
{
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
    public DbSet<Setting> Settings => Set<Setting>();

    public TimeTrackDb() { }

    public TimeTrackDb(DbContextOptions<TimeTrackDb> options) : base(options) { }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite($"Data Source={AppPaths.DatabasePath}");
        }
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Client>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(200);
        });

        b.Entity<Project>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(200);
            e.Property(x => x.Color).IsRequired().HasMaxLength(20);
            e.HasOne(x => x.Client)
                .WithMany(c => c.Projects)
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ClientId);
        });

        b.Entity<TimeEntry>(e =>
        {
            e.HasKey(x => x.Id);
            e.Ignore(x => x.DurationSeconds);
            e.Property(x => x.TicketNumber).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Tag).IsRequired().HasMaxLength(200).HasDefaultValue(string.Empty);
            e.HasOne(x => x.Project)
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.StartTimeUtc);
            e.HasIndex(x => x.ProjectId);
            e.HasIndex(x => x.EndTimeUtc);
        });

        b.Entity<Setting>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(100);
        });
    }
}
