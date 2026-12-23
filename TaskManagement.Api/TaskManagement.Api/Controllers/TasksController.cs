using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaskManagement.Api.DTOS;
using TaskManagement.Api.Filters;
using TaskManagement.Api.Interfaces;
using TaskManagement.Api.ModelBinders;
using TaskManagement.Api.Responses;
using Microsoft.AspNetCore.OutputCaching;
using System.Text.Json;
using TaskManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Domain.Entities;
using TaskManagement.Api.Model;
using TaskManagement.Domain.Enums;
using TaskManagement.Application.Interfaces;
using TaskManagement.Application.DTOs;
using TaskManagement.Application.Responses;

namespace TaskManagement.Api.Controllers
{
    //[Authorize]
    [ApiController]
    [Route("api/[controller]")]
    [ServiceFilter(typeof(ActionLoggingFilter))]
    public class TasksController : ControllerBase
    {
        private readonly ITaskService _taskServices;
        private readonly ILogger<TasksController> _logger; //Bu Controller içinde log yazmak için bir logger kullanacağım.

        public TasksController(ITaskService taskService, ILogger<TasksController> logger)
        {
            _taskServices = taskService;
            _logger = logger;
        }

        [HttpGet]
        [EnableRateLimiting("fixed")]
        [ServiceFilter(typeof(FirstActionFilter), Order = 1)]//test için eklendi. Order ile filtrelerin hangi sırayla çalışacağını belirleyebilirim.
        [ServiceFilter(typeof(SecondActionFilter), Order = 2)]
        [OutputCache(PolicyName = "TasksPolicy")]
        public async Task<ActionResult<ApiResponse<PagedResponse<TaskDto>>>> GetAll([FromQuery] TaskQuery query)
        {
            _logger.LogInformation(
        "Task listesi istendi. Page: {Page}, PageSize: {PageSize}, " +
        "Search: {Search}, Completed: {Completed}, SortBy: {SortBy}, " +
        "Descending: {Descending}, IncludeDeleted: {IncludeDeleted}",
        query.Page,
        query.PageSize,
        query.Search,
        query.Completed,
        query.SortBy,
        query.Descending,
        query.IncludeDeleted
    );

            var result = await _taskServices.GetAllAsync(query);

            _logger.LogInformation(
        "{ListedTaskCount} adet task listelendi. " +
        "Filtreye uyan toplam task: {TotalCount}",
        result.Items.Count,
        result.TotalCount);

            var response = ApiResponse<PagedResponse<TaskDto>>.CreateSuccess(result, "Task listesi başarıyla getirildi.");

            return Ok(response);
        }

        [HttpGet("{id}")]
        [EnableRateLimiting("sliding")]
        public async Task<ActionResult<ApiResponse<TaskDto>>> GetById(int id)
        {
            _logger.LogInformation("Task detayı istendi. TaskId: {TaskId}", id);
            var task = await _taskServices.GetByIdAsync(id);

            if (task is null)
            {
                _logger.LogInformation("Task bulunamadı. TaskId: {TaskId}", id);
                var errorResponse = ApiResponse<TaskDto>.CreateFailure("Task bulunamadı.");
                return NotFound(errorResponse);
            }
            _logger.LogInformation("Task bulundu. TaskId: {TaskId}", id);
            var response = ApiResponse<TaskDto>.CreateSuccess(task, "Task başarıyla getirildi.");
            return Ok(response);
        }

        [HttpPost]
        [EnableRateLimiting("token")]
        public async Task<ActionResult<ApiResponse<TaskDto>>> Create(CreateTaskDto createTaskDto, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Yeni task oluşturma isteği geldi. Title: {Title}", createTaskDto.Title);

            var createdTask = await _taskServices.CreateAsync(createTaskDto, cancellationToken);

            _logger.LogInformation("Yeni task oluşturuldu. TaskId: {TaskId}", createdTask.Id);

            var response = ApiResponse<TaskDto>.CreateSuccess(createdTask, "Task başarıyla oluşturuldu.");


            return CreatedAtAction(nameof(GetById), new { id = createdTask.Id }, response);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<ApiResponse<TaskDto>>> Update(int id, UpdateTaskDto model, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Task güncelleme isteği geldi. TaskId: {TaskId}", id);

            var result = await _taskServices.UpdateAsync(id, model, cancellationToken);

            if (result is null)
            {
                _logger.LogInformation("Task güncellenemedi çünkü bulunamadı. TaskId: {TaskId}", id);
                return NotFound("Güncellenicek task bulunamadı.");
            }
            _logger.LogInformation("Task Güncellendi. TaskId: {TaskId}", id);
            var response = ApiResponse<TaskDto>.CreateSuccess(result, "Task başarıyla güncellendi.");

            return Ok(response); //HTTP 200 OK döndürür.
        }

        [ServiceFilter(typeof(ResultLoggingFilter))]// test için eklendi.
        [HttpDelete("{id}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(int id, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Task silme isteği geldi. TaskId: {TaskId}", id);
            var result = await _taskServices.DeleteAsync(id, cancellationToken);

            if (!result)
            {
                _logger.LogInformation("Task silinemedi çünkü bulunamadı. TaskId: {TaskId}", id);
                var errorResponse = ApiResponse<object>.CreateFailure("Silinecek task bulunamadı.");
                return NotFound(errorResponse);
            }
            _logger.LogInformation("Task silindi. TaskId: {TaskId}", id);
            var response = ApiResponse<object>.CreateSuccess(null, "Task başarıyla silindi.");
            return Ok(response);
        }

        [ServiceFilter(typeof(TestExceptionFilter))] //test için eklendi.
        [HttpGet("exception-test")]
        public IActionResult ExceptionTest()
        {
            throw new Exception("Test exception");
        }

        [HttpPost("{id}/binding-test")]
        public IActionResult BindingTest([FromRoute] int id, [FromQuery] bool notify, [FromHeader (Name = "X-Client-Id")] string clientId, [FromBody] CreateTaskDto model)
        {
            return Ok(new
            {
                Id=id,
                Notify = notify,
                ClientId = clientId,
                Title = model.Title
            });
        }

        [HttpGet("custom-filter")]
        public IActionResult CustomFilter( [ModelBinder(BinderType = typeof(TaskFilterModelBinder))] TaskFilter filter)
        {
            return Ok(new
            {
                filter.Status,
                filter.Date
            });
        }

        [HttpGet("concurrency-test")]
        [EnableRateLimiting("concurrency")]
        public async Task<IActionResult> ConcurrencyTest()
        {
            await Task.Delay(5000);

            return Ok("İşlem tamamlandı.");
        }

        [HttpGet("serializer-test")]
        public async Task<IActionResult> SerializerTest()
        {
            var task = new
            {
                Id = 1,
                Title = "ASP.NET Core",
                Completed = false
            };

            var json = JsonSerializer.Serialize(task); //serilize: jsona döndürür.

            var DeseriJson = JsonSerializer.Deserialize<TaskDto>(json); //deserilize: jsonu tekrar objeye döndürür.

            return Ok(json);
        }

        [HttpGet("json-options-test")]
        public IActionResult JsonOptionsTest()
        {
            var data = new
            {
                Id = 1,
                TaskName = "ASP.NET Core öğren",
                Description = (string?)null,
                Priority = TaskEnum.High
            };
            return Ok(data);
        }

        [HttpGet("linq-query-exp")]
        public async Task<IActionResult> LinqExample()
        {
            var result = await _taskServices.LinqQueryExp();
            return Ok(result);
        }

        [HttpGet("basic-query-example")]
        public async Task<IActionResult> BasicQueryExample()
        {
            var result = await _taskServices.BasicQueryExp();
            return Ok(result);
        }

        [HttpGet("projection-example")]
        public async Task<IActionResult> ProjectionExample()
        {
            var result = await _taskServices.ProjectionExp();
            return Ok(result);
        }

        [HttpGet("filtering-sorting-example")]
        public async Task<IActionResult> FilteringSortingExample([FromQuery] TaskFilterQuery filter)
        {
            var result = await _taskServices.FilteringSortingExp(filter);
            return Ok(result);
        }

        [HttpGet("pagination-example")]
        public async Task<IActionResult> PaginationExample([FromQuery] TaskFilterQuery filter)
        {
            var result = await _taskServices.PaginationExp(filter);
            return Ok(result);
        }

        // Include kullanılmadan Task detayını getirir.
        [HttpGet("{id}/without-include")]
        public async Task<ActionResult<ApiResponse<TaskDetailDto>>> GetTaskWithoutInclude(int id)
        {
            var result = await _taskServices.GetTaskWithoutIncludeAsync(id);

            if (result is  null)
            {
                return NotFound(ApiResponse<TaskDetailDto>.CreateFailure("Task bulunamadı"));
            }

            return Ok(ApiResponse<TaskDetailDto>.CreateSuccess(result, "Task başarıyla getirildi."));
        }

        // Hafta 6 - Gün 3
        // İstenen ilişkileri query parametrelerine göre yükler.
        [HttpGet("{id}/with-relations")]
        public async Task<ActionResult<ApiResponse<TaskDetailDto>>> GetTaskWithRelations(int id, [FromQuery] bool includeUser = false, [FromQuery] bool includeComments = false, [FromQuery] bool includeTags = false)
        {
            // Query parametrelerini servis katmanına gönderiyoruz.
            var result = await _taskServices.GetTaskWithRelationsAsync(id,includeUser,includeComments,includeTags);

            if (result is null)
            {
                return NotFound(ApiResponse<TaskDetailDto>.CreateFailure("Task bulunamadı"));
            }

            return Ok(ApiResponse<TaskDetailDto>.CreateSuccess(result, "Task başarıyla getirildi."));
        }

        // ThenInclude örneği.
        [HttpGet("{id}/then-include-example")]
        public async Task<IActionResult> ThenIncludeExample(int id)
        {
            var result = await _taskServices.ThenIncludeExp(id);

            if (result is null)
            {
                return NotFound();
            }
            return Ok(result);
        }

        // Explicit Loading örneği.
        [HttpGet("{id}/explicit-loading-example")]
        public async Task<IActionResult> ExplicitLoadingExample(int id, [FromQuery] bool loadUser = false, [FromQuery] bool loadComments = false, [FromQuery] bool loadTags = false)
        {
            var result = await _taskServices.ExplicitLoadingExp(id, loadUser, loadComments, loadTags);

            if (result is null)
            {
                return NotFound();
            }
            return Ok(result);
        }


        [HttpGet("{id}/lazy-loading-example")] // Lazy Loading test endpoint'ini tanımlar.
        public async Task<IActionResult> LazyLoadingExample(int id)
        {
            var result = await _taskServices.LazyLoadingExp(id);

            if (result is null)// Görev bulunamadıysa kontrol eder.
            {
                return NotFound();
            }
            return Ok(result); // Deney sonucunu HTTP 200 ile döndürür.
        }


        // N+1 problemi ve optimize edilmiş sorgu örneği.
        [HttpGet("n-plus-one-example")]
        public async Task<IActionResult> NPlusOneExample([FromQuery] bool optimized = false)
        {
            // Seçilen sorgu yöntemini servis katmanına gönderir.
            var result = await _taskServices.NPlusOneExp(optimized);

            // Deney sonucunu HTTP 200 ile döndürür.
            return Ok(result);
        }

        // Projection performans karşılaştırması.
        [HttpGet("projection-performance-example")]
        public async Task<IActionResult> ProjectionPerformanceExample([FromQuery] bool optimized = false)
        {
            var result = await _taskServices.ProjectionPerformanceExp(optimized);  // Seçilen yöntemi çalıştırır.

            return Ok(result); // Deney sonucunu HTTP 200 ile döndürür.
        }

        // Single Query ve Split Query karşılaştırma endpoint'i.
        [HttpGet("single-split-query-example")]
        public async Task<IActionResult> SingleSplitQueryExample([FromQuery] bool splitQuery = false)
        {
            var result = await _taskServices.SingleSplitQueryExp(splitQuery); // Seçilen yöntemi çalıştırır.
            return Ok(result);
        }

        // Compiled Query performans karşılaştırma endpoint'i.
        [HttpGet("compiled-query-example")]
        public async Task<IActionResult> CompiledQueryExample([FromQuery] int id =1, [FromQuery] int repeatCount = 100)
        {
            var result = await _taskServices.CompiledQueryExp(id, repeatCount);
            return Ok(result);
        }

        // Toplu güncelleme endpoint'i.
        [HttpPut("bulk-update-example")]
        public async Task<IActionResult> BulkUpdateExample(int userId)
        {
            var affectedRows = await _taskServices.BulkUpdateExp(userId);

            return Ok(new { AffectedRows = affectedRows});
        }

        // Hafta 8 - Gün 1: Transaction test endpoint'i.
        [HttpPost("transaction-example")]
        public async Task<IActionResult> TransactionExample([FromQuery] int userId,[FromQuery] bool simulateError = false)
        {
            // Transaction örneğini çalıştırır.
            var result = await _taskServices.TransactionExp(userId, simulateError);

            return Ok(result);
        }

        // Hafta 8 - Gün 2: Concurrency test endpoint'i.
        [HttpPut("{id}/concurrency-example")]
        public async Task<IActionResult> ConcurrencyExample(int id)
        {
            var result = await _taskServices.ConcurrencyExp(id);

            if (result is null)
            {
                return NotFound();
            }

            return Ok(result);
        }

        // Hafta 8 - Gün 3: Raw SQL test endpoint'i.
        [HttpGet("raw-sql-example")]
        public async Task<IActionResult> RawSqlExample([FromQuery] int userId, [FromQuery] int method = 1)
        {
            // Geçersiz yöntem seçilmesini engeller.
            if (method < 1 || method > 3)
            {
                return BadRequest("Method değeri 1,2 veya 3 olmalıdır.");
            }

            // Seçilen SQL sorgulama yöntemini çalıştırır.
            var result = await _taskServices.RawSqlExp(userId,method);

            return Ok(result);
        }


        // Hafta 8 - Gün 4: ExecuteSql test endpoint'i.
        [HttpPost("execute-sql-example")]
        public async Task<IActionResult> ExecuteSqlExample([FromQuery] int id, [FromQuery] int operation = 1)
        {
            // Geçersiz işlem seçilmesini engeller.
            if (operation < 1 || operation > 3)
            {
                return BadRequest("Operation değeri 1, 2 veya 3 olmalıdır.");
            }

            // Seçilen SQL işlemini çalıştırır.
            var result = await _taskServices.ExecuteSqlExp(id, operation);

            return Ok(result);
        }

        // Hafta 8 - Gün 5: Stored Procedure sorgulama endpoint'i.
        [HttpGet("stored-procedure-example")]
        public async Task<IActionResult> StoredProcedureExample(int userId)
        {
            // Kullanıcının görevlerini Stored Procedure üzerinden getirir.
            var result = await _taskServices
                .GetTasksByStoredProcedureExp(userId);

            return Ok(result);
        }

        // Hafta 8 - Gün 5: Stored Procedure güncelleme endpoint'i.
        [HttpPut("{id}/stored-procedure-example")]
        public async Task<IActionResult> UpdateStoredProcedureExample(int id, [FromQuery] int priority)
        {
            // Stored Procedure üzerinden görevi günceller.
            var affectedRows = await _taskServices.UpdateTaskPriorityByStoredProcedureExp(id, priority);

            if (affectedRows == 0)
            {
                return NotFound("Güncellenecek görev bulunamadı.");
            }

            return Ok(new
            {
                Success = true,
                AffectedRows = affectedRows
            });
        }

        [HttpPatch("{taskId}/assign/{userId}")]
        public async Task<IActionResult> AssingTask(int taskId, int userId, CancellationToken cancellationToken)
        {
            var result = await _taskServices.AssignTaskAsync(taskId, userId, cancellationToken);

            if (!result)
            {
                return NotFound("Görev veya kullanıcı bulunamadı.");
            }

            return NoContent();
        }
    }
}
