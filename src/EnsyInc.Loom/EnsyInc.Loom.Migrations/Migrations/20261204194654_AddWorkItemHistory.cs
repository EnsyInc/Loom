using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnsyInc.Loom.Migrations.Migrations;

/// <inheritdoc />
public partial class AddWorkItemHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WorkItemRevisions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                WorkItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ChangedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItemRevisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkItemRevisions_Users_ChangedById",
                    column: x => x.ChangedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemRevisions_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkItemRevisionChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Property = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                FieldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RelTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OldRefId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                NewRefId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OldValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                NewValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItemRevisionChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkItemRevisionChanges_TplWorkItemFields_FieldId",
                    column: x => x.FieldId,
                    principalTable: "TplWorkItemFields",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemRevisionChanges_WorkItemRelTypes_RelTypeId",
                    column: x => x.RelTypeId,
                    principalTable: "WorkItemRelTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemRevisionChanges_WorkItemRevisions_RevisionId",
                    column: x => x.RevisionId,
                    principalTable: "WorkItemRevisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRevisionChanges_FieldId",
            table: "WorkItemRevisionChanges",
            column: "FieldId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRevisionChanges_RelTypeId",
            table: "WorkItemRevisionChanges",
            column: "RelTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRevisionChanges_RevisionId",
            table: "WorkItemRevisionChanges",
            column: "RevisionId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRevisions_ChangedById",
            table: "WorkItemRevisions",
            column: "ChangedById");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRevisions_WorkItemId_CreatedAt",
            table: "WorkItemRevisions",
            columns: new[] { "WorkItemId", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WorkItemRevisionChanges");

        migrationBuilder.DropTable(
            name: "WorkItemRevisions");
    }
}
