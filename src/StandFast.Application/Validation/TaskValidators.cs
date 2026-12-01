using FluentValidation;
using StandFast.Application.Dtos;
using StandFast.Application.Mapping;
using StandFast.Domain.Common;

namespace StandFast.Application.Validation;

public sealed class TaskStateEditDtoValidator : AbstractValidator<TaskStateEditDto>
{
    public TaskStateEditDtoValidator()
    {
        RuleFor(state => state.Title).NotEmpty().MaximumLength(DomainLimits.TaskStateTitleMaxLength);
        RuleFor(state => state.Group).IsInEnum();
    }
}

public sealed class WorkTaskEditDtoValidator : AbstractValidator<WorkTaskEditDto>
{
    public WorkTaskEditDtoValidator()
    {
        RuleFor(task => task.Title).NotEmpty();
        RuleFor(task => task.Title).Must((task, _) => task.Titles().All(title => title.Length <= DomainLimits.TaskTitleMaxLength)).WithMessage(ValidationMessages.TaskTitleTooLong);
        RuleFor(task => task.Title).Must((task, _) => task.Titles().Count <= 1).WithMessage(ValidationMessages.TaskTitleSingle).When(task => task.Id is not null);
        RuleFor(task => task.StateId).NotNull().NotEqual(Guid.Empty).WithMessage(ValidationMessages.TaskStateRequired);
        RuleFor(task => task.Priority).NotNull().InclusiveBetween(DomainLimits.TaskPriorityHighest, DomainLimits.TaskPriorityLowest).WithMessage(ValidationMessages.TaskPriorityRange);
        RuleFor(task => task.RequestedByPersonId).NotNull().NotEqual(Guid.Empty).WithMessage(ValidationMessages.TaskRequesterRequired);
        RuleFor(task => task.Notes).MaximumLength(DomainLimits.MarkdownMaxLength);
        RuleFor(task => task.Notes).Must(notes => MarkdownImageFormat.Addresses(notes).All(MarkdownImageFormat.IsStoredAddress)).WithMessage(ValidationMessages.TaskNotesOutsideImage);
    }
}

/// <summary>An image saved for task notes, after the browser has converted and shrunk it.</summary>
public sealed class TaskImageValidator : AbstractValidator<ImageDto>
{
    public TaskImageValidator()
    {
        RuleFor(image => image.ContentType).Must(MarkdownImageFormat.IsSupported).WithMessage(ValidationMessages.ImageUnreadable);
        RuleFor(image => image.Content.Length).GreaterThan(0).WithMessage(ValidationMessages.ImageUnreadable);
        RuleFor(image => image.Content.Length).LessThanOrEqualTo(DomainLimits.MarkdownImageMaxBytes).WithMessage(ValidationMessages.ImageTooLarge);
    }
}
