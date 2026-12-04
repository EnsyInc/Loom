using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Queries;
using EnsyInc.Loom.Services.Implementations;

namespace EnsyInc.Loom.UnitTests.Services;

// Covers the validator's data type x operator x values matrix, which is too branch-heavy to drive
// through the API case by case. ServiceTests cover one happy path per data type end to end and each
// class of 400 once; these check every accepted/rejected combination and what each valid condition
// resolves to.
public sealed class WorkItemFilterValidatorTests
{
    private static readonly Guid CallerId = Guid.NewGuid();
    private static readonly Guid ExistingUserId = Guid.NewGuid();
    private static readonly Guid TypeId = Guid.NewGuid();

    private static readonly TplWorkItemFieldOption Low = Option(1);
    private static readonly TplWorkItemFieldOption Medium = Option(2);
    private static readonly TplWorkItemFieldOption High = Option(3);

    private static TplWorkItemFieldOption Option(int rank) => new() { Id = Guid.NewGuid(), FieldId = Guid.Empty, Value = $"v{rank}", Label = $"l{rank}", Rank = rank };

    private static FilterFieldDefinition Field(WorkItemFieldDataType dataType, params TplWorkItemFieldOption[] options)
        => new(
            new TplWorkItemField { Id = Guid.NewGuid(), TypeId = TypeId, Key = $"k-{Guid.NewGuid()}", Label = "Field", DataType = dataType, Required = false },
            options);

    private static WorkItemFilterValidation Validate(FilterFieldDefinition definition, FieldConditionOp op, params string[] values)
        => WorkItemFilterValidator.Validate(
            new WorkItemFilter { Fields = [new WorkItemFieldCondition(definition.Field.Id, op, values)] },
            null,
            new Dictionary<Guid, FilterFieldDefinition> { [definition.Field.Id] = definition },
            new HashSet<Guid> { ExistingUserId },
            CallerId);

    private static T AssertValid<T>(WorkItemFilterValidation validation) where T : FieldPredicate
    {
        Assert.Empty(validation.Issues);
        return Assert.IsType<T>(Assert.Single(validation.FieldPredicates));
    }

    private static void AssertInvalid(WorkItemFilterValidation validation, string part)
    {
        var issue = Assert.Single(validation.Issues);
        Assert.Equal($"Filter.Fields[0].{part}", issue.Key);
        Assert.False(issue.IsSort);
        Assert.IsType<MatchNothingPredicate>(Assert.Single(validation.FieldPredicates));
    }

    #region Operators per data type

    public static TheoryData<WorkItemFieldDataType, FieldConditionOp> DisallowedOps => new()
    {
        { WorkItemFieldDataType.Text, FieldConditionOp.Lt },
        { WorkItemFieldDataType.Text, FieldConditionOp.Between },
        { WorkItemFieldDataType.Text, FieldConditionOp.AnyOf },
        { WorkItemFieldDataType.Number, FieldConditionOp.Contains },
        { WorkItemFieldDataType.Number, FieldConditionOp.AnyOf },
        { WorkItemFieldDataType.Date, FieldConditionOp.Contains },
        { WorkItemFieldDataType.DateTime, FieldConditionOp.AllOf },
        { WorkItemFieldDataType.Bool, FieldConditionOp.Gt },
        { WorkItemFieldDataType.Bool, FieldConditionOp.AnyOf },
        { WorkItemFieldDataType.Option, FieldConditionOp.Equals },
        { WorkItemFieldDataType.Option, FieldConditionOp.AllOf },
        { WorkItemFieldDataType.Option, FieldConditionOp.Between },
        { WorkItemFieldDataType.MultiOption, FieldConditionOp.Equals },
        { WorkItemFieldDataType.MultiOption, FieldConditionOp.Lt },
        { WorkItemFieldDataType.User, FieldConditionOp.Equals },
        { WorkItemFieldDataType.User, FieldConditionOp.AllOf },
    };

    [Theory]
    [MemberData(nameof(DisallowedOps))]
    public void Validate_OpNotAllowedForDataType_IsAnOpIssue(WorkItemFieldDataType dataType, FieldConditionOp op)
    {
        var validation = Validate(Field(dataType, Low), op, "1");

        AssertInvalid(validation, "Op");
    }

    [Theory]
    [InlineData(WorkItemFieldDataType.Text)]
    [InlineData(WorkItemFieldDataType.Number)]
    [InlineData(WorkItemFieldDataType.Date)]
    [InlineData(WorkItemFieldDataType.DateTime)]
    [InlineData(WorkItemFieldDataType.Bool)]
    [InlineData(WorkItemFieldDataType.Option)]
    [InlineData(WorkItemFieldDataType.MultiOption)]
    [InlineData(WorkItemFieldDataType.User)]
    public void Validate_IsEmptyAndIsNotEmpty_AreAllowedOnEveryDataType(WorkItemFieldDataType dataType)
    {
        var definition = Field(dataType);

        var isEmpty = AssertValid<IsEmptyPredicate>(Validate(definition, FieldConditionOp.IsEmpty));
        var isNotEmpty = AssertValid<IsNotEmptyPredicate>(Validate(definition, FieldConditionOp.IsNotEmpty));

        Assert.Equal(new IsEmptyPredicate(definition.Field.Id, TypeId), isEmpty);
        Assert.Equal(definition.Field.Id, isNotEmpty.FieldId);
    }

    [Theory]
    [InlineData(FieldConditionOp.IsEmpty)]
    [InlineData(FieldConditionOp.IsNotEmpty)]
    public void Validate_IsEmptyWithValues_IsAValuesIssue(FieldConditionOp op)
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.Text), op, "x"), "Values");

    [Fact]
    public void Validate_UnknownField_IsAFieldIdIssue()
    {
        var validation = WorkItemFilterValidator.Validate(
            new WorkItemFilter { Fields = [new WorkItemFieldCondition(Guid.NewGuid(), FieldConditionOp.IsEmpty, [])] },
            null,
            new Dictionary<Guid, FilterFieldDefinition>(),
            new HashSet<Guid>(),
            CallerId);

        AssertInvalid(validation, "FieldId");
    }

    #endregion

    #region Text

    [Fact]
    public void Validate_TextEqualsAndContains_ResolveToTextPredicates()
    {
        var definition = Field(WorkItemFieldDataType.Text);

        Assert.Equal("abc", AssertValid<TextEqualsPredicate>(Validate(definition, FieldConditionOp.Equals, "abc")).Value);
        Assert.Equal("b", AssertValid<TextContainsPredicate>(Validate(definition, FieldConditionOp.Contains, "b")).Value);
    }

    [Theory]
    [InlineData]
    [InlineData("a", "b")]
    public void Validate_TextWithOtherThanOneValue_IsAValuesIssue(params string[] values)
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.Text), FieldConditionOp.Equals, values), "Values");

    #endregion

    #region Number and Date

    [Theory]
    [InlineData(FieldConditionOp.Equals, "2.5", "2.5", true, "2.5", true)]
    [InlineData(FieldConditionOp.Lt, "2.5", null, false, "2.5", false)]
    [InlineData(FieldConditionOp.Lte, "2.5", null, false, "2.5", true)]
    [InlineData(FieldConditionOp.Gt, "-2.5", "-2.5", false, null, false)]
    [InlineData(FieldConditionOp.Gte, "-2.5", "-2.5", true, null, false)]
    public void Validate_NumberComparison_ResolvesToRange(FieldConditionOp op, string value, string? min, bool minInclusive, string? max, bool maxInclusive)
    {
        var predicate = AssertValid<NumberRangePredicate>(Validate(Field(WorkItemFieldDataType.Number), op, value));

        Assert.Equal(min is null ? null : new RangeBound<decimal>(decimal.Parse(min, System.Globalization.CultureInfo.InvariantCulture), minInclusive), predicate.Min);
        Assert.Equal(max is null ? null : new RangeBound<decimal>(decimal.Parse(max, System.Globalization.CultureInfo.InvariantCulture), maxInclusive), predicate.Max);
    }

    [Fact]
    public void Validate_NumberBetween_ResolvesToInclusiveRange()
    {
        var predicate = AssertValid<NumberRangePredicate>(Validate(Field(WorkItemFieldDataType.Number), FieldConditionOp.Between, "1", "1"));

        Assert.Equal(new RangeBound<decimal>(1m, true), predicate.Min);
        Assert.Equal(new RangeBound<decimal>(1m, true), predicate.Max);
    }

    [Theory]
    [InlineData(FieldConditionOp.Gt, "1,5")]
    [InlineData(FieldConditionOp.Gt, "1e3")]
    [InlineData(FieldConditionOp.Gt, "five")]
    [InlineData(FieldConditionOp.Gt, "")]
    [InlineData(FieldConditionOp.Gt, "1", "2")]
    [InlineData(FieldConditionOp.Between, "1")]
    [InlineData(FieldConditionOp.Between, "1", "2", "3")]
    [InlineData(FieldConditionOp.Between, "3", "2")]
    [InlineData(FieldConditionOp.Between, "1", "x")]
    public void Validate_NumberWithBadValues_IsAValuesIssue(FieldConditionOp op, params string[] values)
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.Number), op, values), "Values");

    [Theory]
    [InlineData("2026-01-15", "2026-01-15T00:00:00")]
    [InlineData("2026-01-15T10:30", "2026-01-15T10:30:00")]
    [InlineData("2026-01-15T10:30:15", "2026-01-15T10:30:15")]
    [InlineData("2026-01-15T10:30:15.25", "2026-01-15T10:30:15.25")]
    [InlineData("2026-01-15T10:30:15Z", "2026-01-15T10:30:15")]
    [InlineData("2026-01-15T10:30:15+02:00", "2026-01-15T08:30:15")]
    public void Validate_DateInIsoFormat_ParsesAsUtc(string value, string expectedUtc)
    {
        var predicate = AssertValid<DateRangePredicate>(Validate(Field(WorkItemFieldDataType.Date), FieldConditionOp.Gte, value));

        var expected = DateTime.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, predicate.Min!.Value);
        Assert.Equal(DateTimeKind.Utc, predicate.Min.Value.Kind);
        Assert.Null(predicate.Max);
    }

    [Fact]
    public void Validate_DateTimeBetween_ResolvesToInclusiveRange()
    {
        var predicate = AssertValid<DateRangePredicate>(Validate(Field(WorkItemFieldDataType.DateTime), FieldConditionOp.Between, "2026-01-01", "2026-02-01T12:00:00Z"));

        Assert.Equal(new RangeBound<DateTime>(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), true), predicate.Min);
        Assert.Equal(new RangeBound<DateTime>(new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc), true), predicate.Max);
    }

    [Theory]
    [InlineData(FieldConditionOp.Equals, "15/01/2026")]
    [InlineData(FieldConditionOp.Equals, "Jan 15 2026")]
    [InlineData(FieldConditionOp.Equals, "2026-13-01")]
    [InlineData(FieldConditionOp.Between, "2026-02-01", "2026-01-01")]
    [InlineData(FieldConditionOp.Lt)]
    public void Validate_DateWithBadValues_IsAValuesIssue(FieldConditionOp op, params string[] values)
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.Date), op, values), "Values");

    #endregion

    #region Bool

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("True", true)]
    public void Validate_BoolEquals_ResolvesToBoolPredicate(string value, bool expected)
        => Assert.Equal(expected, AssertValid<BoolEqualsPredicate>(Validate(Field(WorkItemFieldDataType.Bool), FieldConditionOp.Equals, value)).Value);

    [Theory]
    [InlineData("yes")]
    [InlineData("1")]
    [InlineData("true", "false")]
    public void Validate_BoolWithBadValues_IsAValuesIssue(params string[] values)
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.Bool), FieldConditionOp.Equals, values), "Values");

    #endregion

    #region Option and MultiOption

    [Fact]
    public void Validate_OptionAnyOf_ResolvesToTheOptionIds()
    {
        var predicate = AssertValid<OptionAnyOfPredicate>(Validate(Field(WorkItemFieldDataType.Option, Low, Medium, High), FieldConditionOp.AnyOf, Low.Id.ToString(), High.Id.ToString()));

        Assert.Equal([Low.Id, High.Id], predicate.OptionIds);
    }

    [Theory]
    [InlineData(FieldConditionOp.Lt, new[] { 1 })]
    [InlineData(FieldConditionOp.Lte, new[] { 1, 2 })]
    [InlineData(FieldConditionOp.Gt, new[] { 3 })]
    [InlineData(FieldConditionOp.Gte, new[] { 2, 3 })]
    public void Validate_OptionRankComparison_ResolvesToTheOptionsOnThatSideOfTheRank(FieldConditionOp op, int[] expectedRanks)
    {
        var options = new[] { Low, Medium, High };

        var predicate = AssertValid<OptionAnyOfPredicate>(Validate(Field(WorkItemFieldDataType.Option, options), op, Medium.Id.ToString()));

        Assert.Equal(options.Where(o => expectedRanks.Contains(o.Rank)).Select(o => o.Id).Order(), predicate.OptionIds.Order());
    }

    [Fact]
    public void Validate_OptionRankComparisonWithSeveralValues_IsAValuesIssue()
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.Option, Low, Medium), FieldConditionOp.Gt, Low.Id.ToString(), Medium.Id.ToString()), "Values");

    [Fact]
    public void Validate_MultiOptionAnyOfAndAllOf_ResolveToTheirPredicates()
    {
        var definition = Field(WorkItemFieldDataType.MultiOption, Low, Medium);

        var anyOf = AssertValid<OptionAnyOfPredicate>(Validate(definition, FieldConditionOp.AnyOf, Low.Id.ToString()));
        var allOf = AssertValid<OptionAllOfPredicate>(Validate(definition, FieldConditionOp.AllOf, Low.Id.ToString(), Medium.Id.ToString()));

        Assert.Equal([Low.Id], anyOf.OptionIds);
        Assert.Equal([Low.Id, Medium.Id], allOf.OptionIds);
    }

    [Theory]
    [InlineData(WorkItemFieldDataType.Option, FieldConditionOp.AnyOf)]
    [InlineData(WorkItemFieldDataType.Option, FieldConditionOp.Lte)]
    [InlineData(WorkItemFieldDataType.MultiOption, FieldConditionOp.AnyOf)]
    [InlineData(WorkItemFieldDataType.MultiOption, FieldConditionOp.AllOf)]
    public void Validate_OptionNotOfTheField_IsAValuesIssue(WorkItemFieldDataType dataType, FieldConditionOp op)
    {
        var definition = Field(dataType, Low);

        AssertInvalid(Validate(definition, op, Guid.NewGuid().ToString()), "Values");
        AssertInvalid(Validate(definition, op, "not-a-guid"), "Values");
    }

    [Theory]
    [InlineData(WorkItemFieldDataType.Option, FieldConditionOp.AnyOf)]
    [InlineData(WorkItemFieldDataType.MultiOption, FieldConditionOp.AllOf)]
    public void Validate_OptionWithNoValues_IsAValuesIssue(WorkItemFieldDataType dataType, FieldConditionOp op)
        => AssertInvalid(Validate(Field(dataType, Low), op), "Values");

    #endregion

    #region User

    [Fact]
    public void Validate_UserAnyOf_ResolvesMeToTheCaller()
    {
        var predicate = AssertValid<UserAnyOfPredicate>(Validate(Field(WorkItemFieldDataType.User), FieldConditionOp.AnyOf, "me", ExistingUserId.ToString()));

        Assert.Equal([CallerId, ExistingUserId], predicate.UserIds);
    }

    [Theory]
    [InlineData]
    [InlineData("someone")]
    [InlineData("me", "00000000-0000-0000-0000-000000000001")]
    public void Validate_UserWithBadValues_IsAValuesIssue(params string[] values)
        => AssertInvalid(Validate(Field(WorkItemFieldDataType.User), FieldConditionOp.AnyOf, values), "Values");

    #endregion

    #region Several conditions and sort

    [Fact]
    public void Validate_SeveralConditions_KeepsOrderAndReportsEachInvalidOneByIndex()
    {
        var text = Field(WorkItemFieldDataType.Text);
        var number = Field(WorkItemFieldDataType.Number);
        var filter = new WorkItemFilter
        {
            Fields =
            [
                new WorkItemFieldCondition(text.Field.Id, FieldConditionOp.Equals, ["a"]),
                new WorkItemFieldCondition(number.Field.Id, FieldConditionOp.Gt, ["x"]),
                new WorkItemFieldCondition(Guid.NewGuid(), FieldConditionOp.IsEmpty, []),
            ],
        };

        var validation = WorkItemFilterValidator.Validate(
            filter,
            null,
            new Dictionary<Guid, FilterFieldDefinition> { [text.Field.Id] = text, [number.Field.Id] = number },
            new HashSet<Guid>(),
            CallerId);

        Assert.Collection(
            validation.FieldPredicates,
            p => Assert.IsType<TextEqualsPredicate>(p),
            p => Assert.IsType<MatchNothingPredicate>(p),
            p => Assert.IsType<MatchNothingPredicate>(p));
        Assert.Equal(["Filter.Fields[1].Values", "Filter.Fields[2].FieldId"], validation.Issues.Select(i => i.Key));
    }

    [Theory]
    [InlineData(WorkItemFieldDataType.Text)]
    [InlineData(WorkItemFieldDataType.Number)]
    [InlineData(WorkItemFieldDataType.Date)]
    [InlineData(WorkItemFieldDataType.DateTime)]
    [InlineData(WorkItemFieldDataType.Bool)]
    [InlineData(WorkItemFieldDataType.Option)]
    [InlineData(WorkItemFieldDataType.User)]
    public void Validate_SortBySortableField_ResolvesWithItsDataType(WorkItemFieldDataType dataType)
    {
        var definition = Field(dataType);

        var validation = ValidateSort(new WorkItemSort(WorkItemSortBy.Field, definition.Field.Id, SortDirection.Desc), definition);

        Assert.Empty(validation.Issues);
        Assert.Equal(new ResolvedWorkItemSort(WorkItemSortBy.Field, definition.Field.Id, dataType, Descending: true), validation.Sort);
    }

    [Fact]
    public void Validate_SortByBuiltInKey_ResolvesWithoutAField()
    {
        var validation = ValidateSort(new WorkItemSort(WorkItemSortBy.Points, null, SortDirection.Asc), Field(WorkItemFieldDataType.Text));

        Assert.Equal(new ResolvedWorkItemSort(WorkItemSortBy.Points, null, null, Descending: false), validation.Sort);
    }

    [Fact]
    public void Validate_NoSort_ResolvesToDefaultOrder()
        => Assert.Null(ValidateSort(null, Field(WorkItemFieldDataType.Text)).Sort);

    [Fact]
    public void Validate_SortByMultiOptionMissingOrUnknownField_IsASortIssueAndFallsBackToDefaultOrder()
    {
        var multiOption = Field(WorkItemFieldDataType.MultiOption);

        foreach (var sort in new[]
                 {
                     new WorkItemSort(WorkItemSortBy.Field, multiOption.Field.Id, SortDirection.Asc),
                     new WorkItemSort(WorkItemSortBy.Field, null, SortDirection.Asc),
                     new WorkItemSort(WorkItemSortBy.Field, Guid.NewGuid(), SortDirection.Asc),
                 })
        {
            var validation = ValidateSort(sort, multiOption);

            Assert.Null(validation.Sort);
            var issue = Assert.Single(validation.Issues);
            Assert.Equal("Sort.FieldId", issue.Key);
            Assert.True(issue.IsSort);
        }
    }

    private static WorkItemFilterValidation ValidateSort(WorkItemSort? sort, FilterFieldDefinition definition)
        => WorkItemFilterValidator.Validate(
            new WorkItemFilter(),
            sort,
            new Dictionary<Guid, FilterFieldDefinition> { [definition.Field.Id] = definition },
            new HashSet<Guid>(),
            CallerId);

    #endregion
}
