using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnsyInc.Loom.Migrations.Migrations;

/// <inheritdoc />
public partial class AddWorkItemRelationships : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WorkItemRelTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                InverseName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItemRelTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WorkItemRels",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                TypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItemRels", x => x.Id);
                table.CheckConstraint("CK_WorkItemRel_SourceTargetDifferent", "[SourceId] <> [TargetId]");
                table.ForeignKey(
                    name: "FK_WorkItemRels_WorkItemRelTypes_TypeId",
                    column: x => x.TypeId,
                    principalTable: "WorkItemRelTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemRels_WorkItems_SourceId",
                    column: x => x.SourceId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkItemRels_WorkItems_TargetId",
                    column: x => x.TargetId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRels_SourceId",
            table: "WorkItemRels",
            column: "SourceId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRels_TargetId",
            table: "WorkItemRels",
            column: "TargetId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRels_TypeId_SourceId_TargetId",
            table: "WorkItemRels",
            columns: new[] { "TypeId", "SourceId", "TargetId" },
            unique: true,
            filter: "[DeletedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WorkItemRelTypes_Name",
            table: "WorkItemRelTypes",
            column: "Name",
            unique: true,
            filter: "[DeletedAt] IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WorkItemRels");

        migrationBuilder.DropTable(
            name: "WorkItemRelTypes");
    }
}
