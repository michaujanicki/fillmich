using Microsoft.IdentityModel.Tokens;

namespace FillmichAPI.Auth;

/// <summary>JWT settings loaded from configuration.</summary>
public sealed record JwtSettings(
    string Issuer,
    string Audience,
    SymmetricSecurityKey SigningKey,
    int AccessTokenMinutes);
