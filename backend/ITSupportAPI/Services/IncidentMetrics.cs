using ITSupportAPI.Models;

namespace ITSupportAPI.Services;

internal sealed class IncidentMetrics
{
    public static double Percentage(int count, int total) =>
        total == 0 ? 0 : Math.Round(100.0 * count / total, 1);

    private int _timedIncidents;
    private double _totalResolutionHours;

    public int TotalAssigned { get; private set; }
    public int ResolvedIncidents { get; private set; }
    public int OpenIncidents => TotalAssigned - ResolvedIncidents;
    public int OpenCriticalIncidents { get; private set; }
    public int CriticalIncidents { get; private set; }
    public double ResolutionRate => Percentage(ResolvedIncidents, TotalAssigned);
    public double? AverageResolutionHours => _timedIncidents == 0 ? null : Math.Round(_totalResolutionHours / _timedIncidents, 2);

    public void Add(string status, string priority, DateTime createdAt, DateTime? resolvedAt)
    {
        TotalAssigned++;
        var critical = Ticket.NormalizePriority(priority) == "P1 - Critical";
        if (critical) CriticalIncidents++;

        if (Ticket.IsResolvedStatus(status))
        {
            ResolvedIncidents++;
            if (resolvedAt is { } end && end >= createdAt)
            {
                _timedIncidents++;
                _totalResolutionHours += (end - createdAt).TotalHours;
            }
        }
        else if (critical)
        {
            OpenCriticalIncidents++;
        }
    }

    public void Merge(IncidentMetrics metrics)
    {
        TotalAssigned += metrics.TotalAssigned;
        ResolvedIncidents += metrics.ResolvedIncidents;
        OpenCriticalIncidents += metrics.OpenCriticalIncidents;
        CriticalIncidents += metrics.CriticalIncidents;
        _timedIncidents += metrics._timedIncidents;
        _totalResolutionHours += metrics._totalResolutionHours;
    }
}
