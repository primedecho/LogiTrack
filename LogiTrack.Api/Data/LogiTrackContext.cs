using LogiTrack.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LogiTrack.Api.Data;

public class LogiTrackContext : IdentityDbContext<ApplicationUser>
{
    public LogiTrackContext(DbContextOptions<LogiTrackContext> options)
        : base(options)
    {
    }

    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.ToTable("InventoryItems", table =>
            {
                table.HasCheckConstraint("CK_InventoryItems_ItemId", "ItemId > 0");
                table.HasCheckConstraint("CK_InventoryItems_Quantity", "Quantity >= 0");
            });

            entity.HasKey(item => item.ItemId);
            entity.Property(item => item.ItemId).ValueGeneratedNever();
            entity.Property(item => item.Name).IsRequired().HasMaxLength(100);
            entity.Property(item => item.Location).IsRequired().HasMaxLength(100);
            entity.Property(item => item.Quantity).IsRequired();
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders", table =>
            {
                table.HasCheckConstraint("CK_Orders_OrderId", "OrderId > 0");
            });

            entity.HasKey(order => order.OrderId);
            entity.Property(order => order.OrderId).ValueGeneratedNever();
            entity.Property(order => order.CustomerName).IsRequired().HasMaxLength(100);
            entity.Property(order => order.DatePlaced).IsRequired();
            entity.Property(order => order.UserId).HasMaxLength(450);
            entity.HasIndex(order => order.UserId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(order => order.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Ignore(order => order.Items);

            entity.HasMany(order => order.OrderItems)
                .WithOne(orderItem => orderItem.Order)
                .HasForeignKey(orderItem => orderItem.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(order => order.OrderItems)
                .HasField("_orderItems")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("OrderItems", table =>
            {
                table.HasCheckConstraint("CK_OrderItems_Quantity", "Quantity > 0");
            });

            entity.HasKey(orderItem => new { orderItem.OrderId, orderItem.ItemId });
            entity.Property(orderItem => orderItem.Quantity).IsRequired();

            entity.HasOne(orderItem => orderItem.InventoryItem)
                .WithMany(item => item.OrderItems)
                .HasForeignKey(orderItem => orderItem.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
