using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.UnitTests.Services;

/// <summary>Callers to pass to service methods that check who is calling.</summary>
internal static class TestCallers
{
    /// <summary>A site admin, allowed to do everything (including changing shared configuration).</summary>
    public static readonly Caller SiteAdmin = new(Guid.NewGuid(), IsSiteAdmin: true);
}
