using TaskManagement.Application.DTOs;

namespace TaskManagement.Application.Interfaces
{
    public interface IExternalTodoService
    {
        Task<ExternalTodoDto?> GetTodoAsync(int id, CancellationToken cancellationToken);
    }
}
