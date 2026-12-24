using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForumPlatform.Forum.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveForumTablesToForumSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "forum");

            migrationBuilder.RenameTable(
                name: "ThreadVisits",
                newName: "ThreadVisits",
                newSchema: "forum");

            migrationBuilder.RenameTable(
                name: "Threads",
                newName: "Threads",
                newSchema: "forum");

            migrationBuilder.RenameTable(
                name: "Subforums",
                newName: "Subforums",
                newSchema: "forum");

            migrationBuilder.RenameTable(
                name: "ContentEmbeddings",
                newName: "ContentEmbeddings",
                newSchema: "forum");

            migrationBuilder.RenameTable(
                name: "Comments",
                newName: "Comments",
                newSchema: "forum");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The generated code left out newSchema, and then PostgreSQL moved nothing back.
            migrationBuilder.RenameTable(
                name: "ThreadVisits",
                schema: "forum",
                newName: "ThreadVisits",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "Threads",
                schema: "forum",
                newName: "Threads",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "Subforums",
                schema: "forum",
                newName: "Subforums",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "ContentEmbeddings",
                schema: "forum",
                newName: "ContentEmbeddings",
                newSchema: "public");

            migrationBuilder.RenameTable(
                name: "Comments",
                schema: "forum",
                newName: "Comments",
                newSchema: "public");
        }
    }
}
