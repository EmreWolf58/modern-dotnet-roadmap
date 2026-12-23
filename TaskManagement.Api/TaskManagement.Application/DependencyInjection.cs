using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Application.Mapping;
using TaskManagement.Application.Validators;

namespace TaskManagement.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication( this IServiceCollection services)
        {
            // AutoMapper profillerini kaydeder.
            services.AddAutoMapper(
                cfg => { },
                typeof(TaskMappingProfile)
             );

            //Application katmanındaki Validator sınıflarını kaydeder.
            services.AddValidatorsFromAssemblyContaining<CreateTaskDtoValidator>();

            return services;
        }
    }
}
