using TaskManagement.Application.DTOs;
using TaskManagement.Application.Responses;

namespace TaskManagement.Application.Interfaces
{
    public interface ITaskService
    {
        Task<PagedResponse<TaskDto>> GetAllAsync(TaskQuery query);
        Task<TaskDto?> GetByIdAsync(int id);
        Task<TaskDto> CreateAsync(CreateTaskDto createTaskDto, CancellationToken cancellationToken = default);
        Task<TaskDto?> UpdateAsync(int id, UpdateTaskDto updateTaskDto, CancellationToken cancellationToken = default);
        Task<bool> DeleteAsync(int id,CancellationToken cancellationToken = default);
        Task<string> LinqQueryExp();
        Task<object?> BasicQueryExp();
        Task<List<TaskDto>> ProjectionExp();
        Task<List<TaskDto>> FilteringSortingExp( TaskFilterQuery filter);
        Task<PagedResponse<TaskDto>> PaginationExp(TaskFilterQuery filter);

        Task<TaskDetailDto?> GetTaskWithoutIncludeAsync(int id);
        Task<TaskDetailDto?> GetTaskWithRelationsAsync(int id, bool includeUser, bool includeComments, bool includeTags);

        // Hafta 6 - Gün 4
        Task<object?> ThenIncludeExp(int id);
        Task<TaskDetailDto?> ExplicitLoadingExp(int id, bool loadUser, bool loadComments, bool loadTags);

        // Lazy Loading örneğinin metot sözleşmesi.
        Task<object?> LazyLoadingExp(int id);

        // Hafta 7 - Gün 1: N+1 problemini inceleme.
        Task<object> NPlusOneExp(bool optimized);

        // Hafta 7 - Gün 2: Projection optimizasyonu.
        Task<object> ProjectionPerformanceExp(bool optimized);

        // Hafta 7 - Gün 3: Single Query ve Split Query karşılaştırması.
        Task<object> SingleSplitQueryExp(bool splitQuery);

        // Hafta 7 - Gün 4: Compiled Query performans karşılaştırması.
        Task<object> CompiledQueryExp(int id, int repeatCount);

        // Hafta 7 - Gün 5: Toplu görev güncelleme.
        Task<int> BulkUpdateExp(int userId);

        // Hafta 8 - Gün 1: Transaction örneği.
        Task<object> TransactionExp(int userId, bool simulateError);

        // Hafta 8 - Gün 2: Optimistic Concurrency örneği.
        Task<object?> ConcurrencyExp(int id);

        // Hafta 8 - Gün 3: Raw SQL sorgulama örneği.
        Task<object> RawSqlExp(int userId, int method);

        // Hafta 8 - Gün 4: Raw SQL veri değiştirme işlemleri.
        Task<object> ExecuteSqlExp(int id, int operation);

        // Hafta 8 - Gün 5: Stored Procedure ile görevleri getirir.
        Task<List<TaskDto>> GetTasksByStoredProcedureExp(int userId);

        // Hafta 8 - Gün 5: Stored Procedure ile görev günceller.
        Task<int> UpdateTaskPriorityByStoredProcedureExp(int id, int priority);

        Task<bool> AssignTaskAsync(int taskId,int userId,CancellationToken cancellationToken = default);
    }
}
/*
 ITaskService, görev işlemlerinin sözleşmesini tanımlar.

 Bu interface'i uygulayan sınıflar, tanımlanan metotların
 implementasyonlarını sağlamak zorundadır.

 Interface'i kullanan sınıfların ise işlemlerin
 nasıl gerçekleştirildiğini bilmesine gerek yoktur.
*/