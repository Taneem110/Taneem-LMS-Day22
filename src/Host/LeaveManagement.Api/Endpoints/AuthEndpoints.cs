using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LeaveManagement.Leave.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace LeaveManagement.Api.Endpoints;

public record LoginRequest(string Email, string Password);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(
        this WebApplication app,
        string issuer,
        string audience,
        string secret)
    {
        app.MapPost("/api/auth/login", async (
            [FromBody]    LoginRequest  req,
            [FromServices] LeaveDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
                return Results.Problem("Email and password are required.", statusCode: 400, title: "Bad Request");

            var employee = await db.Employees
                .FirstOrDefaultAsync(e => e.Email == req.Email);

            if (employee is null || !PasswordHasher.Verify(req.Password, employee.PasswordHash))
                return Results.Problem("Invalid email or password.", statusCode: 401, title: "Unauthorized");

            var claims = new[]
            {
                new Claim("oid",           employee.Id.ToString()),
                new Claim("name",          employee.Name),
                new Claim("role",          employee.Role),
                new Claim(ClaimTypes.Role, employee.Role),
                new Claim("gender",        employee.Gender),
            };
            var key   = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(
                issuer:             issuer,
                audience:           audience,
                claims:             claims,
                expires:            DateTime.UtcNow.AddHours(8),
                signingCredentials: creds);

            return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
        }).AllowAnonymous().RequireRateLimiting("login");
    }
}

public static class PasswordHasher
{
    public static string Hash(string password)
    {
        var salt = new byte[16];
        RandomNumberGenerator.Fill(salt);
        var hash     = Rfc2898DeriveBytes.Pbkdf2(password, salt, 10_000, HashAlgorithmName.SHA256, 32);
        var combined = new byte[48];
        Buffer.BlockCopy(salt, 0, combined,  0, 16);
        Buffer.BlockCopy(hash, 0, combined, 16, 32);
        return Convert.ToBase64String(combined);
    }

    public static bool Verify(string password, string storedHash)
    {
        var data     = Convert.FromBase64String(storedHash);
        var salt     = data[..16];
        var stored   = data[16..];
        var computed = Rfc2898DeriveBytes.Pbkdf2(password, salt, 10_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(stored, computed);
    }
}
