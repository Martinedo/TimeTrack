using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TimeTrack.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTimeEntryTag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Tag",
                table: "TimeEntries",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Tag",
                table: "TimeEntries");
        }
    }
}
