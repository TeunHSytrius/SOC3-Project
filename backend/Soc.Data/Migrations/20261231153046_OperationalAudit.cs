using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soc.Data.Migrations
{
    /// <inheritdoc />
    public partial class OperationalAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActorType",
                schema: "platform",
                table: "Audit",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ObjectId",
                schema: "platform",
                table: "Audit",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ObjectType",
                schema: "platform",
                table: "Audit",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Result",
                schema: "platform",
                table: "Audit",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ScopeId",
                schema: "platform",
                table: "Audit",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActorType",
                schema: "platform",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "ObjectId",
                schema: "platform",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "ObjectType",
                schema: "platform",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "Result",
                schema: "platform",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "ScopeId",
                schema: "platform",
                table: "Audit");
        }
    }
}
