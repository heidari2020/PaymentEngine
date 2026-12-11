using Microsoft.EntityFrameworkCore;
using PaymentEngine.Core.Domain.Entities;
using PaymentEngine.Infrastructure.Persistence.Inbox;
using PaymentEngine.Infrastructure.Persistence.Outbox;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Infrastructure.Persistence;
public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options)
    {
    }

    public DbSet<PaymentAccount> PaymentAccounts => Set<PaymentAccount>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PaymentAccount>(builder =>
        {
            builder.ToTable("PaymentAccounts");
            builder.HasKey(a => a.Id);

            builder.Property(a => a.Iban)
                .IsRequired()
                .HasMaxLength(34);

            builder.HasIndex(a => a.Iban)
                .IsUnique();

            builder.Property(a => a.Balance)
                .HasPrecision(18, 2);

            builder.Property(a => a.Currency)
                .IsRequired()
                .HasMaxLength(3);

            builder.Property(a => a.RowVersion)
                .IsRowVersion();

            builder.Ignore(a => a.DomainEvents);
        });

        modelBuilder.Entity<OutboxMessage>(builder =>
        {
            builder.ToTable("OutboxMessages");
            builder.HasKey(o => o.Id);

            builder.Property(o => o.Type)
                .IsRequired()
                .HasMaxLength(255);

            builder.Property(o => o.Content)
                .IsRequired();

            builder.Property(o => o.OccurredOnUtc)
                .IsRequired();

            builder.Property(o => o.Error)
                .HasMaxLength(2000);

            builder.HasIndex(o => o.ProcessedOnUtc)
                .HasFilter("[ProcessedOnUtc] IS NULL");
        });

        modelBuilder.Entity<InboxMessage>(builder =>
        {
            builder.ToTable("InboxMessages");
            builder.HasKey(i => new { i.MessageId, i.ConsumerName });

            builder.Property(i => i.ConsumerName)
                .IsRequired()
                .HasMaxLength(255);

            builder.Property(i => i.ProcessedOnUtc)
                .IsRequired();
        });
    }
}