namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// How a <see cref="WorkItemFieldCondition"/> compares a work item's value of a custom field.
/// Which operators a field accepts depends on its <see cref="WorkItemFieldDataType"/>.
/// </summary>
public enum FieldConditionOp
{
    /// <summary>
    /// The value equals the single condition value (Text, Number, Date, Bool).
    /// </summary>
    Equals = 0,

    /// <summary>
    /// The text value contains the single condition value (Text).
    /// </summary>
    Contains = 1,

    /// <summary>
    /// The value is less than the condition value (Number, Date; Option by rank).
    /// </summary>
    Lt = 2,

    /// <summary>
    /// The value is less than or equal to the condition value (Number, Date; Option by rank).
    /// </summary>
    Lte = 3,

    /// <summary>
    /// The value is greater than the condition value (Number, Date; Option by rank).
    /// </summary>
    Gt = 4,

    /// <summary>
    /// The value is greater than or equal to the condition value (Number, Date; Option by rank).
    /// </summary>
    Gte = 5,

    /// <summary>
    /// The value lies between the two condition values, inclusive (Number, Date).
    /// </summary>
    Between = 6,

    /// <summary>
    /// The value is any of the condition values (Option, MultiOption, User).
    /// </summary>
    AnyOf = 7,

    /// <summary>
    /// The values include every one of the condition values (MultiOption).
    /// </summary>
    AllOf = 8,

    /// <summary>
    /// The item's type has the field, and the item has no value for it (any data type).
    /// </summary>
    IsEmpty = 9,

    /// <summary>
    /// The item has a value for the field (any data type).
    /// </summary>
    IsNotEmpty = 10,
}
