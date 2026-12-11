using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soc.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScopedRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScopedRoles",
                schema: "platform",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScopedRoles", x => new { x.AssignmentId, x.Role });
                    table.ForeignKey(
                        name: "FK_ScopedRoles_Assignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalSchema: "platform",
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScopedRoles",
                schema: "platform");
        }
    }
}
