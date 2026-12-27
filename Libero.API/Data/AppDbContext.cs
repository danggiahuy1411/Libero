using Libero.Shared.Models;
using Libero.Shared.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {

        }
        public DbSet<Libero.Shared.DTOs.Promotion> Promotions => Set<Libero.Shared.DTOs.Promotion>();
        public DbSet<Libero.Shared.DTOs.Supplier> Suppliers => Set<Libero.Shared.DTOs.Supplier>();
        public DbSet<TillShift> Shifts => Set<TillShift>();
        public DbSet<MoneyEntry> Money => Set<MoneyEntry>();
        public DbSet<Receipt> Receipts => Set<Receipt>();
        public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
        public DbSet<Favorite> Favorites => Set<Favorite>();
        public DbSet<BookReview> Reviews => Set<BookReview>();
        public DbSet<DeliveryAddress> Addresses => Set<DeliveryAddress>();
        public DbSet<OrderEmail> OrderEmails => Set<OrderEmail>();
        public DbSet<Role> Roles { get; set; }
        public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();
        public DbSet<User> Users { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Genre> Genres { get; set; }
        public DbSet<Book> Books { get; set; }
        public DbSet<InventoryLog> InventoryLogs { get; set; }
        public DbSet<Cart> Carts { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<OrderEvent> OrderEvents => Set<OrderEvent>();
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderDetail> OrderDetails { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().HasIndex(o => o.PaymentRef).IsUnique();
            modelBuilder.Entity<Order>().HasIndex(o => o.TransactionNo).IsUnique();
            modelBuilder.Entity<Receipt>().HasIndex(r => new { r.SupplierId, r.Number }).IsUnique();
            modelBuilder.Entity<Book>().HasIndex(b => new { b.IsActive, b.CreatedAt, b.Id });
            modelBuilder.Entity<BookReview>().HasIndex(r => new { r.BookId, r.Hidden, r.Id });
            modelBuilder.Entity<OrderDetail>().HasIndex(d => new { d.BookId, d.OrderId });
            modelBuilder.Entity<OrderEvent>().HasIndex(e => new { e.Status, e.CreatedAt, e.OrderId });
            modelBuilder.Entity<Book>().HasIndex(b => b.Isbn).IsUnique();
            modelBuilder.Entity<User>().Property(u => u.Rights).HasDefaultValue(Capability.Legacy).HasSentinel(Capability.Legacy);
            modelBuilder.Entity<TillShift>().HasIndex(s => s.OperatorId).IsUnique().HasFilter("\"Closed\" IS NULL");
            modelBuilder.Entity<Order>().HasIndex(o => o.CounterToken).IsUnique();
            modelBuilder.Entity<Order>().HasOne<TillShift>().WithMany().HasForeignKey(o => o.ShiftId);
            modelBuilder.Entity<MoneyEntry>().HasIndex(m => m.Token).IsUnique();
            modelBuilder.Entity<MoneyEntry>().HasOne<Receipt>().WithMany().HasForeignKey(m => m.ReceiptId);
            modelBuilder.Entity<MoneyEntry>().HasIndex(m => m.CreatedAt);
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>().HasIndex(u => u.VerifiedEmail).IsUnique();
            modelBuilder.Entity<OrderEmail>().HasIndex(m => m.OrderId).IsUnique();
            modelBuilder.Entity<DeliveryAddress>().HasIndex(a => a.UserId).IsUnique().HasFilter("\"IsDefault\"");
            modelBuilder.Entity<Book>().ToTable(t => t.HasCheckConstraint("CK_Books_Stock", "\"StockQuantity\" >= 0"));
            modelBuilder.Entity<OrderEvent>().HasOne(e => e.Actor).WithMany()
                .HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AdminActivity>().HasOne(a => a.Actor).WithMany()
                .HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<OrderEvent>().HasIndex(e => new { e.Status, e.CreatedAt });
            modelBuilder.Entity<Order>().HasIndex(o => o.OrderDate);
            modelBuilder.Entity<Order>().HasIndex(o => new { o.CustomerId, o.Id });
            modelBuilder.Entity<Notification>().HasIndex(n => new { n.UserId, n.Id });
            modelBuilder.Entity<Notification>().HasIndex(n => n.UserId).HasFilter("NOT \"IsRead\"");
            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, RoleName = "Customer" },
                new Role { Id = 2, RoleName = "Staff" },
                new Role { Id = 3, RoleName = "Admin" }
            );

            modelBuilder.Entity<Order>()
                .HasOne(o => o.Customer)
                .WithMany()
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Order>()
                .HasOne(o => o.ProcessedByStaff)
                .WithMany()
                .HasForeignKey(o => o.ProcessedByStaffId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Book>()
                .Property(b => b.Price)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Order>()
                .Property(o => o.TotalPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<OrderDetail>()
                .Property(od => od.UnitPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            modelBuilder.Entity<CartItem>().HasIndex(i => new { i.CartId, i.BookId }).IsUnique();
            modelBuilder.Entity<Order>().Property(o => o.PaymentMethod).HasDefaultValue("COD");
            modelBuilder.Entity<InventoryLog>().HasOne<Order>().WithMany().HasForeignKey(i => i.OrderId);

            modelBuilder.Entity<Cart>()
                .HasIndex(c => c.UserId)
                .IsUnique();

            modelBuilder.Entity<Genre>()
                .HasIndex(g => g.Name)
                .IsUnique();

            modelBuilder.Entity<Book>()
                .HasMany(b => b.Genres)
                .WithMany(g => g.Books)
                .UsingEntity<Dictionary<string, object>>(
                    "BookGenres",
                    j => j.HasOne<Genre>().WithMany().HasForeignKey("GenreId").OnDelete(DeleteBehavior.Cascade),
                    j => j.HasOne<Book>().WithMany().HasForeignKey("BookId").OnDelete(DeleteBehavior.Cascade),
                    j =>
                    {
                        j.HasKey("BookId", "GenreId");
                        j.ToTable("BookGenres");
                    });
        }

    }
}