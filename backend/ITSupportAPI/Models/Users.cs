using System.Text.Json.Serialization;

namespace ITSupportAPI.Models
{
    public class User
    {
        public int Id { get; set; }

        public string FullName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        [JsonIgnore]
        public string Password { get; set; } = string.Empty;

        public int? DepartmentId { get; set; }
        public Department? Department { get; set; }

        public string Role { get; set; } = "Employee";

        [JsonIgnore]
        public Guid SessionVersion { get; set; } = Guid.NewGuid();
        public List<Ticket> Tickets { get; set; } = new();
        public ICollection<Comment> Comments { get; set; }
    = new List<Comment>();
    public ICollection<TicketHistory> Histories { get; set; }
    = new List<TicketHistory>();
    }
}
