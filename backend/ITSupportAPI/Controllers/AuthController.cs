using Microsoft.AspNetCore.Mvc;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using ITSupportAPI.DTOs;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public AuthController(
        ApplicationDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    [HttpPost("register")]
    public IActionResult Register(RegisterDto request)
    {
        var existingUser = _context.Users.FirstOrDefault(u => u.Email.ToLower() == request.Email.ToLower());
        if (existingUser != null)
        {
            return BadRequest("An account with this email address already exists.");
        }

        var user = new User
        {
            FullName = request.FullName,
            Email = request.Email,
            Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = "Employee"
        };

        _context.Users.Add(user);
        _context.SaveChanges();

        return Ok(new
        {
            Message = "User account created successfully.",
            User = new { user.Id, user.FullName, user.Email, user.Role }
        });
    }

    [HttpPost("login")]
    public IActionResult Login(LoginDto request)
    {
        var user = _context.Users.FirstOrDefault(x => x.Email.ToLower() == request.Email.ToLower());

        if (user == null)
        {
            return Unauthorized("Invalid email or password.");
        }

        bool isPasswordCorrect = BCrypt.Net.BCrypt.Verify(
            request.Password,
            user.Password
        );

        if (!isPasswordCorrect)
        {
            return Unauthorized("Invalid email or password.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                _configuration["Jwt:Key"]!
            )
        );

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256
        );

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(24),
            signingCredentials: credentials
        );

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new
        {
            Token = jwt,
            User = new
            {
                user.Id,
                user.FullName,
                user.Email,
                user.Role
            }
        });
    }
}