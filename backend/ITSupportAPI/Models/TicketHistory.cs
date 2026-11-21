namespace ITSupportAPI.Models;

public class TicketHistory
{
    public int Id { get; set; }

    public string Action { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public int TicketId { get; set; }

    public Ticket? Ticket { get; set; }

    public int UserId { get; set; }

    public User? User { get; set; }
}