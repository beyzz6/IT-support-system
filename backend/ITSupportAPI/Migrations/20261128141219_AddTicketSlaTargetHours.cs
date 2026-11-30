using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ITSupportAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketSlaTargetHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SlaTargetHours",
                table: "Tickets",
                type: "int",
                nullable: true);

            // Legacy tickets have no recorded initial SLA target.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SlaTargetHours",
                table: "Tickets");
        }
    }
}
