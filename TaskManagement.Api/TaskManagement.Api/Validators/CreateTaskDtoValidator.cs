using FluentValidation;
using TaskManagement.Api.DTOS;
using TaskManagement.Application.Interfaces;
using TaskManagement.Application.DTOs;
using TaskManagement.Application.Responses;

namespace TaskManagement.Api.Validators
{
    public class CreateTaskDtoValidator: AbstractValidator<CreateTaskDto>
    {
        public CreateTaskDtoValidator()
        {
            RuleFor(x => x.Title)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("Başlık Zorunludur.")
                .MinimumLength(3)
                .WithMessage("Başlık en az 3 karakter olmalıdır.")
                .MaximumLength(100)
                .WithMessage("Başlık en fazla 100 karakter olabilir.");

            RuleFor(x => x.Description)
                .MaximumLength(500)
                .WithMessage("Açıklama en fazla 500 karakter olabilir.");
        }
    }
}
