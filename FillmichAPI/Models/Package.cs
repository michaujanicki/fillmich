namespace FillmichAPI.Models;

public class Package
{
    public int Id { get; set; }

    public Product Product { get; set; } = null!;

    public int UnitOfMeasureId { get; set; }

    // Unit of measure for the package (e.g. tablets, capsules, milliliters)
    public UnitOfMeasure UnitOfMeasure { get; set; } = null!;

    // Number of units sold in the package
    public int FullCount { get; set; }

    // Number of units left in the package
    public int CountLeft { get; set; }

    public int UserId { get; set; }

    public AppUser User { get; set; } = null!;
}

// Ta klasa musi być skojarzona z konkretną instancją Product, bo w tym drugim
// znajdują się informację o nazwie handlowej i nazwie substancji czynnej.
// Tutaj znajdują się szczegóły dotyczące konkretnego opakowania leku.
// Przykład: 1 pacjent ma 1 Product "Amoksiklav", ale 2 opakowania
// jedno 20 tabl. po 625 mg, drugie 20 tabl. po 1000 mg