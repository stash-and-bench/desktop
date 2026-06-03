using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModelKitManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AlignLocalCurrencyColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CostUah",
                table: "ModelKits",
                newName: "CostLocal");

            migrationBuilder.AddColumn<string>(
                name: "LocalCurrencyCode",
                table: "ModelKits",
                type: "TEXT",
                maxLength: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LocalCurrencyCode",
                table: "ModelKits");

            migrationBuilder.RenameColumn(
                name: "CostLocal",
                table: "ModelKits",
                newName: "CostUah");
        }
    }
}
