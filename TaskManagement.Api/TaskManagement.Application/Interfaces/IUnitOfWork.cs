using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TaskManagement.Application.Interfaces
{
     public interface IUnitOfWork
    {
        // Yapılan değişiklikleri veritabanına kaydeder.
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

        // Yeni transaction başlatır.
        Task BeginTransactionAsync(CancellationToken cancellationToken = default);

        // Transaction işlemlerini kalıcı hale getirir.
        Task CommitTransactionAsync(CancellationToken cancellationToken = default);

        // Transaction işlemlerini geri alır.
        Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
    }
}
