namespace EnsyInc.Loom.DataAccess.Queries;

/// <summary>
/// A validated condition on a custom field, translated by <see cref="Abstractions.IWorkItemQueryRepo"/>
/// into an EXISTS subquery over the field's live values. Except for <see cref="IsEmptyPredicate"/>, an
/// item matches only if it has a matching value.
/// </summary>
public abstract record FieldPredicate;

/// <summary>Matches no item: the condition no longer validates (e.g. its field was deleted).</summary>
public sealed record MatchNothingPredicate : FieldPredicate;

/// <summary>Matches items of <paramref name="TypeId"/> (the type that has the field) with no value for it.</summary>
public sealed record IsEmptyPredicate(Guid FieldId, Guid TypeId) : FieldPredicate;

/// <summary>Matches items that have any value for the field.</summary>
public sealed record IsNotEmptyPredicate(Guid FieldId) : FieldPredicate;

public sealed record TextEqualsPredicate(Guid FieldId, string Value) : FieldPredicate;

public sealed record TextContainsPredicate(Guid FieldId, string Value) : FieldPredicate;

/// <summary>Matches values within the bounds; a null bound is open.</summary>
public sealed record NumberRangePredicate(Guid FieldId, RangeBound<decimal>? Min, RangeBound<decimal>? Max) : FieldPredicate;

/// <summary>Matches values within the bounds; a null bound is open.</summary>
public sealed record DateRangePredicate(Guid FieldId, RangeBound<DateTime>? Min, RangeBound<DateTime>? Max) : FieldPredicate;

public sealed record BoolEqualsPredicate(Guid FieldId, bool Value) : FieldPredicate;

/// <summary>Matches items with at least one value among <paramref name="OptionIds"/> (Option and MultiOption fields).</summary>
public sealed record OptionAnyOfPredicate(Guid FieldId, IReadOnlyList<Guid> OptionIds) : FieldPredicate;

/// <summary>Matches items whose values include every one of <paramref name="OptionIds"/> (MultiOption fields).</summary>
public sealed record OptionAllOfPredicate(Guid FieldId, IReadOnlyList<Guid> OptionIds) : FieldPredicate;

/// <summary>Matches items whose value is any of <paramref name="UserIds"/> (User fields).</summary>
public sealed record UserAnyOfPredicate(Guid FieldId, IReadOnlyList<Guid> UserIds) : FieldPredicate;

/// <summary>One end of a range: <paramref name="Value"/>, which the range includes when <paramref name="Inclusive"/> is set.</summary>
public sealed record RangeBound<T>(T Value, bool Inclusive) where T : struct;
