
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ITSupportAPI.Data;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class UserController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public UserController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET ALL USERS
    [HttpGet]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _context.Users
            .AsNoTracking()
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.Role
            })
            .ToListAsync();

        return Ok(users);
    }

    // UPDATE USER ROLE
    [HttpPut("{id}/role")]
    public async Task<IActionResult> UpdateRole(
        int id, [FromBody] UpdateRoleDto request)
    {
        var validRoles = new[]
        {
            "Admin", "Technician", "Employee"
        };

        if (!validRoles.Contains(request.Role))
        {
            return BadRequest("Invalid role.");
        }

        var currentUserId =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (currentUserId == id.ToString())
        {
            return BadRequest(
                "You cannot change your own role.");
        }

        var user = await _context.Users.FindAsync(id);

        if (user == null)
        {
            return NotFound("User not found.");
        }

        if (request.Role == "Employee" &&
            await _context.Tickets.AnyAsync(
                t => t.AssignedToId == id))
        {
            return Conflict(
                "Reassign this user's tickets first.");
        }

        user.Role = request.Role;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            Message = "User role updated successfully.",
            user.Id,
            user.FullName,
            user.Role
        });
    }
}

public class UpdateRoleDto
{
    public string Role { get; set; } = string.Empty;
}
