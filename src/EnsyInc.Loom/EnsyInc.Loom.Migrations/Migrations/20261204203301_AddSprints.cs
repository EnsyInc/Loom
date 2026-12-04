using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnsyInc.Loom.Migrations.Migrations;

/// <inheritdoc />
public partial class AddSprints : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SprintId",
            table: "WorkItems",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Sprints",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                Capacity = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                State = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sprints", x => x.Id);
                table.CheckConstraint("CK_Sprint_EndNotBeforeStart", "[EndDate] >= [StartDate]");
                table.ForeignKey(
                    name: "FK_Sprints_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SprintWorkItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                SprintId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WorkItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                JoinedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LeftAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ExitReason = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                CarriedOverFromSprintId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "GETUTCDATE()"),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SprintWorkItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_SprintWorkItems_Sprints_CarriedOverFromSprintId",
                    column: x => x.CarriedOverFromSprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SprintWorkItems_Sprints_SprintId",
                    column: x => x.SprintId,
                    principalTable: "Sprints",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SprintWorkItems_WorkItems_WorkItemId",
                    column: x => x.WorkItemId,
                    principalTable: "WorkItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WorkItems_SprintId",
            table: "WorkItems",
            column: "SprintId");

        migrationBuilder.CreateIndex(
            name: "IX_Sprints_ProjectId_Active",
            table: "Sprints",
            column: "ProjectId",
            unique: true,
            filter: "[State] = N'Active' AND [DeletedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Sprints_ProjectId_Name",
            table: "Sprints",
            columns: new[] { "ProjectId", "Name" },
            unique: true,
            filter: "[DeletedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_SprintWorkItems_CarriedOverFromSprintId",
            table: "SprintWorkItems",
            column: "CarriedOverFromSprintId");

        migrationBuilder.CreateIndex(
            name: "IX_SprintWorkItems_SprintId",
            table: "SprintWorkItems",
            column: "SprintId");

        migrationBuilder.CreateIndex(
            name: "IX_SprintWorkItems_WorkItemId",
            table: "SprintWorkItems",
            column: "WorkItemId",
            unique: true,
            filter: "[LeftAt] IS NULL AND [DeletedAt] IS NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_WorkItems_Sprints_SprintId",
            table: "WorkItems",
            column: "SprintId",
            principalTable: "Sprints",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_WorkItems_Sprints_SprintId",
            table: "WorkItems");

        migrationBuilder.DropTable(
            name: "SprintWorkItems");

        migrationBuilder.DropTable(
            name: "Sprints");

        migrationBuilder.DropIndex(
            name: "IX_WorkItems_SprintId",
            table: "WorkItems");

        migrationBuilder.DropColumn(
            name: "SprintId",
            table: "WorkItems");
    }
}
