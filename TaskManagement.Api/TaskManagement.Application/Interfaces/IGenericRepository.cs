using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskManagement.Domain.Common;

namespace TaskManagement.Application.Interfaces
{
    public interface IGenericRepository<T> where T : BaseEntity
    {
        // ID değerine göre kayıt getirir.
        Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        // Tüm kayıtları getirir.
        Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);

        // Yeni kayıt eklenmek üzere işaretler.
        Task AddAsync(T entity, CancellationToken cancellationToken = default);

        // Kaydı güncellenmek üzere işaretler.
        void Update(T entity);

        // Kaydı silinmek üzere işaretler.
        void Delete(T entity);
    }
}
