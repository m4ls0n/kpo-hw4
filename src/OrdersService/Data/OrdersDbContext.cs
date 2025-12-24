using Microsoft.EntityFrameworkCore;
using OrdersService.Data.Entities;

namespace OrdersService.Data;

/// <summary>
/// класс OrdersDbContext
/// </summary>
public sealed class OrdersDbContext : DbContext
{
    /// <summary>
    /// конструктор
    /// </summary>
    public OrdersDbContext(DbContextOptions<OrdersDbContext> options) : base(options) { }

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(b =>
        {
            b.ToTable("orders");
            b.HasKey(x => x.Id);
            b.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
            b.Property(x => x.Status).HasColumnName("status").HasConversion<int>().IsRequired();
            b.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            b.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            b.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        modelBuilder.Entity<OutboxMessage>(b =>
        {
            b.ToTable("outbox_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.Type).HasColumnName("type").IsRequired();
            b.Property(x => x.RoutingKey).HasColumnName("routing_key").IsRequired();
            b.Property(x => x.PayloadJson).HasColumnName("payload_json").IsRequired();
            b.Property(x => x.OccurredAt).HasColumnName("occurred_at").IsRequired();
            b.Property(x => x.PublishedAt).HasColumnName("published_at");
            b.Property(x => x.Attempts).HasColumnName("attempts").IsRequired();
            b.Property(x => x.LastError).HasColumnName("last_error");

            b.HasIndex(x => x.PublishedAt);
        });

        modelBuilder.Entity<InboxMessage>(b =>
        {
            b.ToTable("inbox_messages");
            b.HasKey(x => x.MessageId);
            b.Property(x => x.MessageId).HasColumnName("message_id").IsRequired();
            b.Property(x => x.Type).HasColumnName("type").IsRequired();
            b.Property(x => x.ReceivedAt).HasColumnName("received_at").IsRequired();
        });
    }
}