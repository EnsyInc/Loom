using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnsyInc.Loom.Migrations.Migrations;

/// <inheritdoc />
public partial class AddWorkItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Key",
            table: "Projects",
            type: "nvarchar(5)",
            maxLength: 5,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "NextItemNumber",
            table: "Projects",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "WorkItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AssignedToId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Points = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkItems_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItems_TplWorkItemStatuses_StatusId",
                    column: x => x.StatusId,
                    principalTable: "TplWorkItemStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItems_TplWorkItems_TypeId",
                    column: x => x.TypeId,
                    principalTable: "TplWorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItems_Users_AssignedToId",
                    column: x => x.AssignedToId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItems_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItems_WorkItems_ParentId",
                    column: x => x.ParentId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkItemFields",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                WorkItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FieldId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ValueText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ValueNumber = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                ValueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                ValueBool = table.Column<bool>(type: "bit", nullable: true),
                ValueOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ValueUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItemFields", x => x.Id);
                table.CheckConstraint("CK_WorkItemField_ExactlyOneValue", "(CASE WHEN [ValueText] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueNumber] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueDate] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueBool] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueOptionId] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueUserId] IS NOT NULL THEN 1 ELSE 0 END) = 1");
                table.ForeignKey(
                    name: "FK_WorkItemFields_TplWorkItemFieldOptions_ValueOptionId",
                    column: x => x.ValueOptionId,
                    principalTable: "TplWorkItemFieldOptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemFields_TplWorkItemFields_FieldId",
                    column: x => x.FieldId,
                    principalTable: "TplWorkItemFields",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemFields_Users_ValueUserId",
                    column: x => x.ValueUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemFields_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Projects_Key",
            table: "Projects",
            column: "Key",
            unique: true,
            filter: "[DeletedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_FieldId_ValueDate",
            table: "WorkItemFields",
            columns: new[] { "FieldId", "ValueDate" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_FieldId_ValueNumber",
            table: "WorkItemFields",
            columns: new[] { "FieldId", "ValueNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_FieldId_ValueOptionId",
            table: "WorkItemFields",
            columns: new[] { "FieldId", "ValueOptionId" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_FieldId_ValueUserId",
            table: "WorkItemFields",
            columns: new[] { "FieldId", "ValueUserId" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_ValueOptionId",
            table: "WorkItemFields",
            column: "ValueOptionId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_ValueUserId",
            table: "WorkItemFields",
            column: "ValueUserId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_WorkItemId_FieldId",
            table: "WorkItemFields",
            columns: new[] { "WorkItemId", "FieldId" },
            unique: true,
            filter: "[DeletedAt] IS NULL AND [ValueOptionId] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemFields_WorkItemId_FieldId_ValueOptionId",
            table: "WorkItemFields",
            columns: new[] { "WorkItemId", "FieldId", "ValueOptionId" },
            unique: true,
            filter: "[DeletedAt] IS NULL AND [ValueOptionId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_AssignedToId",
            table: "WorkItems",
            column: "AssignedToId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_CreatedById",
            table: "WorkItems",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_ParentId",
            table: "WorkItems",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_ProjectId_Number",
            table: "WorkItems",
            columns: new[] { "ProjectId", "Number" },
            unique: true,
            filter: "[DeletedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_StatusId",
            table: "WorkItems",
            column: "StatusId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_TypeId",
            table: "WorkItems",
            column: "TypeId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WorkItemFields");

        migrationBuilder.DropTable(
            name: "WorkItems");

        migrationBuilder.DropIndex(
            name: "IX_Projects_Key",
            table: "Projects");

        migrationBuilder.DropColumn(
            name: "Key",
            table: "Projects");

        migrationBuilder.DropColumn(
            name: "NextItemNumber",
            table: "Projects");
    }
}
