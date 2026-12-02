using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KapwaTuro.Migrations
{
    /// <inheritdoc />
    public partial class SessionDuration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DurationHours",
                table: "BookingRequests",
                type: "int",
                nullable: false,
                defaultValue: 1); // bookings made before this were all 1 hour
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DurationHours",
                table: "BookingRequests");
        }
    }
}
