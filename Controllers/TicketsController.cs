using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTicketAPI.Models;
using System.Security.Claims;
using SupportTicketAPI.DTOs;

namespace SupportTicketAPI.Controllers
{
    [ApiController]
    [Route("tickets")]
    [Authorize]
    public class TicketsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public TicketsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        [Authorize(Roles = "USER,MANAGER")]
        public async Task<IActionResult> CreateTicket(CreateTicketDto dto)
        {
            if (dto.Title == null || dto.Title.Length < 5)
            {
                return BadRequest("Title must be at least 5 characters");
            }

            if (dto.Description == null || dto.Description.Length < 10)
                return BadRequest("Description must be at least 10 characters");

            var validPriorities = new[] { "LOW", "MEDIUM", "HIGH" };

            if (!validPriorities.Contains(dto.Priority))
                return BadRequest("Invalid priority");

            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            var ticket = new Ticket
            {
                Title = dto.Title,
                Description = dto.Description,
                Priority = dto.Priority,
                Status = "OPEN",
                CreatedBy = userId
            };

            _context.Tickets.Add(ticket);
            await _context.SaveChangesAsync();

            return StatusCode(201, await BuildTicketResponse(ticket.Id));
        }


        [HttpGet]
        public async Task<IActionResult> GetTickets()
        {
            var role = User.FindFirstValue(ClaimTypes.Role);
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            IQueryable<Ticket> query = _context.Tickets
                .Include(t => t.CreatedByNavigation).ThenInclude(u => u.Role)
                .Include(t => t.AssignedToNavigation).ThenInclude(u => u.Role);

            if (role == "USER")
                query = query.Where(t => t.CreatedBy == userId);
            else if (role == "SUPPORT")
                query = query.Where(t => t.AssignedTo == userId);

            var tickets = await query.Select(t => t.Id).ToListAsync();

            var result = new List<object>();
            foreach (var id in tickets)
            {
                result.Add(await BuildTicketResponse(id));
            }

            return Ok(result);
        }


        [HttpPatch("{id}/assign")]
        [Authorize(Roles = "MANAGER,SUPPORT")]
        public async Task<IActionResult> AssignTicket(int id, AssignDto dto)
        {
            var ticket = await _context.Tickets.FindAsync(id);

            if (ticket == null)
            {
                return NotFound("Ticket not found");
            }

            var user = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == dto.UserId);

            if (user == null) { 
                return NotFound("User not found");
            }

            if (user.Role.Name == "USER")
                return BadRequest("Cannot assign ticket to USER role");

            ticket.AssignedTo = user.Id;
            await _context.SaveChangesAsync();

            return Ok(await BuildTicketResponse(ticket.Id));
        }


        [HttpPatch("{id}/status")]
        [Authorize(Roles = "MANAGER,SUPPORT")]
        public async Task<IActionResult> ChangeStatus(int id, StatusDto dto)
        {
            var ticket = await _context.Tickets.FindAsync(id);
         
            if (ticket == null)
                return NotFound("Ticket not found");

            var oldStatus = ticket.Status;
            var newStatus = dto.Status;

            bool valid = false;

            if (oldStatus == "OPEN" && newStatus == "IN_PROGRESS")
                valid = true;

            else if (oldStatus == "IN_PROGRESS" && newStatus == "RESOLVED")
                valid = true;
            
            else if (oldStatus == "RESOLVED" && newStatus == "CLOSED")
                valid = true;

            if (!valid)
            {
                return BadRequest("Invalid status transition");
            }

            ticket.Status = newStatus;

            var log = new TicketStatusLog
            {
                TicketId = ticket.Id,
                OldStatus = oldStatus,
                NewStatus = newStatus,
                ChangedBy = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier))
            };

            _context.TicketStatusLogs.Add(log);
            await _context.SaveChangesAsync();

            return Ok(await BuildTicketResponse(ticket.Id));
        }


        [HttpDelete("{id}")]
        [Authorize(Roles = "MANAGER")]
        public async Task<IActionResult> DeleteTicket(int id)
        {
            var ticket = await _context.Tickets.FindAsync(id);

            if (ticket == null)
                return NotFound("Ticket not found");

            _context.Tickets.Remove(ticket);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private async Task<object> BuildTicketResponse(int ticketId)
        {
            var t = await _context.Tickets
                .Include(x => x.CreatedByNavigation).ThenInclude(u => u.Role)
                .Include(x => x.AssignedToNavigation)
                    .ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(x => x.Id == ticketId);

            return new
            {
                id = t.Id,
                title = t.Title,
                description = t.Description,
                status = t.Status,
                priority = t.Priority,

                created_by = new {
                                    id = t.CreatedByNavigation.Id,
                                    name = t.CreatedByNavigation.Name,
                                    email = t.CreatedByNavigation.Email,
                                    role = new
                                    {
                                        id = t.CreatedByNavigation.Role.Id,
                                        name = t.CreatedByNavigation.Role.Name
                                    },
                                    created_at = t.CreatedByNavigation.CreatedAt
                },


                assigned_to = t.AssignedToNavigation == null ? null : new
                {
                    id = t.AssignedToNavigation.Id,
                    name = t.AssignedToNavigation.Name,
                    email = t.AssignedToNavigation.Email,
                    role = new
                    {
                        id = t.AssignedToNavigation.Role.Id,
                        name = t.AssignedToNavigation.Role.Name
                    },
                    created_at = t.AssignedToNavigation.CreatedAt
                },

                created_at = t.CreatedAt
            };
        }
    }
}