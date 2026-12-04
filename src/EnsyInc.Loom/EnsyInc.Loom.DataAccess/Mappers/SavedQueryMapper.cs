using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class SavedQueryMapper
{
    // Enums are stored by name, so reordering an enum's members can't change what a stored query means.
    private static readonly JsonSerializerOptions DefinitionJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    extension(SavedQueryEntity entity)
    {
        public SavedQuery ToCoreModel()
        {
            var definition = JsonSerializer.Deserialize<SavedQueryDefinition>(entity.Definition, DefinitionJsonOptions)
                ?? throw new InvalidOperationException($"Saved query {entity.Id} has an empty definition.");

            return new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                OwnerId = entity.OwnerId,
                Name = entity.Name,
                ProjectId = entity.ProjectId,
                IsShared = entity.IsShared,
                Filter = definition.Filter ?? new WorkItemFilter(),
                Sort = definition.Sort,
            };
        }
    }

    extension(SavedQuery coreModel)
    {
        public SavedQueryEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                OwnerId = coreModel.OwnerId,
                Name = coreModel.Name,
                ProjectId = coreModel.ProjectId,
                IsShared = coreModel.IsShared,
                Definition = SerializeDefinition(coreModel.Filter, coreModel.Sort),
            };
    }

    /// <summary>The JSON stored in <see cref="SavedQueryEntity.Definition"/> for this filter and sort.</summary>
    public static string SerializeDefinition(WorkItemFilter filter, WorkItemSort? sort)
        => JsonSerializer.Serialize(new SavedQueryDefinition(filter, sort), DefinitionJsonOptions);

    private sealed record SavedQueryDefinition(WorkItemFilter? Filter, WorkItemSort? Sort);
}
