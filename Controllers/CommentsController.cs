using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTicketAPI.Models;
using System.Security.Claims;
using SupportTicketAPI.DTOs;

namespace SupportTicketAPI.Controllers
{
    [ApiController]
    [Authorize]
    public class CommentsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CommentsController(AppDbContext context)
        {
            _context = context;
        }


        [HttpPost("tickets/{id}/comments")]
        public async Task<IActionResult> AddComment(int id, CommentDto dto)
        {
            var ticket = await _context.Tickets.FindAsync(id);

            if (ticket == null) return NotFound("Ticket not found");

            var role = User.FindFirstValue(ClaimTypes.Role);
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            if (role == "USER" && ticket.CreatedBy != userId) 
                return Forbid();

            if (role == "SUPPORT" && ticket.AssignedTo != userId) return Forbid();

            if (string.IsNullOrWhiteSpace(dto.Comment))
                return BadRequest("Comment cannot be empty");

            var comment = new TicketComment
            {
                TicketId = id,
                UserId = userId,
                Comment = dto.Comment
            };

            _context.TicketComments.Add(comment);
            await _context.SaveChangesAsync();

            return StatusCode(201, await BuildCommentResponse(comment.Id));
        }


        [HttpGet("tickets/{id}/comments")]
        public async Task<IActionResult> GetComments(int id)
        {
            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null)
                return NotFound("Ticket not found");

            var role = User.FindFirstValue(ClaimTypes.Role);
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            if (role == "USER" && ticket.CreatedBy != userId)
                return Forbid();

            if (role == "SUPPORT" && ticket.AssignedTo != userId)
                return Forbid();

            var commentIds = await _context.TicketComments
                .Where(c => c.TicketId == id)
                .Select(c => c.Id)
                .ToListAsync();

            var result = new List<object>();
            foreach (var commentId in commentIds)
            {
                result.Add(await BuildCommentResponse(commentId));
            }

            return Ok(result);
        }

        // UPDATE 

        [HttpPatch("comments/{id}")]
        public async Task<IActionResult> UpdateComment(int id, CommentDto dto)
        {
            var comment = await _context.TicketComments.FindAsync(id);
            if (comment == null)
            {
                return NotFound("Comment not found");
            }

            var role = User.FindFirstValue(ClaimTypes.Role);
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            if (role != "MANAGER" && comment.UserId != userId)
                return Forbid();

            if (string.IsNullOrWhiteSpace(dto.Comment))
            {
                return BadRequest("Comment cannot be empty");
            }

            comment.Comment = dto.Comment;
            await _context.SaveChangesAsync();

            return Ok(await BuildCommentResponse(comment.Id));
        }

        // DELETE

        [HttpDelete("comments/{id}")]
        public async Task<IActionResult> DeleteComment(int id)
        {
            var comment = await _context.TicketComments.FindAsync(id);
            if (comment == null)
                return NotFound("Comment not found");

            var role = User.FindFirstValue(ClaimTypes.Role);
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            if (role != "MANAGER" && comment.UserId != userId)
                return Forbid();

            _context.TicketComments.Remove(comment);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private async Task<object> BuildCommentResponse(int commentId)
        {
            var c = await _context.TicketComments
                .Include(x => x.User)
                    .ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(x => x.Id == commentId);

            return new
            {
                id = c.Id,
                comment = c.Comment,

                user = new{
                        id = c.User.Id,
                        name = c.User.Name,
                        email = c.User.Email,
                        role = new
                        {
                            id = c.User.Role.Id,
                            name = c.User.Role.Name
                        },
                        created_at = c.User.CreatedAt
                },

                created_at = c.CreatedAt
            };
        }
    }
}