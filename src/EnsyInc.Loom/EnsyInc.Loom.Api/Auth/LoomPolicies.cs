namespace EnsyInc.Loom.Api.Auth;

/// <summary>Authorization policies for <c>[Authorize(Policy = ...)]</c>.</summary>
public static class LoomPolicies
{
    /// <summary>
    /// The caller has the <see cref="LoomRoles.SiteAdmin"/> app role. Put on site-admin-only actions so a caller without
    /// it gets 403 before the request is bound or validated, rather than a 400 that reveals what a valid body looks like.
    /// </summary>
    public const string SiteAdmin = "SiteAdmin";
}
