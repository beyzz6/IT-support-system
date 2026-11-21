namespace ITSupportAPI.Models;

public class Comment
{
    public int Id { get; set; }

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    // Yorumu yazan kullanıcı

    public int UserId { get; set; }

    public User? User { get; set; }

    // Hangi ticket'a ait

    public int TicketId { get; set; }

    public Ticket? Ticket { get; set; }
}