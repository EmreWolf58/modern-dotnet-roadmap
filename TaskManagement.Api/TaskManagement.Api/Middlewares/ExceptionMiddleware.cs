using TaskManagement.Api.Responses;
using TaskManagement.Domain.Exceptions;
using TaskManagement.Application.Exceptions;

namespace TaskManagement.Api.Middlewares
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next; // _next, bir sonraki middleware'i temsil eden bir RequestDelegate türünde bir değişkendir. 
        private readonly ILogger<ExceptionMiddleware> _logger; // _logger, loglama işlemleri için kullanılan bir ILogger türünde bir değişkendir.

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        // InvokeAsync metodu, middleware'in çalıştırılmasını sağlayan asenkron bir metottur.
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception exception)
            {
                if (context.Response.HasStarted)
                {
                    throw;
                }

                // Exception türüne göre HTTP durum kodunu belirler.
                var statusCode = exception switch
                {
                    DomainException => StatusCodes.Status400BadRequest,
                    NotFoundException => StatusCodes.Status404NotFound,
                    _ => StatusCodes.Status500InternalServerError
                };

                // Exception türüne göre hata mesajını belirler.
                var message = exception switch
                {
                    DomainException => exception.Message,
                    NotFoundException => exception.Message,
                    _ => "Beklenmeyen bir hata oluştu."
                };

                // Exception türüne göre loglama yapar.
                if (exception is DomainException)
                {
                    _logger.LogWarning(exception,
                        "İş kuralı ihlali. Path: {Path}", context.Request.Path);
                }
                else if(exception is NotFoundException)
                {
                    _logger.LogWarning(exception, "Kayıt bulunamadı. Path: {Path}", context.Request.Path);
                }
                else
                {
                    _logger.LogError(exception,
                        "Beklenmeyen hata oluştu. Path: {Path}", context.Request.Path);
                }

                context.Response.Clear();
                context.Response.StatusCode = statusCode;
                context.Response.ContentType = "application/json";

                var response = new ApiErrorResponse
                {
                    Message = message,
                    StatusCode = statusCode,
                    Path = context.Request.Path,
                    TraceId = context.TraceIdentifier,
                };

                await context.Response.WriteAsJsonAsync(response);
            }
        }
    }
}
