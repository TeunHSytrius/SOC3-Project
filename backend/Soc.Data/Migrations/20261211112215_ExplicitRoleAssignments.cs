using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soc.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExplicitRoleAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_Scopes_ScopeId",
                schema: "platform",
                table: "Assignments");

            migrationBuilder.DropIndex(
                name: "IX_Scopes_TenantId",
                schema: "platform",
                table: "Scopes");

            migrationBuilder.DropIndex(
                name: "IX_Assignments_ScopeId",
                schema: "platform",
                table: "Assignments");

            migrationBuilder.DropIndex(
                name: "IX_Assignments_UserId_ScopeId",
                schema: "platform",
                table: "Assignments");

            migrationBuilder.AddColumn<bool>(
                name: "IsPrimary",
                schema: "platform",
                table: "Assignments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Role",
                schema: "platform",
                table: "Assignments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Scopes_TenantId_Id",
                schema: "platform",
                table: "Scopes",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "PlatformRoleAssignments",
                schema: "platform",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CanReadAudit = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformRoleAssignments", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_PlatformRoleAssignments_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "platform",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                UPDATE assignment
                SET [IsPrimary] = 1,
                    [Role] = CASE WHEN DATALENGTH(account.[Role]) = DATALENGTH(RTRIM(account.[Role]))
                        AND account.[Role] COLLATE Latin1_General_100_BIN2 IN
                        (N'Analist', N'Senior analist', N'Klant', N'Accountmanager',
                         N'Ticket Intake Officer', N'Security Coordinator', N'System Owner', N'SOC-teamleider')
                        THEN account.[Role] END
                FROM [platform].[Assignments] assignment
                JOIN [platform].[AspNetUsers] account ON account.[Id] = assignment.[UserId];

                INSERT INTO [platform].[Assignments] ([Id], [UserId], [TenantId], [ScopeId], [Role], [IsPrimary])
                SELECT NEWID(), assignment.[UserId], assignment.[TenantId], assignment.[ScopeId], scoped.[Role], 0
                FROM [platform].[ScopedRoles] scoped
                JOIN [platform].[Assignments] assignment ON assignment.[Id] = scoped.[AssignmentId]
                WHERE DATALENGTH(scoped.[Role]) = DATALENGTH(RTRIM(scoped.[Role]))
                    AND scoped.[Role] COLLATE Latin1_General_100_BIN2 IN
                        (N'Analist', N'Senior analist', N'Klant', N'Accountmanager',
                         N'Ticket Intake Officer', N'Security Coordinator', N'System Owner', N'SOC-teamleider')
                    AND (assignment.[Role] IS NULL OR assignment.[Role] <> scoped.[Role]);

                INSERT INTO [platform].[PlatformRoleAssignments] ([UserId], [CanReadAudit])
                SELECT [Id], 0 FROM [platform].[AspNetUsers]
                WHERE [Role] COLLATE Latin1_General_100_BIN2 = N'Beheerder'
                    AND DATALENGTH([Role]) = DATALENGTH(N'Beheerder')
                    AND [IsActive] = 1 AND [DeletedAt] IS NULL;
                """);

            migrationBuilder.Sql("DROP TABLE [platform].[ScopedRoles];");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Assignments_ScopedRole", schema: "platform", table: "Assignments",
                sql: "([Role] IS NULL AND [IsPrimary] = 1) OR (DATALENGTH([Role]) = DATALENGTH(RTRIM([Role])) AND [Role] COLLATE Latin1_General_100_BIN2 IN (N'Analist', N'Senior analist', N'Klant', N'Accountmanager', N'Ticket Intake Officer', N'Security Coordinator', N'System Owner', N'SOC-teamleider') AND [Role] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_TenantId_ScopeId",
                schema: "platform",
                table: "Assignments",
                columns: new[] { "TenantId", "ScopeId" });

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_UserId_ScopeId",
                schema: "platform",
                table: "Assignments",
                columns: new[] { "UserId", "ScopeId" },
                unique: true,
                filter: "[IsPrimary] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_UserId_ScopeId_Role",
                schema: "platform",
                table: "Assignments",
                columns: new[] { "UserId", "ScopeId", "Role" },
                unique: true,
                filter: "[Role] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_Scopes_TenantId_ScopeId",
                schema: "platform",
                table: "Assignments",
                columns: new[] { "TenantId", "ScopeId" },
                principalSchema: "platform",
                principalTable: "Scopes",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "Restore the pre-migration backup to return to the previous role model.");
        }
    }
}
