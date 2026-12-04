using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

internal static class ProjectMemberMapper
{
    extension(ProjectMemberWithUser coreModel)
    {
        public GetProjectMemberResponse ToPublicModel()
            => new(
                UserId: coreModel.User.Id,
                FirstName: coreModel.User.FirstName,
                LastName: coreModel.User.LastName,
                Email: coreModel.User.Email,
                Role: coreModel.Member.Role);
    }
}
