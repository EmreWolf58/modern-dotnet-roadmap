using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskManagement.Domain.Entities;

namespace TaskManagement.Application.Interfaces
{
    public interface ITaskRepository: IGenericRepository<TaskModel>
    {
        // Silinmemiş görevi ID değerine göre getirir.
        Task<TaskModel?> GetActiveByIdAsync(int id, bool tracking = false, CancellationToken cancellationToken = default);

        // Kullanıcının aktif ve tamamlanmamış görevlerini sayar.
        Task<int> CountActiveByUserIdAsync(int userId, CancellationToken cancellationToken = default);
    }
}
