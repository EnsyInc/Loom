using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// Checks that a <see cref="WorkItemField"/> has exactly one typed value set, and that it's the
/// one matching the field's declared <see cref="WorkItemFieldDataType"/>. Shared by every service
/// that accepts field values, whether supplied at work item creation or set afterward.
/// </summary>
internal static class WorkItemFieldValueValidator
{
    public static bool MatchesDataType(WorkItemFieldDataType dataType, WorkItemField value)
    {
        if (CountSetValues(value) != 1)
        {
            return false;
        }

        return dataType switch
        {
            WorkItemFieldDataType.Text => value.ValueText is not null,
            WorkItemFieldDataType.Number => value.ValueNumber is not null,
            WorkItemFieldDataType.Date or WorkItemFieldDataType.DateTime => value.ValueDate is not null,
            WorkItemFieldDataType.Bool => value.ValueBool is not null,
            WorkItemFieldDataType.Option or WorkItemFieldDataType.MultiOption => value.ValueOptionId is not null,
            WorkItemFieldDataType.User => value.ValueUserId is not null,
            _ => false,
        };
    }

    private static int CountSetValues(WorkItemField value)
    {
        var count = 0;
        if (value.ValueText is not null)
        {
            count++;
        }

        if (value.ValueNumber is not null)
        {
            count++;
        }

        if (value.ValueDate is not null)
        {
            count++;
        }

        if (value.ValueBool is not null)
        {
            count++;
        }

        if (value.ValueOptionId is not null)
        {
            count++;
        }

        if (value.ValueUserId is not null)
        {
            count++;
        }

        return count;
    }
}
