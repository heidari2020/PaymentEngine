using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PaymentEngine.Core.Domain.Entities;

namespace PaymentEngine.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(this IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        await db.Database.MigrateAsync();

        if (!await db.PaymentAccounts.AnyAsync())
        {
            db.PaymentAccounts.AddRange(
                new PaymentAccount(Guid.NewGuid(), "DE1234567890", 1000m, "EUR"),
                new PaymentAccount(Guid.NewGuid(), "DE0987654321", 500m, "EUR")
            );
            await db.SaveChangesAsync();
        }
    }
}