
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ITSupportAPI.Data;
using ITSupportAPI.Hubs;
using ITSupportAPI.Services;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class UserController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly NotificationDelivery _delivery;

    public UserController(ApplicationDbContext context, NotificationDelivery delivery)
    {
        _context = context;
        _delivery = delivery;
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
                u.Role,
                u.DepartmentId,
                DepartmentName = u.Department != null ? u.Department.Name : null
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

        var previousRole = user.Role;
        user.Role = request.Role;

        await _context.SaveChangesAsync();
        if (previousRole != user.Role)
            await _delivery.PublishAsync([NotificationUserIdProvider.Address(user.Id, previousRole)]);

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
