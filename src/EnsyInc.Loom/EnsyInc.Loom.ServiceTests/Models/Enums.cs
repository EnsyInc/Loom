namespace EnsyInc.Loom.ServiceTests.Models;

// Deliberately independent copies of the Api/Core enums (not a shared reference) so a breaking
// wire-contract change (renamed/removed member) fails deserialization here instead of silently
// staying in sync because it's literally the same type. See Models/ErrorResponse.cs for the same
// reasoning applied to the response/request records.

public enum StatusCategory
{
    ToDo = 0,
    InProgress = 1,
    Done = 2,
}

public enum WorkItemFieldDataType
{
    Text = 0,
    Number = 1,
    Date = 2,
    DateTime = 3,
    Bool = 4,
    Option = 5,
    MultiOption = 6,
    User = 7,
}

public enum WorkItemRevisionKind
{
    Created = 0,
    Updated = 1,
    Deleted = 2,
}

public enum WorkItemRevisionProperty
{
    Title = 0,
    Description = 1,
    Points = 2,
    AssignedTo = 3,
    Status = 4,
    Parent = 5,
    Field = 6,
    Link = 7,
    Sprint = 8,
}

public enum SprintState
{
    Planned = 0,
    Active = 1,
    Closed = 2,
}

public enum FieldConditionOp
{
    Equals = 0,
    Contains = 1,
    Lt = 2,
    Lte = 3,
    Gt = 4,
    Gte = 5,
    Between = 6,
    AnyOf = 7,
    AllOf = 8,
    IsEmpty = 9,
    IsNotEmpty = 10,
}

public enum WorkItemSortBy
{
    Number = 0,
    Title = 1,
    Points = 2,
    CreatedAt = 3,
    UpdatedAt = 4,
    Status = 5,
    Field = 6,
}

public enum SortDirection
{
    Asc = 0,
    Desc = 1,
}

public enum SprintExitReason
{
    Completed = 0,
    CarriedOver = 1,
    ReturnedToBacklog = 2,
    Removed = 3,
    ItemDeleted = 4,
}

public enum ProjectRole
{
    Viewer = 0,
    Contributor = 1,
    Admin = 2,
}
