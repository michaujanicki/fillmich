namespace FillmichAPI.Contracts;

public sealed record ProductRequest(
    string RetailName,
    string? ActiveIngredient
);