using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModelKitManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakeKitLookupsOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ModelKits_KitKinds_KitKindId",
                table: "ModelKits");

            migrationBuilder.DropForeignKey(
                name: "FK_ModelKits_Manufacturers_ManufacturerId",
                table: "ModelKits");

            migrationBuilder.DropForeignKey(
                name: "FK_ModelKits_Scales_ScaleId",
                table: "ModelKits");

            migrationBuilder.AlterColumn<int>(
                name: "ScaleId",
                table: "ModelKits",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AlterColumn<int>(
                name: "ManufacturerId",
                table: "ModelKits",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AlterColumn<int>(
                name: "KitKindId",
                table: "ModelKits",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddForeignKey(
                name: "FK_ModelKits_KitKinds_KitKindId",
                table: "ModelKits",
                column: "KitKindId",
                principalTable: "KitKinds",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ModelKits_Manufacturers_ManufacturerId",
                table: "ModelKits",
                column: "ManufacturerId",
                principalTable: "Manufacturers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ModelKits_Scales_ScaleId",
                table: "ModelKits",
                column: "ScaleId",
                principalTable: "Scales",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ModelKits_KitKinds_KitKindId",
                table: "ModelKits");

            migrationBuilder.DropForeignKey(
                name: "FK_ModelKits_Manufacturers_ManufacturerId",
                table: "ModelKits");

            migrationBuilder.DropForeignKey(
                name: "FK_ModelKits_Scales_ScaleId",
                table: "ModelKits");

            migrationBuilder.AlterColumn<int>(
                name: "ScaleId",
                table: "ModelKits",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ManufacturerId",
                table: "ModelKits",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "KitKindId",
                table: "ModelKits",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ModelKits_KitKinds_KitKindId",
                table: "ModelKits",
                column: "KitKindId",
                principalTable: "KitKinds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ModelKits_Manufacturers_ManufacturerId",
                table: "ModelKits",
                column: "ManufacturerId",
                principalTable: "Manufacturers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ModelKits_Scales_ScaleId",
                table: "ModelKits",
                column: "ScaleId",
                principalTable: "Scales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
