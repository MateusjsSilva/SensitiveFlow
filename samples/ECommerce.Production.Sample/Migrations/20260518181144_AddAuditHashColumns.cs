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
                table: "SensitiveFlow_AuditRecords",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousRecordHash",
                table: "SensitiveFlow_AuditRecords",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrentRecordHash",
                table: "SensitiveFlow_AuditRecords");

            migrationBuilder.DropColumn(
                name: "PreviousRecordHash",
                table: "SensitiveFlow_AuditRecords");
        }
    }
}
