using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Interfaces;
using TaskManagement.Domain.Entities;
using TaskManagement.Infrastructure.Data;

namespace TaskManagement.Infrastructure.Repositories
{
    public class UserRepository : GenericRepository<User>, IUserRepository
    {
        public UserRepository(AppDbContext context): base(context)
        {
                    
        }

        // Kullanıcının veritabanında bulunup bulunmadığını kontrol eder.
        public async Task<bool> ExistsAsync(int userId, CancellationToken cancellationToken= default)
        {
            return await _dbSet.AnyAsync(x => x.Id == userId, cancellationToken);
        }
    }
}
