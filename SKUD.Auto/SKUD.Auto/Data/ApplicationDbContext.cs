using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Owner> Owners { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<Checkpoint> Checkpoints { get; set; }
        public DbSet<Camera> Cameras { get; set; }
        public DbSet<AccessRule> AccessRules { get; set; }
        public DbSet<JournalEntry> JournalEntries { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Owner конфигурация
            modelBuilder.Entity<Owner>(entity =>
            {
                entity.HasIndex(e => e.Email).IsUnique();
                entity.HasIndex(e => e.PhoneNumber).IsUnique();
                entity.Property(e => e.Email).HasMaxLength(255);
                entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            });

            // Vehicle конфигурация
            modelBuilder.Entity<Vehicle>(entity =>
            {
                entity.HasIndex(e => e.LicensePlate).IsUnique();
                entity.Property(e => e.LicensePlate).HasMaxLength(20);
                
                entity.HasOne(e => e.Owner)
                    .WithMany(o => o.Vehicles)
                    .HasForeignKey(e => e.OwnerId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Checkpoint конфигурация
            modelBuilder.Entity<Checkpoint>(entity =>
            {
                entity.HasIndex(e => e.Name).IsUnique();
                entity.Property(e => e.Name).HasMaxLength(100);
            });

            // Camera конфигурация
            modelBuilder.Entity<Camera>(entity =>
            {
                entity.HasIndex(e => e.Name).IsUnique();
                entity.Property(e => e.Name).HasMaxLength(100);
                entity.Property(e => e.StreamUrl).HasMaxLength(500);
                
                entity.HasOne(e => e.Checkpoint)
                    .WithMany(c => c.Cameras)
                    .HasForeignKey(e => e.CheckpointId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // AccessRule конфигурация
            modelBuilder.Entity<AccessRule>(entity =>
            {
                entity.HasIndex(e => new { e.VehicleId, e.CheckpointId }).IsUnique();
                
                entity.HasOne(e => e.Vehicle)
                    .WithMany(v => v.AccessRules)
                    .HasForeignKey(e => e.VehicleId)
                    .OnDelete(DeleteBehavior.Cascade);
                    
                entity.HasOne(e => e.Checkpoint)
                    .WithMany(c => c.AccessRules)
                    .HasForeignKey(e => e.CheckpointId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // JournalEntry конфигурация
            modelBuilder.Entity<JournalEntry>(entity =>
            {
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => e.LicensePlate);
                entity.HasIndex(e => e.CheckpointId);
                entity.HasIndex(e => e.Decision);
                
                entity.Property(e => e.LicensePlate).HasMaxLength(20);
                entity.Property(e => e.RecognizedPlate).HasMaxLength(20);
                
                entity.HasOne(e => e.Checkpoint)
                    .WithMany(c => c.JournalEntries)
                    .HasForeignKey(e => e.CheckpointId)
                    .OnDelete(DeleteBehavior.Restrict);
                    
                entity.HasOne(e => e.Camera)
                    .WithMany(c => c.JournalEntries)
                    .HasForeignKey(e => e.CameraId)
                    .OnDelete(DeleteBehavior.SetNull);
                    
                entity.HasOne(e => e.Vehicle)
                    .WithMany(v => v.JournalEntries)
                    .HasForeignKey(e => e.VehicleId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Настройка значений по умолчанию для CreatedAt и UpdatedAt
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (entityType.ClrType.IsSubclassOf(typeof(BaseEntity)))
                {
                    modelBuilder.Entity(entityType.Name)
                        .Property(nameof(BaseEntity.CreatedAt))
                        .HasDefaultValueSql("NOW()");
                        
                    modelBuilder.Entity(entityType.Name)
                        .Property(nameof(BaseEntity.UpdatedAt))
                        .HasDefaultValueSql("NOW()");
                }
            }
        }

        public override int SaveChanges()
        {
            UpdateTimestamps();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            UpdateTimestamps();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void UpdateTimestamps()
        {
            var entries = ChangeTracker
                .Entries()
                .Where(e => e.Entity is BaseEntity && 
                    (e.State == EntityState.Added || e.State == EntityState.Modified));

            foreach (var entry in entries)
            {
                var entity = (BaseEntity)entry.Entity;
                
                if (entry.State == EntityState.Added)
                {
                    entity.CreatedAt = DateTime.UtcNow;
                }
                
                entity.UpdatedAt = DateTime.UtcNow;
            }
        }
    }
}