using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilamentWorkshop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LetRequestsLapseAndLeaveOwnLists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RemovedByOwner",
                table: "Requests",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RemovedByRequester",
                table: "Requests",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RemovedByOwner",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "RemovedByRequester",
                table: "Requests");
        }
    }
}
