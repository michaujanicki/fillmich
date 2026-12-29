namespace FillmichAPI.Auth.Contracts;

/// <summary>Bearer token returned after successful login.</summary>
public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAt);
