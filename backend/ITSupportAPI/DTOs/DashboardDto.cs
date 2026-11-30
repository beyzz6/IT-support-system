namespace ITSupportAPI.DTOs;

public class DashboardDto
{
    public int TotalIncidents { get; set; }
    public int NewIncidents { get; set; }
    public int PendingIncidents { get; set; }
    public int InProgressIncidents { get; set; }
    public int ResolvedIncidents { get; set; }
    public int ClosedIncidents { get; set; }
    public int CriticalIncidents { get; set; }
    public double? SlaComplianceRate { get; set; }

    // Legacy support properties for backwards compatibility
    public int TotalTickets => TotalIncidents;
    public int WaitingTickets => NewIncidents;
    public int InProgressTickets => InProgressIncidents;
    public int CompletedTickets => ResolvedIncidents + ClosedIncidents;
}
