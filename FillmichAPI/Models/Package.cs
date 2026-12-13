namespace FillmichAPI.Models;

public class Package
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public Product Product { get; set; } = null!;

    public int UnitOfMeasureId { get; set; }

    /// <summary>
    /// Unit of measure for the package (e.g. tablets, capsules, milliliters)
    /// </summary>
    public UnitOfMeasure PackageUnitOfMeasure { get; set; } = null!;

    // public decimal DosePerUnit
    // {
    //     get;
    //     set => field = value > 0
    //         ? value
    //         : throw new ArgumentOutOfRangeException(
    //             nameof(DosePerUnit), value, "DosePerUnit must be positive.");
    // }

    // public  int DoseUnitOfMeasureId { get; set; }

    // public UnitOfMeasure DoseUnitOfMeasure { get; set; } = null!;

    /// <summary>
    /// Gets the number of items remaining.
    /// </summary>
    public int CountLeft { get; private set; }

    /// <summary>
    /// Gets the number of units sold in the package.
    /// </summary>
    public int FullCount { get; private set; }

    /// <summary>
    /// Sets the total and remaining number of units in the package.
    /// </summary>
    /// <param name="fullCount">Total number of units sold in a package; must be positive.</param>
    /// <param name="countLeft">Number of units remaining; must be between zero and <paramref name="fullCount"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="fullCount"/> is not positive, or
    /// <paramref name="countLeft"/> is outside the allowed range.
    /// </exception>
    public void SetCounts(int fullCount, int countLeft)
    {
        if (fullCount <= 0) throw new ArgumentOutOfRangeException(nameof(fullCount), fullCount, "FullCount must be a positive integer.");

        if (countLeft < 0) throw new ArgumentOutOfRangeException(nameof(countLeft), countLeft, "CountLeft cannot be negative.");

        if (countLeft > fullCount) throw new ArgumentOutOfRangeException(nameof(countLeft), countLeft, "CountLeft cannot be greater than FullCount.");

        FullCount = fullCount;
        CountLeft = countLeft;
    }

    public int Consume(int consumed)
    {
        if (consumed <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(consumed), consumed, "Consumed must be a positive integer.");
        }
        if (consumed > CountLeft)
        {
            throw new ArgumentOutOfRangeException(nameof(consumed), consumed, "Consumed cannot be greater than CountLeft.");
        }
        CountLeft -= consumed;
        return CountLeft;
    }

    public DateOnly? ExpirationDate { get; set; } = null;

    public string? SerialNumber { get; set; } = null;

    public string? EAN { get; set; } = null;

    public string? LotNumber { get; set; } = null;

    public int OwnerId { get; set; }

    public AppUser Owner { get; set; } = null!;
}

// Ta klasa musi być skojarzona z konkretną instancją Product, bo w tym drugim
// znajdują się informację o nazwie handlowej i nazwie substancji czynnej.
// Tutaj znajdują się szczegóły dotyczące konkretnego opakowania leku.
// Przykład: 1 pacjent ma 1 Product "Amoksiklav", ale 2 opakowania
// jedno 20 tabl. po 625 mg, drugie 20 tabl. po 1000 mg