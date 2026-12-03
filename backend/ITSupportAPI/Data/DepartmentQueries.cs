using ITSupportAPI.Models;

namespace ITSupportAPI.Data;

internal static class DepartmentQueries
{
    // A missing filter means all departments. Zero selects records with no department.
    public static IQueryable<Ticket> ForDepartment(this IQueryable<Ticket> query, int? departmentId)
    {
        if (departmentId is null) return query;
        return departmentId == 0
            ? query.Where(ticket => ticket.DepartmentId == null)
            : query.Where(ticket => ticket.DepartmentId == departmentId);
    }
}
