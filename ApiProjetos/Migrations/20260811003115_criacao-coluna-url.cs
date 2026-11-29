using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApiProjetos.Migrations
{
    /// <inheritdoc />
    public partial class criacaocolunaurl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UrlGithub",
                table: "Projects",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UrlWebsite",
                table: "Projects",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UrlGithub",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "UrlWebsite",
                table: "Projects");
        }
    }
}
