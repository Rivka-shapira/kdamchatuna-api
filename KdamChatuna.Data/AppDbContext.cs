using KdamChatuna.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Member = KdamChatuna.Core.Entities.Member;

namespace KdamChatuna.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Member> Members => Set<Member>();
    public DbSet<Wedding> Weddings => Set<Wedding>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public ICollection<Tag> Tags { get; set; } = new List<Tag>(); public DbSet<ServiceSlot> ServiceSlots => Set<ServiceSlot>();
    public DbSet<BrideTask> BrideTasks => Set<BrideTask>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Reminder> Reminders => Set<Reminder>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);

        mb.Entity<Member>(e =>
        {
            e.HasIndex(m => m.Email).IsUnique();
            e.Property(m => m.Email).HasMaxLength(200).IsRequired();
            e.Property(m => m.FullName).HasMaxLength(100).IsRequired();
            e.Property(m => m.PasswordHash).IsRequired();
        });

        mb.Entity<Wedding>(e =>
        {
            e.HasOne(w => w.Bride)
             .WithOne(m => m.Wedding)
             .HasForeignKey<Wedding>(w => w.BrideId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(w => w.BrideId).IsUnique();
        });

        mb.Entity<Vendor>(e =>
        {
            e.Property(v => v.Name).HasMaxLength(150).IsRequired();
            e.Property(v => v.Phone).HasMaxLength(30);
            e.Property(v => v.Address).HasMaxLength(200);

            e.HasOne(v => v.Category)
             .WithMany(c => c.Vendors)
             .HasForeignKey(v => v.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(v => v.Owner)
             .WithMany(m => m.OwnedVendors)
             .HasForeignKey(v => v.OwnerMemberId)
             .OnDelete(DeleteBehavior.Restrict);

            // many-to-many: Vendor <-> Tag דרך טבלת קישור מפורשת
            e.HasMany(v => v.Tags)
             .WithMany(t => t.Vendors)
             .UsingEntity<Dictionary<string, object>>(
                 "VendorTags",
                 j => j.HasOne<Tag>()
                       .WithMany()
                       .HasForeignKey("TagId")
                       .OnDelete(DeleteBehavior.Cascade),
                 j => j.HasOne<Vendor>()
                       .WithMany()
                       .HasForeignKey("VendorId")
                       .OnDelete(DeleteBehavior.Cascade),
                 j =>
                 {
                     j.ToTable("VendorTags");
                     j.HasKey("VendorId", "TagId");
                     j.HasIndex("TagId");
                 });
        });

        mb.Entity<Tag>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(50).IsRequired();
            e.HasIndex(t => t.Name).IsUnique();
        });

        mb.Entity<ServiceSlot>(e =>
        {
            e.HasOne(s => s.Vendor)
             .WithMany(v => v.Slots)
             .HasForeignKey(s => s.VendorId)
             .OnDelete(DeleteBehavior.Cascade);

            // ה-concurrency token — מנוהל ידנית ומתחלף בכל עדכון
            e.Property(s => s.Version).IsConcurrencyToken();

            e.HasIndex(s => new { s.VendorId, s.StartTimeUtc });
        });

        mb.Entity<BrideTask>(e =>
        {
            e.Property(t => t.Title).HasMaxLength(200).IsRequired();

            e.HasOne(t => t.Wedding)
             .WithMany(w => w.Tasks)
             .HasForeignKey(t => t.WeddingId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(t => new { t.WeddingId, t.Status });
        });

        mb.Entity<Appointment>(e =>
        {
            e.HasOne(a => a.Slot)
             .WithOne(s => s.Appointment)
             .HasForeignKey<Appointment>(a => a.SlotId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(a => a.SlotId).IsUnique();

            e.HasOne(a => a.Bride)
             .WithMany(m => m.Appointments)
             .HasForeignKey(a => a.BrideId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(a => a.BrideTask)
             .WithMany(t => t.Appointments)
             .HasForeignKey(a => a.BrideTaskId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<Reminder>(e =>
        {
            e.Property(r => r.Message).HasMaxLength(300).IsRequired();

            e.HasOne(r => r.Bride)
             .WithMany(m => m.Reminders)
             .HasForeignKey(r => r.BrideId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.Task)
             .WithMany(t => t.Reminders)
             .HasForeignKey(r => r.TaskId)
             .OnDelete(DeleteBehavior.SetNull);

            e.HasIndex(r => new { r.BrideId, r.IsActive, r.RemindAtUtc });
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        // מחליף את ה-Version בכל עדכון של סלוט, כדי שעדכון על נתון מיושן ייכשל
        foreach (var entry in ChangeTracker.Entries<ServiceSlot>()
                     .Where(e => e.State == EntityState.Modified))
        {
            entry.Entity.Version = Guid.NewGuid();
        }

        return base.SaveChangesAsync(ct);
    }
}