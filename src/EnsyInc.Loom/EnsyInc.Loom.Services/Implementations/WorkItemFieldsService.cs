using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class WorkItemFieldsService(
    IWorkItemFieldRepo fieldValueRepo,
    IWorkItemRepo workItemRepo,
    ITplWorkItemFieldRepo tplFieldRepo,
    ITplWorkItemFieldOptionRepo tplFieldOptionRepo,
    IUserRepo userRepo,
    IUnitOfWork unitOfWork,
    WorkItemHistoryWriter historyWriter,
    ProjectAccess projectAccess) : IWorkItemFieldsService
{
    public async Task<Result<IEnumerable<WorkItemField>>> ListFieldValues(Caller caller, Guid workItemId, CancellationToken ct)
    {
        var workItemResult = await GetWorkItem(caller, workItemId, ProjectRole.Viewer, ct);
        if (workItemResult.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemField>>(workItemResult.Error);
        }

        var result = await fieldValueRepo.GetManyByExpression(f => f.WorkItemId == workItemId, ct);
        return result.HasError
            ? Result.FromError<IEnumerable<WorkItemField>>(new UnexpectedError())
            : Result.Ok(result.Data.Select(e => e.ToCoreModel()));
    }

    public async Task<Result<WorkItemField>> SetFieldValue(Caller caller, WorkItemField value, CancellationToken ct)
    {
        var contextCheck = await ValidateFieldContext(caller, value.WorkItemId, value.FieldId, ct);
        if (contextCheck.HasError)
        {
            return Result.FromError<WorkItemField>(contextCheck.Error);
        }

        var field = contextCheck.Data;

        if (field.DataType == WorkItemFieldDataType.MultiOption)
        {
            return Result.FromError<WorkItemField>(new FieldValueTypeMismatchError(value.FieldId));
        }

        if (!WorkItemFieldValueValidator.MatchesDataType(field.DataType, value))
        {
            return Result.FromError<WorkItemField>(new FieldValueTypeMismatchError(value.FieldId));
        }

        if (field.DataType == WorkItemFieldDataType.Option)
        {
            var optionResult = await tplFieldOptionRepo.GetById(value.ValueOptionId!.Value, ct);
            if (optionResult.HasError || optionResult.Data.FieldId != field.Id)
            {
                return Result.FromError<WorkItemField>(new OptionNotValidForFieldError(field.Id, value.ValueOptionId!.Value));
            }
        }

        var existing = await fieldValueRepo.GetByExpression(f => f.WorkItemId == value.WorkItemId && f.FieldId == value.FieldId, ct);
        if (existing.HasError && existing.Error is not EntityNotFoundError<WorkItemFieldEntity>)
        {
            return Result.FromError<WorkItemField>(new UnexpectedError());
        }

        var existingEntity = existing.HasError ? null : existing.Data;
        var oldValue = existingEntity?.ToCoreModel();

        // Setting the value the field already has still runs the update, but records nothing.
        var changes = new List<RevisionChange>();
        if (oldValue is null || !RevisionSnapshots.SameFieldValue(oldValue, value))
        {
            var labels = await RevisionSnapshots.LoadFieldRefLabels(oldValue is null ? [value] : [oldValue, value], tplFieldOptionRepo, userRepo, ct);
            if (labels.HasError)
            {
                return Result.FromError<WorkItemField>(labels.Error);
            }

            changes.Add(RevisionSnapshots.FieldChange(field.Id, oldValue, value, labels.Data));
        }

        WorkItemField? saved = null;
        var lostInsertRace = false;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            if (existingEntity is null)
            {
                var insertResult = await fieldValueRepo.Insert(value.ToEntityModel(), ct);
                if (insertResult.HasError)
                {
                    // A concurrent set inserted the value first; that call recorded its own change.
                    lostInsertRace = insertResult.Error is UniqueConstraintViolationError;
                    return lostInsertRace ? Result.Ok() : Result.FromError(new UnexpectedError());
                }

                saved = insertResult.Data.ToCoreModel();
            }
            else
            {
                var updateResult = await UpdateFieldValue(existingEntity, value, ct);
                if (updateResult.HasError)
                {
                    return Result.FromError(updateResult.Error);
                }

                saved = updateResult.Data;
            }

            return await historyWriter.Record(value.WorkItemId, caller.UserId, WorkItemRevisionKind.Updated, changes, ct);
        }, ct);

        if (transactionResult.HasError)
        {
            return Result.FromError<WorkItemField>(transactionResult.Error);
        }

        return lostInsertRace
            ? await GetFieldValue(value.WorkItemId, value.FieldId, ct)
            : Result.Ok(saved!);
    }

    public async Task<Result<WorkItemField>> AddMultiOptionValue(Caller caller, Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct)
    {
        var contextCheck = await ValidateFieldContext(caller, workItemId, fieldId, ct);
        if (contextCheck.HasError)
        {
            return Result.FromError<WorkItemField>(contextCheck.Error);
        }

        if (contextCheck.Data.DataType != WorkItemFieldDataType.MultiOption)
        {
            return Result.FromError<WorkItemField>(new FieldValueTypeMismatchError(fieldId));
        }

        var optionResult = await tplFieldOptionRepo.GetById(optionId, ct);
        if (optionResult.HasError || optionResult.Data.FieldId != fieldId)
        {
            return Result.FromError<WorkItemField>(new OptionNotValidForFieldError(fieldId, optionId));
        }

        var existing = await fieldValueRepo.GetByExpression(f => f.WorkItemId == workItemId && f.FieldId == fieldId && f.ValueOptionId == optionId, ct);
        if (!existing.HasError)
        {
            return Result.Ok(existing.Data.ToCoreModel());
        }

        if (existing.Error is not EntityNotFoundError<WorkItemFieldEntity>)
        {
            return Result.FromError<WorkItemField>(new UnexpectedError());
        }

        var change = new RevisionChange(WorkItemRevisionProperty.Field, null, null, optionId, optionResult.Data.Label, FieldId: fieldId);
        var toInsert = new WorkItemField { WorkItemId = workItemId, FieldId = fieldId, ValueOptionId = optionId };
        WorkItemField? inserted = null;
        var lostInsertRace = false;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var insertResult = await fieldValueRepo.Insert(toInsert.ToEntityModel(), ct);
            if (insertResult.HasError)
            {
                // A concurrent add selected the option first; that call recorded its own change.
                lostInsertRace = insertResult.Error is UniqueConstraintViolationError;
                return lostInsertRace ? Result.Ok() : Result.FromError(new UnexpectedError());
            }

            inserted = insertResult.Data.ToCoreModel();

            return await historyWriter.Record(workItemId, caller.UserId, WorkItemRevisionKind.Updated, [change], ct);
        }, ct);

        if (transactionResult.HasError)
        {
            return Result.FromError<WorkItemField>(transactionResult.Error);
        }

        return lostInsertRace
            ? await GetMultiOptionValue(workItemId, fieldId, optionId, ct)
            : Result.Ok(inserted!);
    }

    public async Task<Result> RemoveMultiOptionValue(Caller caller, Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct)
    {
        // An item that doesn't exist has no option selected, so there is nothing to remove (idempotent).
        var workItemResult = await workItemRepo.GetById(workItemId, ct);
        if (workItemResult.HasError)
        {
            return workItemResult.Error is EntityNotFoundError<WorkItemEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        // Likewise an item in a project the caller can't see, which to them doesn't exist.
        var access = await projectAccess.RequireForDelete(caller, workItemResult.Data.ProjectId, ProjectRole.Contributor, ct);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        if (!access.Data)
        {
            return Result.Ok();
        }

        var existing = await fieldValueRepo.GetByExpression(f => f.WorkItemId == workItemId && f.FieldId == fieldId && f.ValueOptionId == optionId, ct);
        if (existing.HasError)
        {
            return existing.Error is EntityNotFoundError<WorkItemFieldEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        var fieldResult = await tplFieldRepo.GetById(fieldId, ct);
        if (fieldResult.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        if (fieldResult.Data.Required)
        {
            // A required MultiOption field must keep at least one selected option.
            var selected = await fieldValueRepo.GetManyByExpression(f => f.WorkItemId == workItemId && f.FieldId == fieldId, ct);
            if (selected.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            if (selected.Data.Count() <= 1)
            {
                return Result.FromError(new RequiredFieldCannotBeClearedError(fieldId));
            }
        }

        return await DeleteAndRecord(existing.Data, caller.UserId, ct);
    }

    public async Task<Result> DeleteFieldValue(Caller caller, Guid workItemId, Guid fieldId, CancellationToken ct)
    {
        // An item that doesn't exist has no value to clear (idempotent).
        var workItemResult = await workItemRepo.GetById(workItemId, ct);
        if (workItemResult.HasError)
        {
            return workItemResult.Error is EntityNotFoundError<WorkItemEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        // Likewise an item in a project the caller can't see, which to them doesn't exist.
        var access = await projectAccess.RequireForDelete(caller, workItemResult.Data.ProjectId, ProjectRole.Contributor, ct);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        if (!access.Data)
        {
            return Result.Ok();
        }

        var fieldResult = await tplFieldRepo.GetById(fieldId, ct);
        if (fieldResult.HasError || fieldResult.Data.TypeId != workItemResult.Data.TypeId)
        {
            return Result.FromError(new FieldNotInWorkItemTypeError(fieldId));
        }

        var field = fieldResult.Data;
        if (field.DataType == WorkItemFieldDataType.MultiOption)
        {
            return Result.FromError(new FieldValueTypeMismatchError(fieldId));
        }

        var existing = await fieldValueRepo.GetByExpression(f => f.WorkItemId == workItemId && f.FieldId == fieldId, ct);
        if (existing.HasError)
        {
            return existing.Error is EntityNotFoundError<WorkItemFieldEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        if (field.Required)
        {
            return Result.FromError(new RequiredFieldCannotBeClearedError(fieldId));
        }

        return await DeleteAndRecord(existing.Data, caller.UserId, ct);
    }

    /// <summary>
    /// Soft-deletes a field value row and records its removal. Losing a race with a concurrent
    /// delete of the same row is success (idempotent), and records nothing.
    /// </summary>
    private async Task<Result> DeleteAndRecord(WorkItemFieldEntity existing, Guid actorId, CancellationToken ct)
    {
        var oldValue = existing.ToCoreModel();
        var labels = await RevisionSnapshots.LoadFieldRefLabels([oldValue], tplFieldOptionRepo, userRepo, ct);
        if (labels.HasError)
        {
            return Result.FromError(labels.Error);
        }

        var change = RevisionSnapshots.FieldChange(existing.FieldId, oldValue, null, labels.Data);

        return await unitOfWork.RunInTransaction(async () =>
        {
            var deleteResult = await fieldValueRepo.SoftDelete(existing.Id, ct);
            if (deleteResult.HasError)
            {
                return deleteResult.Error switch
                {
                    DeleteOperationFailedError => Result.Ok(),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            return await historyWriter.Record(existing.WorkItemId, actorId, WorkItemRevisionKind.Updated, [change], ct);
        }, ct);
    }

    /// <summary>
    /// Checks that the caller can change <paramref name="workItemId"/>'s field values (Contributor in its project)
    /// and that <paramref name="fieldId"/> is a field of its type.
    /// </summary>
    private async Task<Result<TplWorkItemFieldEntity>> ValidateFieldContext(Caller caller, Guid workItemId, Guid fieldId, CancellationToken ct)
    {
        var workItemResult = await GetWorkItem(caller, workItemId, ProjectRole.Contributor, ct);
        if (workItemResult.HasError)
        {
            return Result.FromError<TplWorkItemFieldEntity>(workItemResult.Error);
        }

        var fieldResult = await tplFieldRepo.GetById(fieldId, ct);
        if (fieldResult.HasError || fieldResult.Data.TypeId != workItemResult.Data.TypeId)
        {
            return Result.FromError<TplWorkItemFieldEntity>(new FieldNotInWorkItemTypeError(fieldId));
        }

        return Result.Ok(fieldResult.Data);
    }

    /// <summary>
    /// Loads the item, then checks the caller has at least <paramref name="required"/> in its project. A missing
    /// item and one in a project the caller can't see both fail with <see cref="WorkItemNotFoundError"/>.
    /// </summary>
    private async Task<Result<WorkItemEntity>> GetWorkItem(Caller caller, Guid workItemId, ProjectRole required, CancellationToken ct)
    {
        var workItemResult = await workItemRepo.GetById(workItemId, ct);
        if (workItemResult.HasError)
        {
            return workItemResult.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError<WorkItemEntity>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItemEntity>(new UnexpectedError()),
            };
        }

        var access = await projectAccess.Require(caller, workItemResult.Data.ProjectId, required, ct, new WorkItemNotFoundError());

        return access.HasError
            ? Result.FromError<WorkItemEntity>(access.Error)
            : Result.Ok(workItemResult.Data);
    }

    private async Task<Result<WorkItemField>> UpdateFieldValue(WorkItemFieldEntity existing, WorkItemField value, CancellationToken ct)
    {
        var updateResult = await fieldValueRepo.Update(existing.Id, updates =>
        {
            updates.AddUpdate(f => f.ValueText, _ => value.ValueText);
            updates.AddUpdate(f => f.ValueNumber, _ => value.ValueNumber);
            updates.AddUpdate(f => f.ValueDate, _ => value.ValueDate);
            updates.AddUpdate(f => f.ValueBool, _ => value.ValueBool);
            updates.AddUpdate(f => f.ValueOptionId, _ => value.ValueOptionId);
            updates.AddUpdate(f => f.ValueUserId, _ => value.ValueUserId);
        }, ct);

        if (updateResult.HasError)
        {
            return Result.FromError<WorkItemField>(new UnexpectedError());
        }

        return Result.Ok(existing.ToCoreModel() with
        {
            ValueText = value.ValueText,
            ValueNumber = value.ValueNumber,
            ValueDate = value.ValueDate,
            ValueBool = value.ValueBool,
            ValueOptionId = value.ValueOptionId,
            ValueUserId = value.ValueUserId,
            UpdatedAt = DateTime.UtcNow,
        });
    }

    private async Task<Result<WorkItemField>> GetFieldValue(Guid workItemId, Guid fieldId, CancellationToken ct)
    {
        var result = await fieldValueRepo.GetByExpression(f => f.WorkItemId == workItemId && f.FieldId == fieldId, ct);
        return result.HasError
            ? Result.FromError<WorkItemField>(new UnexpectedError())
            : Result.Ok(result.Data.ToCoreModel());
    }

    private async Task<Result<WorkItemField>> GetMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct)
    {
        var result = await fieldValueRepo.GetByExpression(f => f.WorkItemId == workItemId && f.FieldId == fieldId && f.ValueOptionId == optionId, ct);
        return result.HasError
            ? Result.FromError<WorkItemField>(new UnexpectedError())
            : Result.Ok(result.Data.ToCoreModel());
    }
}
