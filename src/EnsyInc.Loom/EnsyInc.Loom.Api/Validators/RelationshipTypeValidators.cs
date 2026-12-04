using EnsyInc.Loom.Api.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

public sealed class CreateRelationshipTypeRequestValidator : AbstractValidator<CreateRelationshipTypeRequest>
{
    public CreateRelationshipTypeRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        // Null means symmetric; an empty string would be an ambiguous third state.
        RuleFor(x => x.InverseName).NotEmpty().MaximumLength(256).When(x => x.InverseName is not null);
    }
}

public sealed class UpdateRelationshipTypeRequestValidator : AbstractValidator<UpdateRelationshipTypeRequest>
{
    public UpdateRelationshipTypeRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.InverseName).NotEmpty().MaximumLength(256).When(x => x.InverseName is not null);
    }
}
