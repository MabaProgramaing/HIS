using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// The currencies a Palestinian hospital actually transacts in: the shekel as the base, and the dinar,
/// dollar and euro alongside it, so multi-currency invoices, payments and exchange rates work from
/// the first day. Idempotent per code and additive only: an existing row is never changed, and the
/// shekel is made the base currency only when no base currency exists at all -- moving an established
/// base is a deliberate finance decision (spec §157), not something a deploy does.
/// </summary>
public static class CurrencySeeder
{
    private static readonly (string Code, string Name, string Symbol, int Decimals)[] Currencies =
    [
        ("ILS", "New Shekel", "₪", 2),
        ("JOD", "Jordanian Dinar", "JD", 3),
        ("USD", "US Dollar", "$", 2),
        ("EUR", "Euro", "€", 2),
    ];

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.Currencies.AsNoTracking()
            .Select(c => new { c.Code, c.IsBaseCurrency })
            .ToListAsync(cancellationToken);

        var hasBase = existing.Any(c => c.IsBaseCurrency);

        foreach (var (code, name, symbol, decimals) in Currencies)
        {
            if (existing.Any(c => c.Code == code))
                continue;

            var isBase = !hasBase && code == "ILS";
            dbContext.Currencies.Add(Currency.Create(code, name, symbol, decimals, isBase));
            hasBase |= isBase;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
