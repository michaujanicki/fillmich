namespace FillmichAPI.Contracts;

public sealed record PackageResponse(
    int Id,
    int ProductId,
    int UnitOfMeasureId,
    int FullCount,
    int? CountLeft,
    DateOnly? ExpirationDate,
    string? SerialNumber,
    string? EAN,
    string? LotNumber
);