using EnsyInc.Loom.Api.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

public sealed class CreateWorkItemLinkRequestValidator : AbstractValidator<CreateWorkItemLinkRequest>
{
    public CreateWorkItemLinkRequestValidator()
    {
        RuleFor(x => x.RelationshipTypeId).NotEmpty();
        RuleFor(x => x.TargetWorkItemId).NotEmpty();
    }
}
