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
    public class TaskRepository: GenericRepository<TaskModel>, ITaskRepository
    {
        public TaskRepository(AppDbContext context): base(context)
        {

        }

        // Silinmemiş görevi getirir.
        public async Task<TaskModel?> GetActiveByIdAsync(int id, bool tracking = false, CancellationToken cancellationToken = default)
        {
            IQueryable<TaskModel> query = _dbSet;

            // Sadece okuma yapılacaksa entity takibini kapatır.
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            return await query.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, cancellationToken);
        }

        // Kullanıcının aktif ve tamamlanmamış görevlerini sayar.
        public async Task<int> CountActiveByUserIdAsync(int userId, CancellationToken cancellationToken = default)
        {
            return await _dbSet.CountAsync(x => x.UserId == userId && !x.IsCompleted && !x.IsDeleted, cancellationToken);
        }
    }
}
