using System.Globalization;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// Builds the display snapshots stored on <see cref="RevisionChange"/>s, and loads the names they
/// need. Every loader returns a dictionary keyed by id with an entry for each id it found; an id it
/// didn't find (e.g. a since-deleted row) is simply absent, so its snapshot value is left null
/// rather than failing the mutation being recorded.
/// </summary>
internal static class RevisionSnapshots
{
    public static string ItemKey(string projectKey, int number) => $"{projectKey}-{number}";

    public static string UserName(UserEntity user) => $"{user.FirstName} {user.LastName}";

    public static string? Points(decimal? points) => points?.ToString(CultureInfo.InvariantCulture);

    /// <summary>The entry for <paramref name="id"/> in a loader's result, or null if there's no id or no entry.</summary>
    public static string? Lookup(IReadOnlyDictionary<Guid, string> values, Guid? id)
        => id is null ? null : values.GetValueOrDefault(id.Value);

    /// <summary>The snapshot of one end of a link, as read from the other end: "{label} {Key}-{Number}".</summary>
    public static string LinkValue(string label, string? itemKey) => $"{label} {itemKey}";

    /// <summary>
    /// The ref id and display value of a field value. <paramref name="refLabels"/> maps option ids
    /// to option labels and user ids to full names (see <see cref="LoadFieldRefLabels"/>).
    /// </summary>
    public static (Guid? RefId, string? Value) FieldValue(WorkItemField value, IReadOnlyDictionary<Guid, string> refLabels)
    {
        if (value.ValueOptionId is { } optionId)
        {
            return (optionId, refLabels.GetValueOrDefault(optionId));
        }

        if (value.ValueUserId is { } userId)
        {
            return (userId, refLabels.GetValueOrDefault(userId));
        }

        if (value.ValueNumber is { } number)
        {
            return (null, number.ToString(CultureInfo.InvariantCulture));
        }

        if (value.ValueDate is { } date)
        {
            // Values read back from the db come out Unspecified, while request values are usually
            // Utc; pin both to Utc so old and new snapshots of the same date format identically.
            var utc = date.Kind == DateTimeKind.Local ? date.ToUniversalTime() : DateTime.SpecifyKind(date, DateTimeKind.Utc);
            return (null, utc.ToString("O", CultureInfo.InvariantCulture));
        }

        if (value.ValueBool is { } flag)
        {
            return (null, flag ? "true" : "false");
        }

        return (null, value.ValueText);
    }

    /// <summary>A field change from <paramref name="oldValue"/> to <paramref name="newValue"/>; either may be null (no value).</summary>
    public static RevisionChange FieldChange(Guid fieldId, WorkItemField? oldValue, WorkItemField? newValue, IReadOnlyDictionary<Guid, string> refLabels)
    {
        var (oldRefId, oldDisplay) = oldValue is null ? (null, null) : FieldValue(oldValue, refLabels);
        var (newRefId, newDisplay) = newValue is null ? (null, null) : FieldValue(newValue, refLabels);

        return new RevisionChange(WorkItemRevisionProperty.Field, oldRefId, oldDisplay, newRefId, newDisplay, FieldId: fieldId);
    }

    /// <summary>Whether two values of the same field hold the same value.</summary>
    public static bool SameFieldValue(WorkItemField a, WorkItemField b)
        => a.ValueText == b.ValueText
            && a.ValueNumber == b.ValueNumber
            && a.ValueDate == b.ValueDate
            && a.ValueBool == b.ValueBool
            && a.ValueOptionId == b.ValueOptionId
            && a.ValueUserId == b.ValueUserId;

    /// <summary>Loads the option labels and user names referenced by <paramref name="values"/>.</summary>
    public static async Task<Result<IReadOnlyDictionary<Guid, string>>> LoadFieldRefLabels(
        IEnumerable<WorkItemField> values,
        ITplWorkItemFieldOptionRepo optionRepo,
        IUserRepo userRepo,
        CancellationToken ct)
    {
        var valueList = values.ToList();
        var optionIds = valueList.Where(v => v.ValueOptionId is not null).Select(v => v.ValueOptionId!.Value).ToHashSet();
        var userIds = valueList.Select(v => v.ValueUserId);

        var labels = new Dictionary<Guid, string>();

        if (optionIds.Count > 0)
        {
            var options = await optionRepo.GetManyByExpression(o => optionIds.Contains(o.Id), ct);
            if (options.HasError)
            {
                return Result.FromError<IReadOnlyDictionary<Guid, string>>(new UnexpectedError());
            }

            foreach (var option in options.Data)
            {
                labels[option.Id] = option.Label;
            }
        }

        var userNames = await LoadUserNames(userIds, userRepo, ct);
        if (userNames.HasError)
        {
            return Result.FromError<IReadOnlyDictionary<Guid, string>>(userNames.Error);
        }

        foreach (var (id, name) in userNames.Data)
        {
            labels[id] = name;
        }

        return Result.Ok<IReadOnlyDictionary<Guid, string>>(labels);
    }

    /// <summary>Loads "FirstName LastName" for each of <paramref name="userIds"/> (nulls are skipped).</summary>
    public static async Task<Result<IReadOnlyDictionary<Guid, string>>> LoadUserNames(IEnumerable<Guid?> userIds, IUserRepo userRepo, CancellationToken ct)
    {
        var ids = userIds.Where(id => id is not null).Select(id => id!.Value).ToHashSet();
        if (ids.Count == 0)
        {
            return Result.Ok<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        var users = await userRepo.GetManyByExpression(u => ids.Contains(u.Id), ct);

        return users.HasError
            ? Result.FromError<IReadOnlyDictionary<Guid, string>>(new UnexpectedError())
            : Result.Ok<IReadOnlyDictionary<Guid, string>>(users.Data.ToDictionary(u => u.Id, UserName));
    }

    /// <summary>Loads the "{ProjectKey}-{Number}" key of each of <paramref name="items"/>.</summary>
    public static async Task<Result<IReadOnlyDictionary<Guid, string>>> LoadItemKeys(IEnumerable<WorkItemEntity> items, IProjectRepo projectRepo, CancellationToken ct)
    {
        var itemList = items.ToList();
        var projectIds = itemList.Select(i => i.ProjectId).ToHashSet();
        if (projectIds.Count == 0)
        {
            return Result.Ok<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        var projects = await projectRepo.GetManyByExpression(p => projectIds.Contains(p.Id), ct);
        if (projects.HasError)
        {
            return Result.FromError<IReadOnlyDictionary<Guid, string>>(new UnexpectedError());
        }

        var keyByProjectId = projects.Data.ToDictionary(p => p.Id, p => p.Key);
        var keys = itemList
            .DistinctBy(i => i.Id)
            .Where(i => keyByProjectId.ContainsKey(i.ProjectId))
            .ToDictionary(i => i.Id, i => ItemKey(keyByProjectId[i.ProjectId], i.Number));

        return Result.Ok<IReadOnlyDictionary<Guid, string>>(keys);
    }
}
