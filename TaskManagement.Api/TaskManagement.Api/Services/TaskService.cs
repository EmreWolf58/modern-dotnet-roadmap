using Microsoft.AspNetCore.Mvc.ViewFeatures;
using TaskManagement.Application.DTOs;
using TaskManagement.Domain.Entities;
using TaskManagement.Application.Interfaces;
using Microsoft.Extensions.Options;
using TaskManagement.Api.Settings;
using AutoMapper;
using TaskManagement.Api.Events;
using TaskManagement.Application.Responses;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Infrastructure.Data;
using AutoMapper.QueryableExtensions;
using System.Diagnostics; // Stopwatch ile süre ölçmemizi sağlar.
using TaskManagement.Domain.Services;

namespace TaskManagement.Api.Services
{
    public class TaskService: ITaskService
    {
        private readonly IMapper _mapper;
        private readonly ApplicationSettings _settings;
        private readonly TaskEventPublisher _taskEventPublisher;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger _logger;
        private readonly IOutputCacheStore _outputCacheStore;
        private readonly HashSet<string> _taskCacheKeys = new();
        private readonly object _cacheLock = new();
        private readonly AppDbContext _context;
        private readonly ICurrentUserService _currentUserService;
        private readonly TaskAssignmentService _taskAssignmentService;

        // Hafta 7 - Gün 4: Senkron derlenmiş sorgu.
        private static readonly Func<AppDbContext, int, TaskModel?> //iki parametre alan ve bir TaskModel döndüren bir delegate oluşturduk.
            _compiledGetTaskById = EF.CompileQuery( //EF.CompileQuery(...) : İçerisine verdiğimiz LINQ sorgusunu derlenmiş sorgu olarak hazırlar.
                (AppDbContext context, int id) => context.Tasks
                    .AsNoTracking() // Entity takibini kapatır.
                    .FirstOrDefault(x => x.Id == id && !x.IsDeleted)
            ); //Nasıl kullanılır? : var task = _compiledGetTaskById(_context, 1); , Farklı parametrelerle aynı derlenmiş sorguyu çalıştırabiliriz.

        // Hafta 7 - Gün 4: Asenkron derlenmiş sorgu.
        private static readonly Func<AppDbContext, int, Task<TaskModel?>>
            _compiledGetTaskByIdAsync = EF.CompileAsyncQuery(
                (AppDbContext context, int id) => context.Tasks
                .AsNoTracking()
                .FirstOrDefault(x => x.Id == id && !x.IsDeleted)
            ); //Nasıl kullanılır? : var task = await _compiledGetTaskByIdAsync(_context, 1);

        private readonly ITaskRepository _taskRepository;
        private readonly IUserRepository _userRepository;
        private readonly IUnitOfWork _unitOfWork;

        public TaskService(IOptions<ApplicationSettings> settings, IMapper mapper, TaskEventPublisher taskEventPublisher, IMemoryCache memoryCache, ILogger<TaskService> logger, IOutputCacheStore outputCacheStore, AppDbContext context, ICurrentUserService currentUserService, TaskAssignmentService taskAssignmentService, ITaskRepository taskRepository, IUserRepository userRepository, IUnitOfWork unitOfWork)
        {
            _settings = settings.Value;
            _mapper = mapper;
            _taskEventPublisher = taskEventPublisher;
            _memoryCache = memoryCache;
            _logger = logger;
            _outputCacheStore = outputCacheStore;
            _context = context;
            _currentUserService = currentUserService;
            _taskAssignmentService = taskAssignmentService;

            _taskRepository = taskRepository;
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
        }

        public async Task<PagedResponse<TaskDto>> GetAllAsync (TaskQuery query)
        {
            var cacheKey = $"tasks_{query.Search}_{query.Completed}_{query.SortBy}_{query.Descending}_{query.Page}_{query.PageSize}_{query.IncludeDeleted}";

            if (_memoryCache.TryGetValue(cacheKey, out PagedResponse<TaskDto>? cachedResponse)) //cacheye bakıyo varsa yolluyor hiç alta bakmadan bu bir cache hit.
            {
                _logger.LogInformation("CACHE HIT: {CacheKey}", cacheKey);
                return cachedResponse!;
            }

            IQueryable<TaskModel> filteredTasks = _context.Tasks;

            if (!query.IncludeDeleted)
            {
                filteredTasks = filteredTasks.Where(task => !task.IsDeleted);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filteredTasks = filteredTasks.Where(task => task.Title.Contains(query.Search) || task.Description.Contains(query.Search));
            }

            if (query.Completed.HasValue)
            {
                filteredTasks = filteredTasks.Where(task =>
                    task.IsCompleted == query.Completed.Value
                );
            }

            filteredTasks = query.SortBy.ToLowerInvariant() switch
            {
                "title" => query.Descending
                    ? filteredTasks.OrderByDescending(task => task.Title)
                    : filteredTasks.OrderBy(task => task.Title),

                "createddate" => query.Descending
                    ? filteredTasks.OrderByDescending(task => task.CreatedDate)
                    : filteredTasks.OrderBy(task => task.CreatedDate),

                "id" => query.Descending
                    ? filteredTasks.OrderByDescending(task => task.Id)
                    : filteredTasks.OrderBy(task => task.Id),

                _ => filteredTasks.OrderBy(task => task.Id)
            };

            var totalCount = await filteredTasks.CountAsync();

            var pagedTasks = await filteredTasks
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .AsNoTracking() // AsNoTracking ile sorgu sonucu dönen entityler context tarafından takip edilmez. Bu sayede performans artışı sağlanır.
                .ToListAsync();

            var taskDtos = _mapper.Map<List<TaskDto>>(pagedTasks);

            var totalPages = (int)Math.Ceiling(
                totalCount / (double)query.PageSize
            );

            var response = new PagedResponse<TaskDto>
            {
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                Items = taskDtos
            };
            _logger.LogInformation("CACHE MISS: {CacheKey}", cacheKey);
            //var cacheOptions = new MemoryCacheEntryOptions // cacheye bir süre ekledik. Absolute Expiration 30 saniye cachede tut demek
            //{
            //    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30)
            //};

            //var cacheOptions = new MemoryCacheEntryOptions
            //{
            //    SlidingExpiration= TimeSpan.FromSeconds(10) // sliding expiration cachedeki itemin son erişiminden itibaren 30 saniye boyunca cachede kalmasını sağlar.
            //                                                // 30 saniye boyunca erişilmezse cacheden silinir.
            //                                                //eğer erişilirse 10 saniye devam eder.
            //};

            var cacheOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30),
                SlidingExpiration = TimeSpan.FromSeconds(10)
                /*
                Bu durumda iki kuralımız var:
                Absolute → maksimum 30 saniye
                Sliding → 10 saniye hiç kullanılmazsa sil
                Hangisi önce gerçekleşirse cache expire olur.
                */
            };
            _memoryCache.Set(cacheKey, response, cacheOptions); // süresiz cacheye ekler (cacheOptions olmadan varsa değişebilir durum.)

            _taskCacheKeys.Add(cacheKey);

            

            return response;
        }

        public async Task<TaskDto?> GetByIdAsync(int id)
        {
            var task = await _taskRepository.GetActiveByIdAsync(id);

            if (task is null)
            {
                return null;
            }

            return _mapper.Map<TaskDto>(task);
        }

        public async Task<TaskDto> CreateAsync(CreateTaskDto createTaskDto, CancellationToken cancellationToken = default)
        {
            var task = _mapper.Map<TaskModel>(createTaskDto);

            task.CreatedDate = DateTime.Now;
            task.AssingTo(_currentUserService.UserId);

            //// Repository üzerinden yeni görev ekler.
            await _taskRepository.AddAsync(task, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            await ClearTaskCacheAsync(cancellationToken); // Yeni bir task oluşturulduğunda cache'i temizle

            _taskEventPublisher.PublishTaskCreated(task.Title);

            return _mapper.Map<TaskDto>(task);
        }

        public async Task<TaskDto?> UpdateAsync(int id, UpdateTaskDto updateTaskDto, CancellationToken cancellationToken = default)
        {
            var task = await _taskRepository.GetActiveByIdAsync(id, tracking: true, cancellationToken: cancellationToken);

            if (task is null)
                return null;

            _mapper.Map(updateTaskDto, task);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await ClearTaskCacheAsync(cancellationToken); // Task güncellendiğinde cache'i Stemizle
            return _mapper.Map<TaskDto>(task);
        }

        public async Task<bool> DeleteAsync (int id, CancellationToken cancellationToken = default)
        {
            var task = await _taskRepository.GetActiveByIdAsync(id, tracking: true, cancellationToken: cancellationToken);

            if (task is null)
                return false;

            // Soft Delete işlemi.
            task.IsDeleted = true;
            task.DeletedDate = DateTime.Now;

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await ClearTaskCacheAsync(cancellationToken); // Task silindiğinde cache'i temizle
            return true;
        }

        public static string GetTaskStatus(TaskModel task)
        {
            return task switch
            {
                {IsCompleted: true } => "Tamamlandı", //{IsCompleted: true } burası property pattern örneğidir.TaskModel nesnesinin IsCompleted değeri true ise anlamına gelir.
                { IsCompleted:false } => "Devam Ediyor"
            };
        }

        private static string GetTaskCountStatus(int taskCount) //Relational Pattern örneği
        {
            return taskCount switch
            {
                0 => "Hiç task yok",
                1 => "Bir task var",
                >= 2 and <= 5 => "Az sayıda task var",
                > 5 => "Çok sayıda task var",
                _ => "Geçersiz değer"
            };
        }

        private async Task ClearTaskCacheAsync(CancellationToken cancellationToken = default)
        {
            lock (_cacheLock)
            {
                foreach (var cacheKey in _taskCacheKeys)
                {
                    _memoryCache.Remove(cacheKey);
                }
                _taskCacheKeys.Clear();
            }

            await _outputCacheStore.EvictByTagAsync("tasks", cancellationToken);

            _logger.LogInformation("TASK CACHE INVALIDATED: Memory + Output");
        }

        public async Task<string> LinqQueryExp()
        {
            //IQueryable<TaskModel> query = _context.Tasks;//Sorgu oluşturuldu. SQL çalışmadı.
            //query = query.Where(x => x.Id > 1);//Sorguya ilk koşul eklendi. SQL çalışmadı.
            //query = query.Where(x => x.UserId == 1);//Sorguya ikinci koşul eklendi. SQL çalışmadı.
            //var tasks = await query.ToListAsync(); //Sorgu SQL Server'a gönderildi.
            /*
             Oluşan yaklaşık SQL:
                SELECT *
                FROM Tasks
                WHERE Id > 1 AND UserId = 1
             */


            //yeni örnek
            int? userId = 1;
            IQueryable<TaskModel> query = _context.Tasks;

            if (userId.HasValue)
            {
                query = query.Where(x => x.UserId ==userId.Value);
            }

            var tasks = await query.ToListAsync(); //Sorgu SQL Server'a gönderildi.


            return $"Toplam görev sayısı: {tasks.Count}";
        }

        public async Task<object?> BasicQueryExp()
        {
            // Ortak sorguyu oluşturuyoruz.
            IQueryable<TaskModel> query = _context.Tasks
                .Where(x => !x.IsDeleted);

            // Tamamlanmış görevleri getiriyoruz.
            var completedTasks = await query
                .Where(x => x.IsCompleted)
                .ToListAsync();

            // Tamamlanmış görev var mı?
            var hasCompletedTask = await query
                .AnyAsync(x => x.IsCompleted);

            // Toplam görev sayısı.
            var totalCount = await query.CountAsync();

            // Tamamlanmış görev sayısı.
            var completedCount = await query
                .CountAsync(x => x.IsCompleted);

            // ID değeri 1 olan görevi getir.
            var firstTask = await query
                .FirstOrDefaultAsync(x => x.Id == 1);

            return new
            {
                CompletedTasks = completedTasks,
                HasCompletedTask = hasCompletedTask,
                TotalCount = totalCount,
                CompletedCount = completedCount,
                FirstTask = firstTask
            };
        }

        public async Task<List<TaskDto>> ProjectionExp()
        {
            //tek bir property seçmek için Select kullanılır. Bu örnekte sadece Title propertysi seçildi.
            //var tasks = await _context.Tasks
            //    .Select(x => x.Title)
            //    .ToListAsync();

            //birden fazla property seçmek için Select kullanılır.
            var tasks = await _context.Tasks
                .Where(x => !x.IsDeleted)
                .ProjectTo<TaskDto>(_mapper.ConfigurationProvider)
                .ToListAsync();

            return tasks;
        }

        public async Task<List<TaskDto>> FilteringSortingExp( TaskFilterQuery filter)
        {
            //var tasks = await _context.Tasks
            //    .Where(x => !x.IsDeleted)
            //    .Where(x => x.IsCompleted)
            //    .Where(x => x.Title.Contains("ASP.NET")) //Bir görev başlığının içerisinde belirli bir kelimenin bulunup bulunmadığını kontrol edebiliriz. (sql de like gibi)
            //    .ProjectTo<TaskDto>(_mapper.ConfigurationProvider)
            //    .ToListAsync();

            ////.Where(x => x.Title.StartsWith("Learn")) // ile başlayanları getirir.
            ////.Where(x => x.Title.EndsWith("Core")) // ile bitenleri getirir.
            

            //burdada dinamik filtreleme yapabiliriz. IQueryable ile

            IQueryable<TaskModel> query = _context.Tasks;
            query = query.Where(x => !x.IsDeleted);

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                query = query.Where(x => x.Title.Contains(filter.Search) || x.Description.Contains(filter.Search));
            }

            if (filter.Completed.HasValue)
            {
                query = query.Where(x => x.UserId == filter.UserId.GetValueOrDefault());
            }

            //dinamik sıralama
            query = filter.SortBy.ToLowerInvariant() switch
            {
                "title" => filter.Descending ? query.OrderByDescending(x => x.Title) : query.OrderBy(x => x.Title),
                "createddate" => filter.Descending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                "id" => filter.Descending ? query.OrderByDescending(x => x.Id) : query.OrderBy(x => x.Id),
                _ => query.OrderBy(x => x.Id)
            };


            var tasks = await query
                .ProjectTo<TaskDto>(_mapper.ConfigurationProvider)
                .ToListAsync();

            return tasks;
        }

        public async Task<PagedResponse<TaskDto>> PaginationExp(TaskFilterQuery filter)
        {
            // 1. Pagination parametrelerini kontrol et.
            int page = Math.Clamp(filter.Page, 1,1000000);
            int pageSize = Math.Clamp(filter.PageSize, 1, 100);

            // 2. Temel sorguyu oluştur.
            //Toplam kayıt sayısını almak için CountAsync kullanıcaz.
            IQueryable<TaskModel> query = _context.Tasks.Where(x => !x.IsDeleted);

            // 3. Filtering
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                query = query.Where(x => x.Title.Contains(filter.Search) || x.Description.Contains(filter.Search));
            }
            if (filter.Completed.HasValue)
            {
                query = query.Where(x => x.IsCompleted == filter.Completed.Value);
            }
            if (filter.UserId.HasValue)
            {
                query = query.Where(x => x.UserId == filter.UserId.GetValueOrDefault());
            }

            // 4. Filtreye uygun toplam kayıt sayısı.
            var totalCount = await query.CountAsync();

            //5.sorting
            query = filter.SortBy?.ToLowerInvariant() switch
            {
                "title" =>filter.Descending ? query.OrderByDescending(x => x.Title).ThenBy(x => x.Id): query.OrderBy(x => x.Title).ThenBy(x => x.Id),
                "createddate"=> filter.Descending ? query.OrderByDescending(x => x.CreatedDate).ThenBy(x => x.Id) : query.OrderBy(x => x.CreatedDate).ThenBy(x => x.Id),
                "id" => filter.Descending ? query.OrderByDescending(x => x.Id) : query.OrderBy(x => x.Id),
                _ => query.OrderBy(x => x.Id)
            };

            // 6. Pagination + DTO Projection
            var tasks = await _context.Tasks
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.Id)
                .Skip((page - 1) * pageSize)//ilk 3 kaydı atla demek bu
                .Take(pageSize)//sorgudan en fazla kaç kayıt getirileceğini belirler.
                .ProjectTo<TaskDto>(_mapper.ConfigurationProvider)
                .ToListAsync();


            // 7. Toplam sayfa sayısı.
            var totalPAges = (int)Math.Ceiling(totalCount / (double)pageSize);


            // 8. Response
            return new PagedResponse<TaskDto>
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPAges,
                Items = tasks
            };
        }

        public async Task ChangeTrackerExp()
        {
            var task = await _context.Tasks
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id ==1);

            if (task == null)
            {
                return;
            }

            Console.WriteLine(_context.Entry(task).State);

            task.ChangeTitle("No Tracking Test");

            Console.WriteLine(_context.Entry(task).State);

            var affected = await _context.SaveChangesAsync();

            Console.WriteLine($"Affected: {affected}");
        }

        // Hafta 6 - Gün 3
        // Include kullanılmadığında navigation property'lerin
        // yüklenip yüklenmediğini gözlemlemek için oluşturuldu.
        public async Task<TaskDetailDto?> GetTaskWithoutIncludeAsync(int id)
        {
            // Sadece Task entity'sini getiriyoruz.
            // İlişkili verilerin yüklenmesini istemiyoruz.
            var task = await _context.Tasks
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            // Task bulunamadıysa null dönüyoruz.
            if (task is null)
            {
                return null;
            }

            // Entity'yi ilişkili verileri de destekleyen DTO'ya
            // dönüştürerek sonucu gözlemliyoruz.
            return _mapper.Map<TaskDetailDto>(task);
        }

        // Hafta 6 - Gün 3
        // Eager Loading ile istenen ilişkili verileri
        // dinamik olarak yüklemek için oluşturuldu.
        public async Task<TaskDetailDto?> GetTaskWithRelationsAsync(int id, bool includeUser, bool includeComments, bool includeTags)
        {
            // Temel sorguyu oluşturuyoruz.
            // Henüz SQL Server'a sorgu gönderilmedi.
            IQueryable<TaskModel> query = _context.Tasks
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            // Kullanıcı bilgileri isteniyorsa
            // User navigation property'sini sorguya dahil et
            if (includeUser)
            {
                query = query.Include(x => x.User);
            }

            // Yorumlar isteniyorsa Comments koleksiyonunu yükle.
            if (includeComments)
            {
                query = query.Include(x => x.Comments);
            }

            // Etiketler isteniyorsa Tags koleksiyonunu yükle.
            if (includeTags)
            {
                query = query.Include(x => x.Tags);
            }

            // Sorgu burada SQL Server'a gönderilir.
            var task = await query.FirstOrDefaultAsync(x => x.Id == id);

            if (task is null)
            {
                return null;
            }

            // Yüklenen entity ve ilişkilerini DTO'ya dönüştür.
            return _mapper.Map<TaskDetailDto>(task);
        }

        // Hafta 6 - Gün 4: ThenInclude
        // Task üzerinden User'a, User üzerinden Profile'a ulaşır.
        public async Task<object?> ThenIncludeExp(int id)
        {
            var task = await _context.Tasks
                .AsNoTracking()
                .Include(x => x.User)
                .ThenInclude(x => x.Profile)
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (task is null)
            {
                return null;
            }

            // Döngüsel JSON referanslarını önlemek için
            // sadece ihtiyacımız olan bilgileri dönüyoruz.
            return new
            {
                task.Id,
                task.Title,
                User = new
                {
                    task.User.Id,
                    task.User.Username,
                    ProfileLoaded = task.User.Profile != null
                }
            };

        }

        // Hafta 6 - Gün 4: Explicit Loading
        // İlişkili verileri ihtiyaç duyulduğunda manuel yükler.
        public async Task<TaskDetailDto?> ExplicitLoadingExp(int id, bool loadUser, bool loadComments, bool loadTags)
        {
            // Önce sadece Task entity'sini getiriyoruz.
            var task = await _context.Tasks
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (task is null)
            {
                return null;
            }

            // Tekil navigation property'yi yükle.
            if (loadUser)
            {
                await _context.Entry(task)
                    .Reference(x => x.User)
                    .LoadAsync();
            }

            // Yorum koleksiyonunu yükle.
            if (loadComments)
            {
                await _context.Entry(task)
                    .Collection(x => x.Comments)
                    .LoadAsync();
            }

            // Etiket koleksiyonunu yükle.
            if (loadTags)
            {
                await _context.Entry(task)
                    .Collection(x => x.Tags)
                    .LoadAsync();
            }

            return _mapper.Map<TaskDetailDto>(task);
        }

        // Hafta 6 - Gün 5: Lazy Loading örneği.
        public async Task<object?> LazyLoadingExp(int id)
        {
            var task = await _context.Tasks
                .AsNoTracking()// Entity'nin context tarafından takip edilmesini sağlar.
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);// İlgili görevi getirir.

            if (task is null)// Görevin bulunup bulunmadığını kontrol eder.
            {
                return null;
            }

            var reference = _context.Entry(task)
                .Reference(x => x.User);// User ilişkisine ait EF Core bilgilerine erişir.
            bool before = reference.IsLoaded;// User yüklenmeden önceki durumu alır.
            var username = task.User.Username;// User bilgisi otomatik olarak yüklenir.
            bool after = reference.IsLoaded;// User yüklendikten sonraki durumu alır.
            var commentCount = task.Comments.Count;// Comments koleksiyonunu otomatik yükler.
            var tagCount = task.Tags.Count;// Tags koleksiyonunu otomatik yükler.

            return new
            {
                task.Id,
                task.Title,
                Username = username,
                CommentCount = commentCount,
                TagCount = tagCount,
                BeforeLoaded = before,
                AfterLoaded = after
            };

        }

        // Hafta 7 - Gün 1: N+1 problemi ve SQL analizi.
        public async Task<object> NPlusOneExp(bool optimized)
        {
            // Silinmemiş görevleri getirecek sorguyu oluşturur.
            IQueryable<TaskModel> query = _context.Tasks
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            // Optimize edilmiş sorguda yorumları da yükler.
            if (optimized)
            {
                query = query.Include(x => x.Comments).AsSingleQuery(); // AsSingleQuery ile tek bir SQL sorgusu oluşturur.
            }

            // EF Core'un ürettiği SQL sorgusunu alır.
            var sql = query.ToQueryString();

            // Üretilen SQL sorgusunu loglar.
            _logger.LogInformation("Generated SQL: {Sql}", sql);


            // Sorguyu çalıştırarak görevleri getirir.
            var tasks = await query.ToListAsync();

            // Görevlerin bilgilerini tutacak listeyi oluşturur.
            var result = new List<object>();

            foreach (var task in tasks)
            {
                // Include yoksa Lazy Loading ile ek sorgu oluşur.
                var commentCount = optimized ? task.Comments.Count // Include ile yüklenen yorumları sayar.
                    : await _context.Comments
                    .CountAsync(x =>x.TaskId == task.Id); // Her görev için ayrı SQL sorgusu gönderir.

                // Görev bilgilerini sonuç listesine ekler.
                result.Add(new
                {
                    task.Id,
                    task.Title,
                    CommentCount = commentCount
                });
            }

            //Deneyin sonucunu ve üretilen SQL'i döndürür.
            return new
            {
                Optimized = optimized,
                TaskCount = tasks.Count,
                GeneratedSql = sql,
                Tasks = result
            };
        }

        // Hafta 7 - Gün 2: Include ve Projection karşılaştırması.
        public async Task<object> ProjectionPerformanceExp (bool optimized)
        {
            var query = _context.Tasks
                .AsNoTracking() // Entity takibini kapatır.
                .Where(x => !x.IsDeleted); // Silinmemiş görevleri seçer.

            if (optimized)
            {
                var projectedQuery = query.Select(x => new
                {
                    x.Title,
                    UserName = x.User.Username,
                    CommentCount = x.Comments.Count
                });

                var sql = projectedQuery.ToQueryString(); // sql sorgusunu alır.

                var result = await projectedQuery.ToListAsync(); // Sorguyu çalıştırır.

                return new
                {
                    Optimized = true,
                    GeneratedSql = sql,
                    Tasks = result
                };
            }

            var includeQuery = query
                .Include(x => x.User)// Kullanıcı entity'sini yükler.
                .Include(x => x.Comments);// Tüm yorumları yükler.

            var includeSql = includeQuery.ToQueryString(); // SQL'i alır.

            var tasks = await includeQuery.ToListAsync(); // Sorguyu çalıştırır.

            var includeResult = tasks.Select(x => new
            {
                x.Title,
                Username = x.User.Username,
                CommentCount = x.Comments.Count
            }).ToList();

            return new
            {
                Optimized = false,
                GeneratedSql = includeSql,
                Tasks = includeResult
            };
        }

        // Hafta 7 - Gün 3: Single Query ve Split Query.
        public async Task<object> SingleSplitQueryExp(bool splitQuery)
        {
            var query = _context.Tasks
                .AsNoTracking() // Entity takibini kapatır
                .Where(x => !x.IsDeleted)// Silinmemiş görevleri seçer.
                .Include(x => x.Comments)// Yorumları dahil eder.
                .Include(x => x.Tags)// Etiketleri dahil eder.
                .AsQueryable();// Sorgunun dinamik değiştirilmesini sağlar.


            if (splitQuery)
            {
                query = query.AsSplitQuery(); // Sorguyu parçalara böler.
            }
            else
            {
                query = query.AsSingleQuery();// Tek SQL sorgusu oluşturur.
            }

            var sql = query.ToQueryString(); // SQL sorgusunu alır
            var tasks = await query.ToListAsync(); // Sorguları çalıştırır.

            var result = tasks.Select(x => new
            {
                x.Id,
                x.Title,
                CommentCount = x.Comments.Count,
                TagCount = x.Tags.Count
            }).ToList();

            return new
            {
                SplitQuery = splitQuery,
                TaskCount = tasks.Count,
                GeneratedSql = sql,
                Tasks = result
            };
        }


        // Hafta 7 - Gün 4: Normal ve derlenmiş sorgu karşılaştırması.
        public async Task<object> CompiledQueryExp(int id, int repeatCount)
        {
            repeatCount = Math.Clamp(repeatCount, 1, 1000); // repeatCount değerini 1 ile 1000 arasında sınırlıyoruz.

            // İlk çalıştırma maliyetini ölçüme dahil etmemek için sorguları ısıtır.
            await _context.Tasks
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            await _compiledGetTaskByIdAsync(_context, id);
            var stopwatch = Stopwatch.StartNew(); // Zaman ölçümünü başlatır.

            // Normal sorguyu belirtilen sayıda çalıştırır.
            for (int i = 0; i < repeatCount; i++)
            {
                await _context.Tasks
                    .AsNoTracking()// Entity takibini kapatır.
                    .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            }

            stopwatch.Stop(); // Zaman ölçümünü durdurur.

            var normalTime = stopwatch.Elapsed.TotalMilliseconds;  //Normal sorgu süresi.
            stopwatch.Restart();// Süreyi sıfırlar ve yeniden başlatır.

            // Derlenmiş sorguyu belirtilen sayıda çalıştırır.
            for (int i = 0; i < repeatCount; i++)
            {
                await _compiledGetTaskByIdAsync(_context, id);
            }

            stopwatch.Stop();
            var compiledTime = stopwatch.Elapsed.TotalMilliseconds;

            return new
            {
                TaskId = id,
                RepeatCount = repeatCount,
                NormalQueryMs = Math.Round(normalTime, 2),
                CompiledQueryMs = Math.Round(compiledTime, 2),
                DifferenceMs = Math.Round(normalTime - compiledTime, 2)
            };
        }


        // Hafta 7 - Gün 5: ExecuteUpdateAsync örneği.
        public async Task<int> BulkUpdateExp(int userId)
        {
            var affectedRows = await _context.Tasks
                .Where(x => x.UserId == userId)// Kullanıcının görevlerini seçer.
                .Where(x => !x.IsDeleted && !x.IsCompleted) // Aktif ve tamamlanmamış görevleri seçer.
                .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.IsCompleted, true)); // Görevleri toplu olarak günceller.

            return affectedRows; // Güncellenen kayıt sayısını döndürür.
        }


        // Hafta 8 - Gün 1: Explicit Transaction örneği.
        public async Task<object> TransactionExp(int userId, bool simulateError)
        {
            // Kullanıcının varlığını kontrol eder.
            var userExist =
                await _userRepository.ExistsAsync(userId);

            if (!userExist)
            {
                return new
                {
                    Success = false,
                    Message = "Kullanıcı bulunamadı"
                };
            }

            // Unit of Work üzerinden transaction başlatır.
            await _unitOfWork.BeginTransactionAsync();

            try
            {
                var task = new TaskModel
                {
                    Description = "Transaction öğreniyorum.",
                    CreatedDate = DateTime.Now
                };

                task.AssingTo(userId);
                task.ChangeTitle("Transaction Test");
                task.ReOpen();

                // Repository üzerinden görev ekler.
                await _taskRepository.AddAsync(task);

                await _unitOfWork.SaveChangesAsync();

                // Rollback işlemini test eder.
                if (simulateError)
                {
                    throw new InvalidOperationException(
                        "Test amaçlı hata");
                }

                var comment = new Comment
                {
                    TaskId = task.Id,
                    Content = "Transaction ile eklenen yorum.",
                    CreatedDate = DateTime.Now
                };

                // Yorum ekleme işlemi.
                _context.Comments.Add(comment);

                await _unitOfWork.SaveChangesAsync();

                // Transaction işlemlerini onaylar.
                await _unitOfWork.CommitTransactionAsync();

                return new
                {
                    Success = true,
                    TaskId = task.Id,
                    CommentId = comment.Id,
                    Message = "Transaction başarılı."
                };
            }
            catch (Exception ex)
            {
                // Transaction işlemlerini geri alır.
                await _unitOfWork.RollbackTransactionAsync();

                _logger.LogError(ex, "Transaction başarısız.");

                return new
                {
                    Success = false,
                    Message = "Transaction geri alındı."
                };
            }
        }

        // Hafta 8 - Gün 2: Optimistic Concurrency örneği.
        public async Task<object?> ConcurrencyExp(int id)
        {
            // Kullanıcı A'nın görevi açmasını simüle eder.
            var task = await _context.Tasks
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (task is null)
            {
                return null;
            }

            // İlk okunan versiyon ve öncelik değerlerini saklar.
            var originalVersion = Convert.ToHexString(task.RowVersion);
            var originalPriority = task.Priority;

            // Başka bir kullanıcının görevi güncellemesini simüle eder.
            await _context.Tasks
                .Where(x => x.Id == id)
                .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Priority, x => x.Priority + 1));

            // Kullanıcı A eski veri üzerinden değişiklik yapar.
            task.Priority = originalPriority + 2;

            try
            {
                await _context.SaveChangesAsync();  // Eski RowVersion ile güncellemeyi dener.

                return new
                {
                    Success = true,
                    Message = "Görev güncellendi."
                };
            }
            catch (DbUpdateConcurrencyException ex)
            {

                // Veritabanındaki güncel kaydı getirir.
                var databaseValues = await ex.Entries[0]
                    .GetDatabaseValuesAsync();

                // Veritabanındaki güncel değerleri alır.
                var currentPriority = databaseValues?.GetValue<int>(nameof(TaskModel.Priority));

                var currentVersion = databaseValues?.GetValue<byte[]>(nameof(TaskModel.RowVersion));

                _context.ChangeTracker.Clear(); // Eski entity takibini temizler.

                await ClearTaskCacheAsync();  // Yapılan güncelleme nedeniyle cache'i temizler.

                return new
                {
                    Success = false,
                    TaskId = id,
                    OriginalPriority = originalPriority,
                    AttemptedPriority = originalPriority + 2,
                    DatabasePriority = currentPriority,
                    OriginalRowVersion = originalVersion,
                    DatabaseRowVersion = currentVersion is null
                ? null
                : Convert.ToHexString(currentVersion),
                    Message = "Görev başka bir kullanıcı tarafından değiştirilmiş."
                };
            }
        }

        // Hafta 8 - Gün 3: Raw SQL sorgulama yöntemleri.
        public async Task<object> RawSqlExp(int userId, int method)
        {
            IQueryable<TaskModel> query;

            switch (method)
            {
                case 1:
                    // FromSql ile güvenli parametreli sorgu oluşturur.
                    query = _context.Tasks.FromSql(
                        $"SELECT * FROM Tasks WHERE UserId = {userId} AND IsDeleted = 0");
                    break;
                case 2:
                    // FromSqlInterpolated ile parametreli sorgu oluşturur.
                    query = _context.Tasks.FromSqlInterpolated(
                        $"SELECT * FROM Tasks WHERE UserId = {userId} AND IsDeleted = 0");
                    break;
                case 3:
                    // FromSqlRaw ile güvenli parametreli sorgu oluşturur.
                    query = _context.Tasks.FromSqlRaw(
                        "SELECT * FROM Tasks WHERE UserId = {0} AND IsDeleted = 0",userId);
                    break;
                default:
                    throw new ArgumentException("Geçersiz sorgu yöntemi");
            }

            query = query.AsNoTracking();// Entity takibini kapatır.

            var sql = query.ToQueryString(); // Oluşturulan SQL sorgusunu alır.
            var tasks = await query.ToListAsync(); // SQL sorgusunu çalıştırır.
            var result = _mapper.Map<List<TaskDto>>(tasks); // Entity'leri DTO'ya dönüştürür.

            return new
            {
                Method = method,
                UserId = userId,
                TaskCount = tasks.Count,
                GeneratedSql = sql,
                Tasks = result
            };
        }

        // Hafta 8 - Gün 4: ExecuteSql ile veri değiştirme işlemleri.
        public async Task<object> ExecuteSqlExp(int id, int operation)
        {
            int affectedRows;
            string operationName;

            switch (operation)
            {
                case 1:

                    // Kullanıcının var olup olmadığını kontrol eder.
                    var userExists = await _userRepository.ExistsAsync(id);

                    if (!userExists)
                    {
                        return new
                        {
                            Success = false,
                            Message = "Kullanıcı bulunamadı."
                        };
                    }

                    operationName = "INSERT";
                    string title = "ExecuteSql Test";
                    string description = "Raw SQL ile oluşturuldu.";

                    // ExecuteSqlAsync ile yeni görev ekler.
                    affectedRows = await _context.Database.ExecuteSqlAsync($@"
                        INSERT INTO Tasks
                        (
                            Title, Description, CreatedAt,
                            IsCompleted, IsDeleted, Priority, UserId
                        )
                        VALUES
                        (
                            {title}, {description}, {DateTime.Now},
                            0, 0, 1, {id}
                     )");
                    break;

                case 2:

                    operationName = "UPDATE";

                    // ExecuteSqlInterpolatedAsync ile önceliği artırır.
                    affectedRows = await _context.Database
                        .ExecuteSqlInterpolatedAsync($@"
                    UPDATE Tasks
                    SET Priority = Priority + 1
                    WHERE Id = {id} AND IsDeleted = 0");
                    break;

                case 3:

                    operationName = "SOFT DELETE";

                    // ExecuteSqlRawAsync ile görevi pasif hale getirir.
                    affectedRows = await _context.Database.ExecuteSqlRawAsync(
                    @"UPDATE Tasks
                      SET IsDeleted = 1, DeletedDate = {0}
                      WHERE Id = {1} AND IsDeleted = 0",
                    DateTime.Now,
                    id);
                    break;

                default:
                    throw new ArgumentException("Geçersiz işlem");
            }

            // Veri değiştiyse mevcut görev cache'lerini temizler.
            if (affectedRows > 0)
            {
                await ClearTaskCacheAsync();
            }

            return new
            {
                Success = affectedRows > 0,
                Operation = operationName,
                AffectedRows = affectedRows
            };
        }

        // Hafta 8 - Gün 5: Veri döndüren Stored Procedure örneği.
        public async Task<List<TaskDto>> GetTasksByStoredProcedureExp(int userId)
        {
            var tasks = await _context.Tasks
                .FromSql($"EXEC dbo.usp_GetTasksByUserId @UserId = {userId}")
                .AsNoTracking()// Entity takibini kapatır.
                .ToListAsync();// Stored Procedure'ü çalıştırır.

            return _mapper.Map<List<TaskDto>>(tasks);
        }


        // Hafta 8 - Gün 5: Veri değiştiren Stored Procedure örneği.
        public async Task<int> UpdateTaskPriorityByStoredProcedureExp(
            int id, int priority)
        {
            // Stored Procedure'ü parametreli olarak çalıştırır.
            var affectedRows = await _context.Database.ExecuteSqlAsync(
                $"EXEC dbo.usp_UpdateTaskPriority @TaskId = {id}, @Priority = {priority}");

            if (affectedRows > 0)
            {
                await ClearTaskCacheAsync(); // Güncelleme sonrası cache'i temizler.
            }

            return affectedRows; // Etkilenen kayıt sayısını döndürür.
        }

        // Mevcut görevi başka bir kullanıcıya atar.
        public async Task<bool> AssignTaskAsync(int taskId, int userId, CancellationToken cancellationToken = default)
        {
            var task = await _taskRepository.GetByIdAsync(taskId, cancellationToken);

            if (task == null)
            {
                return false;
            }

            var user = await _userRepository.GetByIdAsync(userId, cancellationToken);

            if(user == null)
            {
                return false;
            }

            // Kullanıcının tamamlanmamış görevlerini sayar.
            var activatedTaskCount = await _taskRepository.CountActiveByUserIdAsync(userId, cancellationToken);

            // Atama işlemini Domain Service üzerinden gerçekleştirir.
            _taskAssignmentService.Assign(task, user, activatedTaskCount);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return true;
        }
    }
}
