namespace EnsyInc.Loom.Api.Auth;

/// <summary>Entra app roles Loom understands, as they appear in the token's <c>roles</c> claim.</summary>
public static class LoomRoles
{
    /// <summary>
    /// The claim type Entra puts app roles in. JwtBearer is configured with <c>MapInboundClaims = false</c>,
    /// so it stays <c>roles</c> (one claim per role) rather than being mapped to <c>ClaimTypes.Role</c>.
    /// </summary>
    public const string ClaimType = "roles";

    /// <summary>Site admin: can do everything, and is the only role that can change shared configuration.</summary>
    public const string SiteAdmin = "Loom.Admin";
}
