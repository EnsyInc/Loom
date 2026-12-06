namespace EnsyInc.Loom.Core.Models;

/// <summary>A project membership together with the member's user profile.</summary>
public sealed record ProjectMemberWithUser(ProjectMember Member, User User);
