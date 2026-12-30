using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Application.Interfaces;
using TaskManagement.Infrastructure.Data;
using TaskManagement.Infrastructure.Services;
using TaskManagement.Infrastructure.Settings;
using TaskManagement.Infrastructure.Repositories;

namespace TaskManagement.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            // EF Core ve SQL Server bağlantısı.
            services.AddDbContext<AppDbContext>(options =>
            {
                //options.UseLazyLoadingProxies();

                options.UseSqlServer(
                    configuration.GetConnectionString("DefaultConnection"),
                    sqlOptions =>
                    {
                        sqlOptions.MigrationsAssembly(
                            typeof(AppDbContext).Assembly.GetName().Name
                        );
                    });
            });

            // JWT ayarları.
            services.Configure<JwtSettings>(
                configuration.GetSection("Jwt")
            );

            // JWT servisi.
            services.AddScoped<IJwtService, JwtService>();

            // Named HttpClient.
            services.AddHttpClient("JsonPlaceholder", client =>
            {
                client.BaseAddress = new Uri(
                    "https://jsonplaceholder.typicode.com/"
                );
            });

            // Typed HttpClient.
            services.AddHttpClient<IExternalTodoService, ExternalTodoService>(
                client =>
                {
                    client.BaseAddress = new Uri(
                        "https://jsonplaceholder.typicode.com/"
                    );

                    client.DefaultRequestHeaders.Add(
                        "Accept", "application/json"
                    );

                    client.Timeout = TimeSpan.FromSeconds(1);
            });

            services.AddScoped(
                typeof(IGenericRepository<>),
                typeof(GenericRepository<>));

            // Specific Repository kayıtları.
            services.AddScoped<ITaskRepository, TaskRepository>();
            services.AddScoped<IUserRepository, UserRepository>();

            // Unit of Work kaydı.
            services.AddScoped<IUnitOfWork, UnitOfWork>();

            return services;
        }
    }
}