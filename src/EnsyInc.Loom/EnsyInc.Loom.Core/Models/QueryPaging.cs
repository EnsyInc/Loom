namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// Which slice of a query's results to return: skip <see cref="Offset"/> items, then take up to <see cref="Limit"/>.
/// </summary>
public sealed record QueryPaging(int Offset, int Limit);
