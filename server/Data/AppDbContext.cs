using Microsoft.EntityFrameworkCore;

namespace GarageService.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ServiceRecord> ServiceRecords => Set<ServiceRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.HasIndex(u => u.UserName).IsUnique();
            user.Property(u => u.Role).HasConversion<string>();
        });

        modelBuilder.Entity<ServiceRecord>(record =>
        {
            record.HasIndex(r => r.ClientRequestId).IsUnique();

            // SQLite לא שומר את סוג הזמן. בלי הסימון כ-UTC השעה במסך תהיה שגויה
            record.Property(r => r.CreatedAtUtc).HasConversion(
                value => value,
                value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

            // מחיקת משתמש לא מוחקת את הטיפולים שלו
            record.HasOne(r => r.CreatedByUser)
                .WithMany()
                .HasForeignKey(r => r.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
