using System.Globalization;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Queries;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>A field referenced by a query, with its live options (empty unless it's an Option or MultiOption field).</summary>
internal sealed record FilterFieldDefinition(TplWorkItemField Field, IReadOnlyList<TplWorkItemFieldOption> Options);

/// <summary>Something wrong with one part of a query. <see cref="Key"/> names the part, e.g. <c>Filter.Fields[2].Values</c>.</summary>
internal sealed record WorkItemQueryIssue(string Key, string Message, bool IsSort);

/// <summary>
/// The outcome of validating a query: one predicate per field condition, in order (a
/// <see cref="MatchNothingPredicate"/> for each condition that didn't validate), the sort (null for the
/// default order, including when the requested sort didn't validate), and what didn't validate.
/// </summary>
internal sealed record WorkItemFilterValidation(IReadOnlyList<FieldPredicate> FieldPredicates, ResolvedWorkItemSort? Sort, IReadOnlyList<WorkItemQueryIssue> Issues);

/// <summary>
/// Validates a filter's field conditions and sort against the current field definitions, and turns
/// each valid condition into the <see cref="FieldPredicate"/> the query repo translates to SQL. Only the
/// checks that need field definitions live here; the request's shape (empty lists, missing parts, the
/// condition limit) is checked when the request comes in.
/// </summary>
internal static class WorkItemFilterValidator
{
    /// <summary>The User-field condition value that stands for the caller.</summary>
    public const string MeLiteral = "me";

    private delegate bool ValueParser<T>(string value, out T result);

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-ddTHH:mmK",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
    ];

    /// <param name="filter">The filter whose <see cref="WorkItemFilter.Fields"/> are validated.</param>
    /// <param name="sort">The requested sort, if any.</param>
    /// <param name="fields">The live fields the conditions and sort reference, by id. A referenced field missing here doesn't exist (or was deleted).</param>
    /// <param name="existingUserIds">Which of the user ids named in User-field conditions exist.</param>
    /// <param name="callerId">The caller, whom <see cref="MeLiteral"/> stands for.</param>
    public static WorkItemFilterValidation Validate(
        WorkItemFilter filter,
        WorkItemSort? sort,
        IReadOnlyDictionary<Guid, FilterFieldDefinition> fields,
        IReadOnlySet<Guid> existingUserIds,
        Guid callerId)
    {
        var issues = new List<WorkItemQueryIssue>();
        var predicates = new List<FieldPredicate>();

        var conditions = filter.Fields ?? [];
        for (var i = 0; i < conditions.Count; i++)
        {
            var context = new ConditionContext($"Filter.Fields[{i}]", issues, existingUserIds, callerId);
            predicates.Add(ValidateCondition(conditions[i], fields, context));
        }

        var resolvedSort = ValidateSort(sort, fields, issues);

        return new WorkItemFilterValidation(predicates, resolvedSort, issues);
    }

    private static FieldPredicate ValidateCondition(WorkItemFieldCondition condition, IReadOnlyDictionary<Guid, FilterFieldDefinition> fields, ConditionContext context)
    {
        if (!fields.TryGetValue(condition.FieldId, out var definition))
        {
            return context.Fail("FieldId", "The field does not exist.");
        }

        var field = definition.Field;
        var op = condition.Op;
        var values = condition.Values;

        if (values.Any(v => v is null))
        {
            return context.FailValues("Values must not be null.");
        }

        if (op is FieldConditionOp.IsEmpty or FieldConditionOp.IsNotEmpty)
        {
            if (values.Count != 0)
            {
                return context.FailValues($"{op} takes no values.");
            }

            return op == FieldConditionOp.IsEmpty
                ? new IsEmptyPredicate(field.Id, field.TypeId)
                : new IsNotEmptyPredicate(field.Id);
        }

        return field.DataType switch
        {
            WorkItemFieldDataType.Text => ValidateText(field, op, values, context),
            WorkItemFieldDataType.Number => ValidateRange<decimal>(
                field, op, values, TryParseNumber, "number", (min, max) => new NumberRangePredicate(field.Id, min, max), context),
            WorkItemFieldDataType.Date or WorkItemFieldDataType.DateTime => ValidateRange<DateTime>(
                field, op, values, TryParseDate, "ISO-8601 date", (min, max) => new DateRangePredicate(field.Id, min, max), context),
            WorkItemFieldDataType.Bool => ValidateBool(field, op, values, context),
            WorkItemFieldDataType.Option => ValidateOption(definition, op, values, context),
            WorkItemFieldDataType.MultiOption => ValidateMultiOption(definition, op, values, context),
            WorkItemFieldDataType.User => ValidateUser(field, op, values, context),
            _ => context.FailOp(op, field.DataType),
        };
    }

    private static FieldPredicate ValidateText(TplWorkItemField field, FieldConditionOp op, IReadOnlyList<string> values, ConditionContext context)
    {
        if (op is not (FieldConditionOp.Equals or FieldConditionOp.Contains))
        {
            return context.FailOp(op, field.DataType);
        }

        if (values.Count != 1)
        {
            return context.FailValues($"{op} takes exactly 1 value.");
        }

        return op == FieldConditionOp.Equals
            ? new TextEqualsPredicate(field.Id, values[0])
            : new TextContainsPredicate(field.Id, values[0]);
    }

    private static FieldPredicate ValidateRange<T>(
        TplWorkItemField field,
        FieldConditionOp op,
        IReadOnlyList<string> values,
        ValueParser<T> tryParse,
        string valueKind,
        Func<RangeBound<T>?, RangeBound<T>?, FieldPredicate> create,
        ConditionContext context)
        where T : struct, IComparable<T>
    {
        if (op is not (FieldConditionOp.Equals or FieldConditionOp.Lt or FieldConditionOp.Lte or FieldConditionOp.Gt or FieldConditionOp.Gte or FieldConditionOp.Between))
        {
            return context.FailOp(op, field.DataType);
        }

        var expectedCount = op == FieldConditionOp.Between ? 2 : 1;
        if (values.Count != expectedCount)
        {
            return context.FailValues($"{op} takes exactly {expectedCount} value{(expectedCount == 1 ? string.Empty : "s")}.");
        }

        var parsed = new List<T>();
        foreach (var value in values)
        {
            if (!tryParse(value, out var result))
            {
                return context.FailValues($"'{value}' is not a valid {valueKind}.");
            }

            parsed.Add(result);
        }

        var first = parsed[0];
        switch (op)
        {
            case FieldConditionOp.Equals:
                return create(new RangeBound<T>(first, true), new RangeBound<T>(first, true));
            case FieldConditionOp.Lt:
                return create(null, new RangeBound<T>(first, false));
            case FieldConditionOp.Lte:
                return create(null, new RangeBound<T>(first, true));
            case FieldConditionOp.Gt:
                return create(new RangeBound<T>(first, false), null);
            case FieldConditionOp.Gte:
                return create(new RangeBound<T>(first, true), null);
            default:
                var second = parsed[1];
                if (first.CompareTo(second) > 0)
                {
                    return context.FailValues("Between's first value must not be greater than its second.");
                }

                return create(new RangeBound<T>(first, true), new RangeBound<T>(second, true));
        }
    }

    private static FieldPredicate ValidateBool(TplWorkItemField field, FieldConditionOp op, IReadOnlyList<string> values, ConditionContext context)
    {
        if (op != FieldConditionOp.Equals)
        {
            return context.FailOp(op, field.DataType);
        }

        if (values.Count != 1)
        {
            return context.FailValues($"{op} takes exactly 1 value.");
        }

        if (string.Equals(values[0], "true", StringComparison.OrdinalIgnoreCase))
        {
            return new BoolEqualsPredicate(field.Id, true);
        }

        if (string.Equals(values[0], "false", StringComparison.OrdinalIgnoreCase))
        {
            return new BoolEqualsPredicate(field.Id, false);
        }

        return context.FailValues($"'{values[0]}' is not \"true\" or \"false\".");
    }

    private static FieldPredicate ValidateOption(FilterFieldDefinition definition, FieldConditionOp op, IReadOnlyList<string> values, ConditionContext context)
    {
        var field = definition.Field;
        switch (op)
        {
            case FieldConditionOp.AnyOf:
            {
                var optionIds = ParseOptionIds(definition, values, context);
                return optionIds is null ? new MatchNothingPredicate() : new OptionAnyOfPredicate(field.Id, optionIds);
            }

            case FieldConditionOp.Lt or FieldConditionOp.Lte or FieldConditionOp.Gt or FieldConditionOp.Gte:
            {
                if (values.Count != 1)
                {
                    return context.FailValues($"{op} takes exactly 1 value.");
                }

                var optionIds = ParseOptionIds(definition, values, context);
                if (optionIds is null)
                {
                    return new MatchNothingPredicate();
                }

                // Compared by rank: resolved here to the field's options on the right side of it.
                var rank = definition.Options.Single(o => o.Id == optionIds[0]).Rank;
                var matching = definition.Options
                    .Where(o => op switch
                    {
                        FieldConditionOp.Lt => o.Rank < rank,
                        FieldConditionOp.Lte => o.Rank <= rank,
                        FieldConditionOp.Gt => o.Rank > rank,
                        _ => o.Rank >= rank,
                    })
                    .Select(o => o.Id)
                    .ToList();

                return new OptionAnyOfPredicate(field.Id, matching);
            }

            default:
                return context.FailOp(op, field.DataType);
        }
    }

    private static FieldPredicate ValidateMultiOption(FilterFieldDefinition definition, FieldConditionOp op, IReadOnlyList<string> values, ConditionContext context)
    {
        var field = definition.Field;
        if (op is not (FieldConditionOp.AnyOf or FieldConditionOp.AllOf))
        {
            return context.FailOp(op, field.DataType);
        }

        var optionIds = ParseOptionIds(definition, values, context);
        if (optionIds is null)
        {
            return new MatchNothingPredicate();
        }

        return op == FieldConditionOp.AnyOf
            ? new OptionAnyOfPredicate(field.Id, optionIds)
            : new OptionAllOfPredicate(field.Id, optionIds);
    }

    // The values as option ids of the field, or null (with the issue recorded) when there are none or
    // one isn't an id of the field's live options.
    private static List<Guid>? ParseOptionIds(FilterFieldDefinition definition, IReadOnlyList<string> values, ConditionContext context)
    {
        if (values.Count == 0)
        {
            context.FailValues("At least 1 value is required.");
            return null;
        }

        var optionIds = new List<Guid>();
        foreach (var value in values)
        {
            if (!Guid.TryParse(value, out var optionId) || definition.Options.All(o => o.Id != optionId))
            {
                context.FailValues($"'{value}' is not an option of this field.");
                return null;
            }

            optionIds.Add(optionId);
        }

        return optionIds;
    }

    private static FieldPredicate ValidateUser(TplWorkItemField field, FieldConditionOp op, IReadOnlyList<string> values, ConditionContext context)
    {
        if (op != FieldConditionOp.AnyOf)
        {
            return context.FailOp(op, field.DataType);
        }

        if (values.Count == 0)
        {
            return context.FailValues("At least 1 value is required.");
        }

        var userIds = new List<Guid>();
        foreach (var value in values)
        {
            if (string.Equals(value, MeLiteral, StringComparison.OrdinalIgnoreCase))
            {
                userIds.Add(context.CallerId);
            }
            else if (!Guid.TryParse(value, out var userId))
            {
                return context.FailValues($"'{value}' is neither a user id nor \"{MeLiteral}\".");
            }
            else if (!context.ExistingUserIds.Contains(userId))
            {
                return context.FailValues($"User '{value}' does not exist.");
            }
            else
            {
                userIds.Add(userId);
            }
        }

        return new UserAnyOfPredicate(field.Id, userIds);
    }

    private static ResolvedWorkItemSort? ValidateSort(WorkItemSort? sort, IReadOnlyDictionary<Guid, FilterFieldDefinition> fields, List<WorkItemQueryIssue> issues)
    {
        if (sort is null)
        {
            return null;
        }

        var descending = sort.Direction == SortDirection.Desc;
        if (sort.By != WorkItemSortBy.Field)
        {
            return new ResolvedWorkItemSort(sort.By, null, null, descending);
        }

        string? problem;
        if (sort.FieldId is not { } fieldId)
        {
            problem = "A field is required when sorting by Field.";
        }
        else if (!fields.TryGetValue(fieldId, out var definition))
        {
            problem = "The field does not exist.";
        }
        else if (definition.Field.DataType == WorkItemFieldDataType.MultiOption)
        {
            problem = "MultiOption fields can't be sorted by.";
        }
        else
        {
            return new ResolvedWorkItemSort(WorkItemSortBy.Field, fieldId, definition.Field.DataType, descending);
        }

        issues.Add(new WorkItemQueryIssue("Sort.FieldId", problem, IsSort: true));
        return null;
    }

    private static bool TryParseNumber(string value, out decimal result)
        => decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result);

    private static bool TryParseDate(string value, out DateTime result)
        => DateTime.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out result);

    private sealed class ConditionContext(string keyPrefix, List<WorkItemQueryIssue> issues, IReadOnlySet<Guid> existingUserIds, Guid callerId)
    {
        public IReadOnlySet<Guid> ExistingUserIds { get; } = existingUserIds;

        public Guid CallerId { get; } = callerId;

        public MatchNothingPredicate Fail(string part, string message)
        {
            issues.Add(new WorkItemQueryIssue($"{keyPrefix}.{part}", message, IsSort: false));
            return new MatchNothingPredicate();
        }

        public MatchNothingPredicate FailValues(string message) => Fail("Values", message);

        public MatchNothingPredicate FailOp(FieldConditionOp op, WorkItemFieldDataType dataType)
            => Fail("Op", $"{op} can't be used on {dataType} fields.");
    }
}
