namespace EnsyInc.Loom.Core.Models;

/// <summary>The signed-in user a request is made as, and what they are allowed to do site-wide.</summary>
/// <param name="UserId">The caller's <c>User</c> id.</param>
/// <param name="IsSiteAdmin">
/// Whether the caller is a site admin (the <c>Loom.Admin</c> Entra app role). Site admins can do everything,
/// and only they can change the shared configuration (work item types, statuses, workflows, fields, options,
/// relationship types) or delete other users.
/// </param>
public sealed record Caller(Guid UserId, bool IsSiteAdmin);
