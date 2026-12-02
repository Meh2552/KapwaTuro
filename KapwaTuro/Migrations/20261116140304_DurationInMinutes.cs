using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KapwaTuro.Migrations
{
    /// <inheritdoc />
    public partial class DurationInMinutes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "DurationHours",
                table: "BookingRequests",
                newName: "DurationMinutes");

            // the old values were hours, turn them into minutes (1 -> 60)
            migrationBuilder.Sql("UPDATE BookingRequests SET DurationMinutes = DurationMinutes * 60;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // back to hours (rounded up so a 30 min session becomes 1 hour)
            migrationBuilder.Sql("UPDATE BookingRequests SET DurationMinutes = (DurationMinutes + 59) / 60;");

            migrationBuilder.RenameColumn(
                name: "DurationMinutes",
                table: "BookingRequests",
                newName: "DurationHours");
        }
    }
}
