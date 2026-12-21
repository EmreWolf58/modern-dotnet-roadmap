using AutoMapper;
using TaskManagement.Api.DTOS;
using TaskManagement.Domain.Entities;
using TaskManagement.Application.Interfaces;
using TaskManagement.Application.DTOs;
using TaskManagement.Application.Responses;

namespace TaskManagement.Api.Mapping
{
    public class TaskMappingProfile : Profile //profile: Bu sınıfın içinde mapping kuralları bulunuyor. demek
    {
        public TaskMappingProfile()
        {
            CreateMap<TaskModel, TaskDto>(); //Generic yapıdaki ilk tür kaynak, ikinci tür hedeftir:
            CreateMap<CreateTaskDto, TaskModel>();//Generic yapıdaki ilk tür kaynak, ikinci tür hedeftir:
            CreateMap<UpdateTaskDto, TaskModel>();//Generic yapıdaki ilk tür kaynak, ikinci tür hedeftir:
            //Property isimleri ve türleri aynı olduğu için AutoMapper otomatik eşleştirir:

            // İlişkili verileri içeren Task detay mapping'i.
            CreateMap<TaskModel, TaskDetailDto>();

            //Task ile ilişkili entity'lerin DTO mapping'leri.
            CreateMap<User,TaskUserDto>();
            CreateMap<Comment,TaskCommentDto>();
            CreateMap<Tag,TaskTagDto>();
        }
    }
}
