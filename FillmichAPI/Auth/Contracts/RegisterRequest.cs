namespace FillmichAPI.Auth.Contracts;

/// <summary>Credentials submitted when creating an account.</summary>
public sealed record RegisterRequest(string Username, string Password);
