using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskManagement.Domain.Entities;

namespace TaskManagement.Application.Interfaces
{
    public interface IUserRepository : IGenericRepository<User>
    {
        // Kullanıcının var olup olmadığını kontrol eder.
        Task<bool> ExistsAsync(int userId, CancellationToken cancellationToken = default);
    }
}
