namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A user's role in a project. Each role can do everything the roles before it can, so roles compare by
/// their numeric value (<c>Viewer &lt; Contributor &lt; Admin</c>).
/// </summary>
public enum ProjectRole
{
    /// <summary>Can read everything in the project.</summary>
    Viewer = 0,

    /// <summary>A viewer who can also create, change and delete work items, their field values and links, and sprints.</summary>
    Contributor = 1,

    /// <summary>A contributor who can also change or delete the project, its work item types, and its members.</summary>
    Admin = 2,
}
