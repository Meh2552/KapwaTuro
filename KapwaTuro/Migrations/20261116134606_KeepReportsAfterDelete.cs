using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KapwaTuro.Migrations
{
    /// <inheritdoc />
    public partial class KeepReportsAfterDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Messages_MessageId",
                table: "Reports");

            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Questions_QuestionId",
                table: "Reports");

            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "Reports",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SavedAuthor",
                table: "Reports",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SavedText",
                table: "Reports",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SavedTitle",
                table: "Reports",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            // fill in the saved copy for reports that already exist
            migrationBuilder.Sql(@"
                UPDATE r SET ItemType = 'Question', SavedTitle = q.Title,
                       SavedText = LEFT(q.Body, 2000), SavedAuthor = u.Name
                FROM Reports r JOIN Questions q ON q.Id = r.QuestionId JOIN Users u ON u.Id = q.AuthorId;

                UPDATE r SET ItemType = 'Message', SavedText = m.Body, SavedAuthor = u.Name
                FROM Reports r JOIN Messages m ON m.Id = r.MessageId JOIN Users u ON u.Id = m.SenderId;
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Messages_MessageId",
                table: "Reports",
                column: "MessageId",
                principalTable: "Messages",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Questions_QuestionId",
                table: "Reports",
                column: "QuestionId",
                principalTable: "Questions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Messages_MessageId",
                table: "Reports");

            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Questions_QuestionId",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "SavedAuthor",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "SavedText",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "SavedTitle",
                table: "Reports");

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Messages_MessageId",
                table: "Reports",
                column: "MessageId",
                principalTable: "Messages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Questions_QuestionId",
                table: "Reports",
                column: "QuestionId",
                principalTable: "Questions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
