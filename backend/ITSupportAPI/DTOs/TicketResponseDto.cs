using ITSupportAPI.Services;

namespace ITSupportAPI.DTOs;

public class HistoryDto
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string UserFullName { get; set; } = string.Empty;
}

public class TicketResponseDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public SlaEvaluation? Sla { get; set; }

    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public int UserId { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public string? CreatedByEmail { get; set; }

    public int? AssignedToId { get; set; }
    public string? AssignedTo { get; set; }

    public int CommentsCount { get; set; }
    public List<HistoryDto> Histories { get; set; } = new();
}
