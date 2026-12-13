using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clips.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCommentEngagementConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ensure counters match any pre-existing engagement rows.
            migrationBuilder.Sql(
                """
                UPDATE "Videos" AS v
                SET "LikeCount" = (SELECT COUNT(*) FROM "Likes" AS l WHERE l."VideoId" = v."Id"),
                    "CommentCount" = (SELECT COUNT(*) FROM "Comments" AS c WHERE c."VideoId" = v."Id");
                """);

            migrationBuilder.DropIndex(
                name: "IX_Comments_VideoId",
                table: "Comments");

            migrationBuilder.AlterColumn<string>(
                name: "Content",
                table: "Comments",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.CreateIndex(
                name: "IX_Comments_VideoId_CreatedAt_Id",
                table: "Comments",
                columns: new[] { "VideoId", "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Comments_VideoId_CreatedAt_Id",
                table: "Comments");

            migrationBuilder.AlterColumn<string>(
                name: "Content",
                table: "Comments",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000);

            migrationBuilder.CreateIndex(
                name: "IX_Comments_VideoId",
                table: "Comments",
                column: "VideoId");
        }
    }
}
