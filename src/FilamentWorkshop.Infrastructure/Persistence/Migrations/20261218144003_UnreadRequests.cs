using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilamentWorkshop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UnreadRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "UnreadByOwner",
                table: "Requests",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UnreadByRequester",
                table: "Requests",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UnreadByOwner",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "UnreadByRequester",
                table: "Requests");
        }
    }
}
