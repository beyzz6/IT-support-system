using System.ComponentModel.DataAnnotations;
using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ITSupportAPI.Data;
using ITSupportAPI.DTOs;
using ITSupportAPI.Hubs;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(ApplicationDbContext db, JwtSettings jwt, NotificationDelivery notifications) : ControllerBase
{
    private static readonly Lazy<string> MissingUserHash = new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")));

    [HttpPost("register")]
    [EnableRateLimiting("auth-register")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Register(RegisterDto request, CancellationToken ct)
    {
        if (!ValidNewPassword(request.Password))
            return BadRequest(new { message = "Use at least 12 characters and no more than 72 UTF-8 bytes." });

        var email = request.Email.Trim().ToLowerInvariant();
        var name = request.FullName.Trim();
        if (name.Length == 0 || name.Any(char.IsControl)) return BadRequest();
        var hash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
            return Conflict(new { message = "Unable to register with the provided information." });

        var user = new User { FullName = name, Email = email, Password = hash, Role = "Employee" };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok(new { Message = "User account created successfully.", User = new { user.Id, user.FullName, user.Email, user.Role } });
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth-login")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Login(LoginDto request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
        if (!Verify(request.Password, user?.Password ?? MissingUserHash.Value) || user is null)
            return Unauthorized("Invalid email or password.");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim(JwtSettings.SessionClaim, user.SessionVersion.ToString("N"))
        };
        var token = new JwtSecurityToken(jwt.Issuer, jwt.Audience, claims, expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(jwt.SigningKey, SecurityAlgorithms.HmacSha256));
        return Ok(new
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            User = new { user.Id, user.FullName, user.Email, user.Role }
        });
    }

    [Authorize]
    [HttpPost("password")]
    [EnableRateLimiting("auth-login")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        if (!ValidNewPassword(request.NewPassword))
            return BadRequest(new { message = "Use at least 12 characters and no more than 72 UTF-8 bytes." });
        var user = await GetCurrentSessionUser(ct);
        if (user is null || !Verify(request.CurrentPassword, user.Password)) return Unauthorized();

        user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        return await Revoke(user, ct);
    }

    [Authorize]
    [HttpPost("revoke-sessions")]
    public async Task<IActionResult> RevokeSessions(CancellationToken ct)
    {
        var user = await GetCurrentSessionUser(ct);
        return user is null ? Unauthorized() : await Revoke(user, ct);
    }

    private async Task<User?> GetCurrentSessionUser(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !Guid.TryParseExact(User.FindFirstValue(JwtSettings.SessionClaim), "N", out var version)) return null;
        return await db.Users.SingleOrDefaultAsync(user => user.Id == id && user.SessionVersion == version, ct);
    }

    private async Task<IActionResult> Revoke(User user, CancellationToken ct)
    {
        var oldAddress = NotificationUserIdProvider.Address(user.Id, user.SessionVersion);
        user.SessionVersion = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Unauthorized(); }
        await notifications.RevokeAsync(oldAddress);
        return NoContent();
    }

    private static bool ValidNewPassword(string password) =>
        password.Length >= 12 && !password.Contains('\0') && Encoding.UTF8.GetByteCount(password) <= 72;

    private static bool Verify(string password, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch (BCrypt.Net.SaltParseException) { return false; }
        catch (ArgumentException) { return false; }
    }

    public sealed record ChangePasswordRequest(
        [Required, StringLength(256)] string CurrentPassword,
        [Required, StringLength(72, MinimumLength = 12)] string NewPassword);
}
