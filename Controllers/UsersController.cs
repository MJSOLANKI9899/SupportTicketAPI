using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTicketAPI.Models;
using SupportTicketAPI.DTOs;
using BCrypt.Net;

namespace SupportTicketAPI.Controllers
{
    [ApiController]
    [Route("users")]
    [Authorize(Roles = "MANAGER")]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsersController(AppDbContext context)
        {
            _context = context;
        }

        // POST 
        [HttpPost]
        public async Task<IActionResult> CreateUser(CreateUserDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                return BadRequest("Name is required");
            }

            if (string.IsNullOrWhiteSpace(dto.Email))
                return BadRequest("Email is required");

            if (string.IsNullOrWhiteSpace(dto.Password))
                return BadRequest("Password is required");

            if (string.IsNullOrWhiteSpace(dto.Role)) {
                return BadRequest("Role is required");
            }

            var validRoles = new[] { "MANAGER", "SUPPORT", "USER" };

            if (!validRoles.Contains(dto.Role.ToUpper())){
                return BadRequest("Invalid role. Must be MANAGER, SUPPORT, or USER.");
            }

            var existingUser = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == dto.Email);

            if (existingUser != null) { 
                return BadRequest("Email already exists"); }

            var role = await _context.Roles
                .FirstOrDefaultAsync(r => r.Name == dto.Role.ToUpper());

            if (role == null)
                return BadRequest("Role not found in database");

            var hashedPassword = BCrypt.Net.BCrypt.HashPassword(dto.Password);

            var user = new User
            {
                Name = dto.Name,
                Email = dto.Email,
                Password = hashedPassword,
                RoleId = role.Id
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            var createdUser = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == user.Id);

            return StatusCode(201, new
            {
                id = createdUser.Id,
                name = createdUser.Name,
                email = createdUser.Email,
                role = new
                {
                    id = createdUser.Role.Id,
                    name = createdUser.Role.Name
                },
                created_at = createdUser.CreatedAt
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .Include(u => u.Role)
                .Select(u => new
                {
                    id = u.Id,
                    name = u.Name,
                    email = u.Email,
                    role = new
                    {
                        id = u.Role.Id,
                        name = u.Role.Name
                    },
                    created_at = u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }
    }

}