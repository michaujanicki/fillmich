using FillmichAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FillmichAPI.Data.Seeding;

internal static class UnitOfMeasureSeeder
{
    private static readonly (string Name, string Abbreviation)[] BuiltInUnitData =
    [
        ("tabletka", "tab"),
        ("kapsułka", "cap"),
        ("mililitr", "ml"),
        ("gram", "g"),
        ("miligram", "mg"),
        ("mikrogram", "mcg"),
        ("jednostka międzynarodowa", "IU")
    ];

    public static void Seed(DbContext context)
    {
        var existingAbbreviations = context.Set<UnitOfMeasure>()
            .Where(unit => unit.BuiltIn)
            .Select(unit => unit.Abbreviation)
            .ToHashSet();
        var unitsToAdd = GetMissingBuiltInUnits(existingAbbreviations);

        if (unitsToAdd.Count == 0)
        {
            return;
        }

        context.AddRange(unitsToAdd);
        context.SaveChanges();
    }

    public static async Task SeedAsync(
        DbContext context,
        CancellationToken cancellationToken)
    {
        var existingAbbreviations = (await context.Set<UnitOfMeasure>()
                .Where(unit => unit.BuiltIn)
                .Select(unit => unit.Abbreviation)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var unitsToAdd = GetMissingBuiltInUnits(existingAbbreviations);

        if (unitsToAdd.Count == 0)
        {
            return;
        }

        context.AddRange(unitsToAdd);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static List<UnitOfMeasure> GetMissingBuiltInUnits(
        HashSet<string> existingAbbreviations)
    {
        return BuiltInUnitData
            .Where(unit => !existingAbbreviations.Contains(unit.Abbreviation))
            .Select(unit => new UnitOfMeasure
            {
                Name = unit.Name,
                Abbreviation = unit.Abbreviation,
                BuiltIn = true
            })
            .ToList();
    }
}
