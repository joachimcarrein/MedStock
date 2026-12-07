using MedStock.Web.Domain;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MedStock.Web.Data;

public class MedStockDb(DbContextOptions<MedStockDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<Medication> Medications => Set<Medication>();
    public DbSet<Snapshot> Snapshots => Set<Snapshot>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<GlobalSettings> GlobalSettings => Set<GlobalSettings>();
    public DbSet<MedicationReminder> MedicationReminders => Set<MedicationReminder>();
    public DbSet<ReminderLog> ReminderLogs => Set<ReminderLog>();
    public DbSet<SnoozedReminder> SnoozedReminders => Set<SnoozedReminder>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.DisplayName).HasMaxLength(200);
            e.HasOne(x => x.Settings).WithOne().HasForeignKey<UserSettings>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<UserSettings>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.NotificationsEnabled).HasDefaultValue(true);
        });
        b.Entity<Profile>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Color).HasMaxLength(9);
        });
        b.Entity<Medication>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Strength).HasMaxLength(100);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.UsageMode).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.NotificationsEnabled).HasDefaultValue(true);
            e.Property(x => x.Every).HasDefaultValue(1);
            e.Property(x => x.CycleOnDays).HasDefaultValue(0);
            e.Property(x => x.CycleOffDays).HasDefaultValue(0);
            e.Property(x => x.Moments).HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<DoseMoment>>(v, (JsonSerializerOptions?)null) ?? new List<DoseMoment>(),
                new ValueComparer<List<DoseMoment>>((a, b) => a!.SequenceEqual(b!), v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x)), v => v.ToList()))
                .HasDefaultValueSql("'[]'");
            e.HasOne(x => x.Profile).WithMany(p => p.Medications).HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Snapshots).WithOne().HasForeignKey(s => s.MedicationId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Snapshot>(e =>
        {
            e.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.MedicationId, x.Id });
        });
        b.Entity<NotificationLog>(e =>
        {
            e.HasIndex(x => new { x.MedicationId, x.Level }).IsUnique();
            e.HasOne<Medication>().WithMany().HasForeignKey(x => x.MedicationId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<MedicationReminder>(e =>
        {
            e.HasKey(x => new { x.UserId, x.MedicationId });
            e.HasOne<Medication>().WithMany().HasForeignKey(x => x.MedicationId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<ReminderLog>(e => e.HasIndex(x => new { x.UserId, x.ProfileId, x.Date, x.Time }).IsUnique());
        b.Entity<SnoozedReminder>(e => e.HasIndex(x => x.DueAt));
        b.Entity<GlobalSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.WrittenByVersion).HasMaxLength(50);
            e.Property(x => x.UntimedTakenFrom).HasDefaultValue(new TimeOnly(20, 0));
        });
    }
}
