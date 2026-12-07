namespace FillmichAPI.Auth.Contracts;

/// <summary>Credentials submitted when signing in.</summary>
public sealed record LoginRequest(string Email, string Password);
