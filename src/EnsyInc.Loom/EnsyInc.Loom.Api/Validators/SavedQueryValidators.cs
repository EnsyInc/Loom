using EnsyInc.Loom.Api.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

public sealed class SaveQueryRequestValidator : AbstractValidator<SaveQueryRequest>
{
    public SaveQueryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.ProjectId).NotEqual(Guid.Empty).When(x => x.ProjectId is not null);
        RuleFor(x => x.Filter!).SetValidator(new WorkItemFilterRequestValidator()).When(x => x.Filter is not null);
        RuleFor(x => x.Sort!).SetValidator(new WorkItemSortRequestValidator()).When(x => x.Sort is not null);
    }
}
