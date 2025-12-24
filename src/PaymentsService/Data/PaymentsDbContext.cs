using Microsoft.EntityFrameworkCore;
using PaymentsService.Data.Entities;

namespace PaymentsService.Data;

/// <summary>
/// класс PaymentsDbContext
/// </summary>
public sealed class PaymentsDbContext : DbContext
{
    /// <summary>
    /// конструктор
    /// </summary>
    public PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : base(options) { }

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(b =>
        {
            b.ToTable("accounts");
            b.HasKey(x => x.UserId);
            b.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            b.Property(x => x.Balance).HasColumnName("balance").HasColumnType("numeric(18,2)").IsRequired();
            b.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
        });

        modelBuilder.Entity<Payment>(b =>
        {
            b.ToTable("payments");
            b.HasKey(x => x.Id);
            b.Property(x => x.OrderId).HasColumnName("order_id").IsRequired();
            b.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("numeric(18,2)").IsRequired();
            b.Property(x => x.Status).HasColumnName("status").HasConversion<int>().IsRequired();
            b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(200);
            b.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            b.HasIndex(x => x.OrderId).IsUnique();
        });

        modelBuilder.Entity<InboxMessage>(b =>
        {
            b.ToTable("inbox_messages");
            b.HasKey(x => x.MessageId);
            b.Property(x => x.MessageId).HasColumnName("message_id").IsRequired();
            b.Property(x => x.Type).HasColumnName("type").IsRequired();
            b.Property(x => x.ReceivedAt).HasColumnName("received_at").IsRequired();
            b.Property(x => x.PayloadJson).HasColumnName("payload_json").IsRequired();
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
    }
}