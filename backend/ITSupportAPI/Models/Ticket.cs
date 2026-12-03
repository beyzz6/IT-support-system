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
        public DateTime? ResolvedAt { get; private set; }
        public int? SlaTargetHours { get; init; }
        public int? DepartmentId { get; init; }
        public Department? Department { get; private set; }
        public int UserId { get; set; }

        public void ChangeStatus(string status, DateTime utcNow)
        {
            if (!IsResolvedStatus(status))
            {
                ResolvedAt = null;
            }
            else if (IsResolution(status) && !IsResolvedStatus(Status))
            {
                ResolvedAt = utcNow;
            }

            Status = status;
        }

        public static bool IsResolvedStatus(string? status) => NormalizeStatus(status) is "Resolved" or "Closed";

        private static bool IsResolution(string? status) => NormalizeStatus(status) == "Resolved";

        public static string NormalizeStatus(string? status) => status?.Trim().ToLowerInvariant() switch
        {
            null or "" or "new" or "bekliyor" => "New",
            "in progress" or "devam ediyor" => "In Progress",
            "pending" => "Pending",
            "resolved" or "tamamlandı" or "tamamlandi" => "Resolved",
            "closed" or "kapatıldı" or "kapatildi" or "kapalı" or "kapali" => "Closed",
            _ => status!.Trim()
        };

        public static string NormalizePriority(string? priority) => priority?.Trim().ToLowerInvariant() switch
        {
            "p1 - critical" or "critical" or "yüksek" => "P1 - Critical",
            "p2 - high" or "high" => "P2 - High",
            null or "" or "p3 - medium" or "orta" => "P3 - Medium",
            "p4 - low" or "düşük" => "P4 - Low",
            _ => priority!.Trim()
        };

public User? User { get; set; }
public int? AssignedToId { get; set; }

public User? AssignedTo { get; set; }
public ICollection<Comment> Comments { get; set; }
    = new List<Comment>();

  public ICollection<TicketHistory> Histories { get; set; }
    = new List<TicketHistory>();
    }

    
}
