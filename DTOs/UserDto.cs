namespace SupportTicketAPI.DTOs
{
    public class CreateUserDto
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public string Role { get; set; }
    }

    public class AssignDto
    {
        public int UserId { get; set; }
    }
}
