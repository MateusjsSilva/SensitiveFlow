using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ECommerce.Production.Sample.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditHashColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CurrentRecordHash",
                table: "AuditRecords",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousRecordHash",
                table: "AuditRecords",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrentRecordHash",
                table: "AuditRecords");

            migrationBuilder.DropColumn(
                name: "PreviousRecordHash",
                table: "AuditRecords");
        }
    }
}
