using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FillmichAPI.Auth.Contracts;
using FillmichAPI.Data;
using FillmichAPI.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FillmichAPI.Auth;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/auth/register", async (
            RegisterRequest request,
            AppDbContext db,
            IPasswordHasher<AppUser> passwordHasher,
            CancellationToken cancellationToken) =>
        {
            var email = request.Email;
            if (string.IsNullOrWhiteSpace(email))
            {
                return Results.BadRequest("Email can't be empty");
            }

            var firstName = request.FirstName;
            if (string.IsNullOrWhiteSpace(firstName))
            {
                return Results.BadRequest("First name is required");
            }

            var lastName = request.LastName;

            if (string.IsNullOrWhiteSpace(request.Password) ||
                request.Password.Length is < 12 or > 128)
            {
                return Results.BadRequest("Password must be between 12 and 128 characters.");
            }

            if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
            {
                return Results.Conflict("There already exists an user registered with that email.");
            }

            var user = new AppUser { Email = email, FirstName = firstName, LastName = lastName };
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);

            UserResponse createdUser = new(user.Id, user.Email, user.FirstName, user.LastName);

            return Results.Ok(createdUser);
        });

        endpoints.MapPost("/auth/login", async (
            LoginRequest request,
            AppDbContext db,
            IPasswordHasher<AppUser> passwordHasher,
            JwtSettings jwtSettings,
            CancellationToken cancellationToken) =>
        {
            var email = request.Email;
            if (string.IsNullOrWhiteSpace(email)) // TODO: DRY
            {
                return Results.BadRequest("Email can't be empty");
            }

            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length > 128)
            {
                return Results.BadRequest("Password must not be empty and must be at most 128 characters.");
            }

            var user = await db.Users.SingleOrDefaultAsync(
                candidate => candidate.Email == email,
                cancellationToken);

            if (user is null ||
                passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
                    == PasswordVerificationResult.Failed)
            {
                return Results.Unauthorized();
            }

            var expiresAt = DateTimeOffset.UtcNow.AddMinutes(jwtSettings.AccessTokenMinutes);
            Claim[] claims =
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim("email", user.Email)
            ];
            var signingCredentials = new SigningCredentials(
                jwtSettings.SigningKey,
                SecurityAlgorithms.HmacSha256);
            var jwt = new JwtSecurityToken(
                issuer: jwtSettings.Issuer,
                audience: jwtSettings.Audience,
                claims: claims,
                expires: expiresAt.UtcDateTime,
                signingCredentials: signingCredentials);
            var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);

            return Results.Ok(new LoginResponse(accessToken, "Bearer", expiresAt));
        });

        endpoints.MapGet("/auth/me", async Task<Results<Ok<UserResponse>, UnauthorizedHttpResult, NotFound>> (
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var subject = user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!int.TryParse(subject, out var userId))
            {
                return TypedResults.Unauthorized();
            }

            var account = await db.Users
                .Where(candidate => candidate.Id == userId)
                .Select(candidate => new UserResponse(candidate.Id, candidate.Email, candidate.FirstName, candidate.LastName))
                .SingleOrDefaultAsync(cancellationToken);

            return account is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(account);
        })
        .RequireAuthorization();
    }
}
