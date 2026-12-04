namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// What a work item query does with a field condition or sort that doesn't validate against the
/// current field definitions.
/// </summary>
public enum InvalidConditionHandling
{
    /// <summary>
    /// Fail the query with a validation error. Used for filters supplied with the request.
    /// </summary>
    Reject = 0,

    /// <summary>
    /// The condition matches nothing (an invalid sort falls back to the default order), and the
    /// results carry a warning saying why. Used for filters saved earlier, whose fields or options
    /// may have been deleted since.
    /// </summary>
    MatchNothing = 1,
}
