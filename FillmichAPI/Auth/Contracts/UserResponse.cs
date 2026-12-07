namespace FillmichAPI.Auth.Contracts;

/// <summary>Public account details returned by the API.</summary>
public sealed record UserResponse(
    int Id,
    string Email,
    string FirstName,
    string? LastName
);
