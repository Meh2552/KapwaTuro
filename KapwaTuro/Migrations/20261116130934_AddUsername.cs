using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KapwaTuro.Migrations
{
    /// <inheritdoc />
    public partial class AddUsername : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Name",
                table: "Users");

            migrationBuilder.AddColumn<string>(
                name: "Username",
                table: "Users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // give the users that already exist a username
            // (sample accounts get short ones, everyone else gets their name without spaces)
            migrationBuilder.Sql(@"
                UPDATE Users SET Username = CASE Name
                    WHEN 'Kapwa Admin' THEN 'admin'
                    WHEN 'Kapwa Moderator' THEN 'moderator'
                    WHEN 'Maria Santos' THEN 'maria'
                    WHEN 'Angelica Reyes' THEN 'angelica'
                    WHEN 'Paolo Garcia' THEN 'paolo'
                    WHEN 'Bea Mendoza' THEN 'bea'
                    WHEN 'Mark Villanueva' THEN 'mark'
                    WHEN 'Juan Dela Cruz' THEN 'juan'
                    ELSE LEFT(LOWER(REPLACE(Name, ' ', '')), 15)
                END;

                -- if two users ended up with the same username, add their id to the end
                UPDATE Users SET Username = LEFT(Username, 14) + CAST(Id AS nvarchar(6))
                WHERE Username IN (SELECT Username FROM Users GROUP BY Username HAVING COUNT(*) > 1);
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Username",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Username",
                table: "Users");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Name",
                table: "Users",
                column: "Name",
                unique: true);
        }
    }
}
