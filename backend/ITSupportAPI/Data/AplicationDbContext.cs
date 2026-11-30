using Microsoft.EntityFrameworkCore;
using ITSupportAPI.Models;

namespace ITSupportAPI.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Ticket> Tickets { get; set; }

    public DbSet<User> Users { get; set; }
    public DbSet<Comment> Comments { get; set; }
    public DbSet<TicketHistory> TicketHistories { get; set; }
    public DbSet<Notification> Notifications { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Reject concurrent changes based on an older resolution state.
        modelBuilder.Entity<Ticket>().Property(t => t.Status).IsConcurrencyToken();
        modelBuilder.Entity<Ticket>().Property(t => t.ResolvedAt).IsConcurrencyToken();
        modelBuilder.Entity<Ticket>().Property(t => t.AssignedToId).IsConcurrencyToken();

        var notifications = modelBuilder.Entity<Notification>();
        notifications.Property(n => n.Type).HasMaxLength(32);
        notifications.Property(n => n.Title).HasMaxLength(120);
        notifications.Property(n => n.Message).HasMaxLength(300);
        notifications.Property(n => n.DeduplicationKey).HasMaxLength(100);
        notifications.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        notifications.HasOne(n => n.Ticket).WithMany().HasForeignKey(n => n.TicketId).OnDelete(DeleteBehavior.Cascade);
        notifications.HasIndex(n => new { n.UserId, n.CreatedAt, n.Id }).IsDescending(false, true, true);
        notifications.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt, n.Id }).IsDescending(false, false, true, true);
        notifications.HasIndex(n => new { n.UserId, n.DeduplicationKey }).IsUnique();

        modelBuilder.Entity<Ticket>()
            .HasOne(t => t.User)
            .WithMany(u => u.Tickets)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Ticket>()
            .HasOne(t => t.AssignedTo)
            .WithMany()
            .HasForeignKey(t => t.AssignedToId)
            .OnDelete(DeleteBehavior.Restrict);

        base.OnModelCreating(modelBuilder);
    }
}
