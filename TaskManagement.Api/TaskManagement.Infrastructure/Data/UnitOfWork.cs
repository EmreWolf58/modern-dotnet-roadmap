using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Storage;
using TaskManagement.Application.Interfaces;

namespace TaskManagement.Infrastructure.Data
{
    public class UnitOfWork: IUnitOfWork, IAsyncDisposable
    {
        private readonly AppDbContext _context;
        private IDbContextTransaction? _transaction;

        public UnitOfWork(AppDbContext context)
        {
            _context = context;
        }

        // Değişiklikleri veritabanına kaydeder.
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken=default)
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }

        // Yeni transaction başlatır.
        public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_transaction is not null)
            {
                throw new InvalidOperationException();
            }
            _transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        }

        // Transaction işlemlerini onaylar.
        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            if(_transaction is null)
            {
                throw new InvalidOperationException("Aktif transaction bulunamadı.");
            }

            await _transaction.CommitAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        // Transaction işlemlerini geri alır.
        public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_transaction is null)
            {
                return;
            }

            try
            {
                await _transaction.RollbackAsync(cancellationToken);
            }
            finally
            {
                await _transaction.DisposeAsync();
                _transaction= null;
                _context.ChangeTracker.Clear();
            }
        }

        // Açık kalan transaction kaynaklarını temizler.
        public async ValueTask DisposeAsync()
        {
            if (_transaction is not null)
            {
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }
    }
}
