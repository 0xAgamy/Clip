using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clips.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFollowSelfCheckConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Follows_NotSelfFollow",
                table: "Follows",
                sql: "\"FollowerId\" <> \"FollowingId\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Follows_NotSelfFollow",
                table: "Follows");
        }
    }
}
