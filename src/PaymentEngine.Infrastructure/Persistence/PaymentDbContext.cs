using Microsoft.EntityFrameworkCore;
using PaymentEngine.Core.Domain.Entities;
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
    }
}