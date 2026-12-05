# Loom — Data Model

Entity-relationship diagram of the core backend model, companion to
[high-level-design.md](high-level-design.md). Implemented so far: `Project`,
the `Tpl*` work item type templates and their links, `User`, `WorkItem`,
`WorkItemField`, `WorkItemRelType`, `WorkItemRel`, `WorkItemRevision`,
`WorkItemRevisionChange`, `Sprint`, `SprintWorkItem`, `SavedQuery` and
`ProjectMember` (phases 0–8 of [work-breakdown.md](work-breakdown.md)).

Design choices worth calling out before the diagram:

- **Work item types are shared definitions, used by reference.** The `Tpl*`
  tables (`TplWorkItem`, `TplWorkItemField`, `TplWorkItemFieldOption`,
  `TplWorkItemStatus`) define the schema once, at the app level. A project
  opts into the types it uses; nothing is copied. Editing a type changes it
  for every project that uses it, and a project cannot customize a type on
  its own.
- **Statuses are shared; workflows are per type.** A status (e.g. "In
  Progress") is one row used by any number of types. What differs per type
  is which transitions are allowed between them (`StatusTransition.typeId`)
  and where new items start (`TplWorkItem.initialStatusId`).
- **Custom field values are typed rows.** Each value is a `WorkItemField` row
  with one typed value column set, so values can be indexed, filtered, and
  checked with real foreign keys.
- **Parent/child is a column; every other link is an edge row.**
  `WorkItem.parentId` models the hierarchy. `WorkItemRel` holds peer links
  ("blocks", "relates to") typed by `WorkItemRelType`. Relationship types are
  global, so links between items in different projects need no extra
  structure.

```mermaid
%%{init: {'theme': 'dark'}}%%
erDiagram
    User {
        uuid id PK
        string entraObjectId "unique, Entra ID oid claim"
        string firstName
        string lastName
        string email
    }
    Project {
        uuid id PK
        string name
        string key
        int nextItemNumber
    }
    TplWorkItem {
        uuid id PK
        uuid initialStatusId FK
        string name
        string iconUrl
    }
    TplWorkItemField {
        uuid id PK
        uuid typeId FK
        string key
        string label
        string dataType
        bool required
        json defaultValue
    }
    TplWorkItemFieldOption {
        uuid id PK
        uuid fieldId FK
        string value
        string label
        int rank
    }
    TplWorkItemStatus {
        uuid id PK
        string name
        string category "ToDo|InProgress|Done"
    }
    StatusTransition {
        uuid id PK
        uuid typeId FK
        uuid fromStatusId FK
        uuid toStatusId FK
    }
    WorkItem {
        uuid id PK
        uuid projectId FK
        uuid typeId FK
        uuid statusId FK
        uuid sprintId FK
        uuid parentId FK
        uuid assignedToId FK
        uuid createdById FK
        int number
        string title
        string description
        decimal points
    }
    WorkItemField {
        uuid id PK
        uuid workItemId FK
        uuid fieldId FK
        string valueText
        decimal valueNumber
        datetime valueDate
        bool valueBool
        uuid valueOptionId FK
        uuid valueUserId FK
    }
    WorkItemRel {
        uuid id PK
        uuid typeId FK
        uuid sourceId FK
        uuid targetId FK
    }
    WorkItemRelType {
        uuid id PK
        string name
        string inverseName
    }
    Sprint {
        uuid id PK
        uuid projectId FK
        string name
        date startDate
        date endDate
        decimal capacity
        string state "Planned|Active|Closed"
        datetime startedAt
        datetime closedAt
    }
    SprintWorkItem {
        uuid id PK
        uuid sprintId FK
        uuid workItemId FK
        datetime joinedAt
        datetime leftAt
        string exitReason "Completed|CarriedOver|ReturnedToBacklog|Removed|ItemDeleted"
        uuid carriedOverFromSprintId FK
    }
    ProjectMember {
        uuid id PK
        uuid projectId FK
        uuid userId FK
        string role "Admin|Contributor|Viewer"
    }
    SavedQuery {
        uuid id PK
        uuid ownerId FK
        uuid projectId FK
        string name
        bool isShared
        json definition "filter + sort"
    }
    WorkItemRevision {
        uuid id PK
        uuid workItemId FK
        uuid changedById FK
        string kind "Created|Updated|Deleted"
    }
    WorkItemRevisionChange {
        uuid id PK
        uuid revisionId FK
        string property "Title|Description|Points|AssignedTo|Status|Parent|Field|Link|Sprint"
        uuid fieldId FK "Field changes only"
        uuid relTypeId FK "Link changes only"
        uuid oldRefId "referenced id, if any"
        uuid newRefId "referenced id, if any"
        string oldValue "display snapshot"
        string newValue "display snapshot"
    }

    Project }o--o{ TplWorkItem : uses
    Project ||--o{ Sprint : has
    Project ||--o{ WorkItem : has

    TplWorkItem ||--o{ TplWorkItemField : has
    TplWorkItem }o--o{ TplWorkItemStatus : uses
    TplWorkItem ||--o{ StatusTransition : allows
    TplWorkItem ||--o{ WorkItem : "type of"
    TplWorkItemStatus ||--o{ TplWorkItem : "initial status of"
    TplWorkItemField ||--o{ TplWorkItemFieldOption : allows

    StatusTransition }o--|| TplWorkItemStatus : "from"
    StatusTransition }o--|| TplWorkItemStatus : "to"

    TplWorkItemStatus ||--o{ WorkItem : "status of"
    Sprint |o--o{ WorkItem : "current sprint of"
    Sprint ||--o{ SprintWorkItem : "membership of"
    WorkItem ||--o{ SprintWorkItem : "stints of"
    User ||--o{ SavedQuery : owns
    Project ||--o{ ProjectMember : "members of"
    User ||--o{ ProjectMember : "member as"
    Project |o--o{ SavedQuery : "scopes"
    WorkItem |o--o{ WorkItem : "parent of"
    User |o--o{ WorkItem : "assigned to"
    User ||--o{ WorkItem : creates

    WorkItem ||--o{ WorkItemField : has
    TplWorkItemField ||--o{ WorkItemField : "value of"
    TplWorkItemFieldOption |o--o{ WorkItemField : "selected in"

    WorkItem ||--o{ WorkItemRevision : "history of"
    User ||--o{ WorkItemRevision : "changed by"
    WorkItemRevision ||--|{ WorkItemRevisionChange : has
    User |o--o{ WorkItemField : "selected in"

    WorkItemRelType ||--o{ WorkItemRel : "type of"
    WorkItem ||--o{ WorkItemRel : "source of"
    WorkItem ||--o{ WorkItemRel : "target of"
```

## Conventions

- **Logical model.** Column names are shown in camelCase with generic types;
  the physical schema follows the C# entities (PascalCase, `Guid`, EF
  mappings). Avoid the reserved word `User` as a table name (e.g. use
  `Users` or `AppUsers`).
- **Foreign keys are named `<role>Id`**, where the role is short when the
  table has one reference to the target (`typeId`, `statusId`, `fieldId`)
  and explicit when it has several (`fromStatusId` / `toStatusId`,
  `assignedToId` / `createdById`).
- **Many-to-many link tables are not drawn.** `Project ↔ TplWorkItem` and
  `TplWorkItem ↔ TplWorkItemStatus` each get a plain link table with the two
  foreign keys and nothing else.
- **Every table** also carries the base columns from `DbEntity`: `Id`,
  `CreatedAt`, `UpdatedAt`, and `DeletedAt` (soft delete). They are omitted
  from the diagram.
- **Nullable columns** (the diagram cannot show them):
  - `WorkItem.sprintId` — null means the item is in the backlog.
  - `WorkItem.parentId` — null means a top-level item.
  - `WorkItem.assignedToId` — null means unassigned.
  - `WorkItem.points` — null means not estimated, which is different from 0.
  - `WorkItemField` value columns — exactly one is set (see Invariants).
  - `WorkItemRelType.inverseName` — null means the type is symmetric.
  - `TplWorkItemField.defaultValue` — null means no default.
- **Soft delete and uniqueness.** Deleted rows stay in the table, so every
  unique index below must be filtered (`WHERE DeletedAt IS NULL`), or a
  deleted row will block re-creating something with the same name.

## Invariants

Enforced with unique indexes or check constraints where the database can
express them, otherwise in the service layer.

- `Project`:
  - `key` is unique and never changes after creation (it is the prefix of
    every item key, so changing it would break existing references).
  - `nextItemNumber` is read and incremented in the same transaction that
    inserts the work item. `MAX(number) + 1` is not safe under concurrent
    inserts.
- `TplWorkItem`:
  - `name` is unique.
  - `initialStatusId` is one of the statuses the type uses.
- `TplWorkItemStatus`: `name` is unique.
- `TplWorkItemField`:
  - `(typeId, key)` is unique, and `key` never changes after creation.
    Renaming a field only changes `label`.
  - `dataType` is one of a fixed set, initially
    `Text | Number | Date | Bool | Option | MultiOption | User`.
- `TplWorkItemFieldOption`: `(fieldId, value)` is unique. Only fields with
  an `Option` or `MultiOption` data type have options.
- `StatusTransition`:
  - `(typeId, fromStatusId, toStatusId)` is unique, and
    `fromStatusId <> toStatusId`.
  - Both statuses are ones the type uses.
- `WorkItem`:
  - `(projectId, number)` is unique.
  - The item's type is one of the project's types.
  - The item's status is one of its type's statuses. A new item starts in the
    type's `initialStatusId`, and a status change must follow one of the
    type's `StatusTransition` rows.
  - `sprintId`, when set, is a sprint of the item's project.
  - `parentId` is never the item itself, and the parent chain has no cycles
    (the service walks up the new parent's ancestors before saving).
- `WorkItemField`:
  - Exactly one value column is set, and it matches the field's `dataType`.
    A check constraint can enforce "exactly one"; matching the data type is
    service-enforced because the constraint cannot see the field definition.
  - `fieldId` belongs to the item's type.
  - `valueOptionId`, when set, is an option of `fieldId`.
  - `(workItemId, fieldId)` is unique, except for `MultiOption` fields, which
    store one row per selected option with `(workItemId, fieldId,
    valueOptionId)` unique.
  - Every `required` field of the type has a value.
- `WorkItemRel`:
  - `(typeId, sourceId, targetId)` is unique and `sourceId <> targetId`.
  - A symmetric type (null `inverseName`) stores one canonical row, lower id
    as source, so `A relates-to B` and `B relates-to A` cannot both exist.
  - Deleting a work item removes the links on both of its ends.
- `Sprint`:
  - `(projectId, name)` is unique, and `endDate >= startDate`.
  - At most one sprint per project has state `Active`.
- `SavedQuery`: `(ownerId, name)` is unique.
- `ProjectMember`: `(projectId, userId)` is unique, and a project that has
  members keeps at least one `Admin` (the last one can't be removed or
  demoted).
- `SprintWorkItem`: at most one open row (`leftAt` null) per work item, and
  it is for the item's current `sprintId`.
- `WorkItemRelType`: `name` is unique. It cannot be deleted while links use
  it, and it cannot switch between symmetric and directional (null ↔
  non-null `inverseName`) while links use it, since existing rows would no
  longer follow the canonical-row rule. Renaming is always allowed.

## Notes

- **Why types are used by reference.** Copying types into each project on
  adoption would need lineage back to the source, a versioning story for
  template edits, and rules for which project's copy a cross-project link
  uses. Sharing one definition removes all of that. The cost is that a
  project cannot customize a type, which is acceptable for a single-tenant
  tool.
- **`TplWorkItemStatus.category`** is the one part of a status the
  application understands; the name is user data. Boards, burndown, sprint
  close (which items carry over), "open items" queries, and resolving
  "blocked by" links all depend on it. `ToDo` / `InProgress` / `Done` (rather
  than a single `isDone` flag) also tells whether work has started, which
  gives cycle time and work-in-progress counts.
- **Board column order is not part of the model.** Users arrange their own
  boards. The default order, and the order used by API/MCP responses, is by
  `category`, then by name.
- **Custom field indexes.** Filtering on custom fields goes through indexes
  on `(fieldId, valueOptionId)`, `(fieldId, valueNumber)`,
  `(fieldId, valueDate)`, and `(fieldId, valueUserId)`.
  `TplWorkItemField.defaultValue` stays JSON because it is configuration and
  is never filtered on.
- **`TplWorkItemFieldOption.rank`** is a meaningful order, not a display
  preference: sorting by priority needs Low < Medium < High, and so do
  filters like "priority ≥ Medium". Sorting by `label` or by creation order
  gets this wrong.
- **Why the parent is a column.** The hierarchy is special-cased anyway
  (trees, roll-ups, cycle checks, grouping boards by epic). A single
  `parentId` column lets the database enforce "at most one parent", keeps
  subtree queries to a recursive CTE, and avoids a predefined "parent of" row
  in the user-editable `WorkItemRelType` table. Every remaining link type is
  many-to-many, so `WorkItemRelType` has no cardinality column.
- **`WorkItemRelType.inverseName`** is the label seen from the target side
  ("blocks" / "is blocked by").
- **Readable item keys** are `{Project.key}-{WorkItem.number}`, e.g.
  `LOOM-123`.
- **Sprints.** A work item holds its current sprint in `sprintId` (fast
  board and backlog queries). Every stint of an item in a sprint is also a
  `SprintWorkItem` row: when it joined, when and why it left, and, for a
  row opened by carryover, the sprint it was carried over from. So an item
  can have been in many sprints, and "was this carried over from the last
  sprint?" is a direct lookup. At most one row per item is open
  (`leftAt` null). Completed items keep their `sprintId` pointing at the
  sprint they finished in. Sprint moves are also logged as `Sprint` history
  changes, and burndown reads status and points over time from history.
  `Sprint.capacity` is in points and is set per sprint, because
  availability changes from sprint to sprint.
- **`WorkItem` is incomplete by design.** More built-in fields will be added
  as they are implemented.

## Open questions

1. **Work item history (built in phase 5).** An append-only record of who changed
   what, added once the core model is in place. It also provides status
   history and past sprint membership for burndown. Proposed shape: a
   `WorkItemRevision` per save (`workItemId`, `changedById`, `changedAt`)
   with one `WorkItemRevisionChange` per changed property (`property`,
   `fieldId` for custom fields, `oldValue`, `newValue`). To decide:
   - Grouped per save (two tables) or one flat change table.
   - Store referenced ids only (names resolved on read, so renames rewrite
     old history) or also snapshot the names.

   Whatever the shape, creation is logged as the first revision, and the
   service writes the item and its revision in one transaction.

   *Decided 2026-12-04 (phase 5):*
   - **Grouped per save** — `WorkItemRevision` (who, when, `kind`:
     Created / Updated / Deleted) with one `WorkItemRevisionChange` per
     changed property. `changedAt` is the revision's `CreatedAt`.
   - **Ids and a name snapshot.** A change stores the referenced ids
     (`oldRefId` / `newRefId`: status, user, parent, option, linked item) so
     burndown can look up status categories, plus `oldValue` / `newValue`
     display text captured at write time, so renaming a status or option
     later doesn't rewrite old history.
   - The `Created` revision lists the item's initial values (title, status,
     assignee, parent, points, description, field values) as changes from
     nothing.
   - A save that changes nothing writes no revision.
   - **Deleting an item** writes a final `Deleted` revision, and the history
     of a deleted item stays readable. Side effects are logged on the items
     they touch: orphaned children get a `Parent` change, and items on the
     other end of removed links get a `Link` change.
   - **Links** are logged on both items when created or removed, each
     labeled from that item's side.
   - Items created before phase 5 have no `Created` revision; their history
     starts at their first later change.
2. **Parent rules.** Can an item's parent be in another project? Is the
   hierarchy restricted by type (Epic → Story → Task), e.g. via an allowed
   parent type on `TplWorkItem`?
3. **Removing a type from a project** while live items still use it: block
   it, or allow it and leave the items as they are? *Decided 2026-12-04:
   blocked (409) while any live item in the project uses the type.*
4. **Sprint state and overlap.** Is a sprint's state (planned / active /
   closed) derived from its dates or stored explicitly? Can two sprints in
   the same project overlap?

   *Decided 2026-12-04 (phase 6):*
   - **Stored**, changed only by `POST /sprints/{id}/start` (Planned →
     Active) and `POST /sprints/{id}/close` (Active → Closed).
   - **At most one Active sprint per project** (filtered unique index).
     Planned sprints may overlap.
   - **Closing** carries unfinished items (status category not `Done`) over
     to the next sprint — the project's Planned sprint with the earliest
     start date — or back to the backlog if there is none, in one
     transaction. Done items stay with the closed sprint.
   - A Closed sprint can't be edited, deleted or moved into. A sprint can't
     be deleted while items are currently in it.
   - Burndown is computed per UTC day.
5. **Relationship pair rules.** Should a relationship type be restricted to
   certain pairs of work item types (e.g. only a Bug can block a Story)?
   *Decided 2026-12-04 (phase 4): no — any pair of items may use any
   relationship type, including across projects. Revisit only if a real
   workflow needs it; it would be a new link table between `WorkItemRelType`
   and `TplWorkItem`, so nothing built now blocks adding it later.*
6. **Saved queries.** Deferred until querying is designed. Custom field
   filters will run against the typed `WorkItemField` columns.

   *Decided 2026-12-04 (phase 7):*
   - **A structured filter**, run ad hoc with `POST /work-items/query`
     (`GET /work-items` is unchanged). Built-in parts: projects, types,
     statuses, status categories, assignee (users, `me`, unassigned),
     sprint (sprints, the active sprint, backlog) and parents. Custom field
     conditions use operators that fit the field's data type; options
     compare by `rank`, so "priority ≥ Medium" works. Parts are ANDed;
     values within a part are ORed. No nested boolean groups.
   - **`me` and "active sprint"** resolve when the query runs, so one saved
     query serves every user and every sprint.
   - **Sort** by one key (built-in or one custom field, empty values last)
     with a stable tie-break, and **offset/limit paging** with a total.
   - **`SavedQuery`** belongs to its creator and is private unless
     `isShared`; shared ones are visible to everyone, editable only by the
     owner. Names are unique per owner. An optional `projectId` ties it to
     one project; without it the query is cross-project.
   - The filter is stored as **JSON** (`definition`) and validated on save.
     A condition on a field or option deleted later matches nothing, and
     the results carry a warning.
7. **Board layouts.** Per-user column order can live in the front end at
   first. If a layout needs to follow a user across devices or be shared,
   it needs a board/view entity owned by a user and a project.
8. **Transition guards.** The design doc mentions rules on transitions (e.g.
   "assignee must be set"). Not modeled until automation rules are designed.
9. **Permissions.** The design doc says the permission model should exist
   before more people are added, but the model has no project membership or
   role table. Not needed for single-user, but decide before auth lands.

   *Decided 2026-12-05 (phase 8):*
   - **Site admins** hold the Entra app role `Loom.Admin` (read from the
     token; no table). They can do everything, and only they can change the
     shared configuration (types, statuses, workflows, fields, options,
     relationship types) or delete other users.
   - **Project roles** live in `ProjectMember`: `Viewer` reads, `Contributor`
     also changes work items, field values, links and sprints, `Admin` also
     edits/deletes the project, its type opt-ins and its members.
   - A project is **visible only to its members and site admins**. Lists and
     queries leave out other projects' items; a shared saved query runs with
     each caller's own visibility.
   - Anything in a project the caller can't see returns **404**, except
     deletes, which return **204** and change nothing (the same as deleting
     something that doesn't exist); visible but not allowed returns **403**.
     History also hides links and parents in projects the caller can't see.
   - Any signed-in user can create a project and becomes its `Admin`.
     Projects created before phase 8 have no members.
   - The last `Admin` of a project can't be removed or demoted (the check and
     the write run in one serializable transaction). Deleting a
     project or a user removes the matching memberships.
   - A link across projects needs `Contributor` on the source item's project
     and `Viewer` on the target's.
   - Project checks run in the service layer (the project an item belongs
     to is only known there), through one access helper. The site-admin-only
     configuration endpoints use an ASP.NET `SiteAdmin` policy, so a
     non-admin gets 403 before the request body is validated.
10. **Comments.** A transition guard like "requires a comment" implies a
    `Comment` entity that does not exist yet.
