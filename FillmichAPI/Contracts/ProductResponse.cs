namespace FillmichAPI.Contracts;

public sealed record ProductResponse(
    int Id,
    string RetailName,
    string? ActiveIngredient,
    string? EAN
);