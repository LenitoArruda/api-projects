using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApiProjetos.Migrations
{
    /// <inheritdoc />
    public partial class AddSkillCapabilitiesAndProjectSkillUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "Capabilities",
                table: "Skills",
                type: "text[]",
                nullable: false,
                defaultValueSql: "ARRAY[]::text[]");

            migrationBuilder.AddColumn<List<string>>(
                name: "CapabilitiesBr",
                table: "Skills",
                type: "text[]",
                nullable: false,
                defaultValueSql: "ARRAY[]::text[]");

            migrationBuilder.AddColumn<string>(
                name: "Usage",
                table: "ProjectSkill",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UsageBr",
                table: "ProjectSkill",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Capabilities",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "CapabilitiesBr",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "Usage",
                table: "ProjectSkill");

            migrationBuilder.DropColumn(
                name: "UsageBr",
                table: "ProjectSkill");
        }
    }
}
