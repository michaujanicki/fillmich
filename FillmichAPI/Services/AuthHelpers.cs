using System;
using System.Security.Claims;
using FillmichAPI.Models;
using FillmichAPI.Data;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FillmichAPI.Services;

public static class AuthHelpers
{
    async public static Task<AppUser> GetUserAsync(ClaimsPrincipal tokenClaims, AppDbContext db)
    {
        var userIdClaim = tokenClaims.FindFirst(JwtRegisteredClaimNames.Sub);
        if (userIdClaim is null)
        {
            throw new InvalidOperationException("User ID claim not found in token.");
        }

        if (!int.TryParse(userIdClaim.Value, out int userId))
        {
            throw new InvalidOperationException("Invalid user ID claim value.");
        }

        var user = await db.Users.FindAsync(userId);
        if (user is null)
        {
            throw new InvalidOperationException($"User with ID {userId} not found.");
        }

        return user;
    }
}
