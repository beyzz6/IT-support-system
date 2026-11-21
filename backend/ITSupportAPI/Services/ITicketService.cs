using ITSupportAPI.DTOs;
namespace ITSupportAPI.Services;


public interface ITicketService
{
    List<TicketResponseDto> GetTickets(string role, int userId);

    DashboardDto GetDashboard();
}