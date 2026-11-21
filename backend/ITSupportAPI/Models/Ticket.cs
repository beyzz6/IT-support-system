namespace ITSupportAPI.Models
{
    public class Ticket
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;
        
        public string Category { get; set; } = string.Empty;

        public string Priority { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public int UserId { get; set; }

public User? User { get; set; }
public int? AssignedToId { get; set; }

public User? AssignedTo { get; set; }
public ICollection<Comment> Comments { get; set; }
    = new List<Comment>();

  public ICollection<TicketHistory> Histories { get; set; }
    = new List<TicketHistory>();
    }

    
}