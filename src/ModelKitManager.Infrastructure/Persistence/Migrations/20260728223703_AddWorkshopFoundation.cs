using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModelKitManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkshopFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConsumableCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsumableCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StorageLocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageLocations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ToolCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ToolCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Consumables",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ManufacturerId = table.Column<int>(type: "INTEGER", nullable: true),
                    ProductCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ConsumableCategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    TrackingMode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    CurrentQuantity = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    QuantityUnit = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    ApproximateLevel = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    MinimumQuantity = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    TargetQuantity = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    PackageSize = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    StorageLocationId = table.Column<int>(type: "INTEGER", nullable: true),
                    SellerId = table.Column<int>(type: "INTEGER", nullable: true),
                    OriginalCostAmount = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    OriginalCostCurrency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    CostUsd = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CostEur = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CostLocal = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    LocalCurrencyCode = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    ExchangeRateUpdatedAt = table.Column<string>(type: "TEXT", nullable: true),
                    ProductUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    PurchaseDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    OpenedDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    ExpirationDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Consumables", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Consumables_ConsumableCategories_ConsumableCategoryId",
                        column: x => x.ConsumableCategoryId,
                        principalTable: "ConsumableCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consumables_Manufacturers_ManufacturerId",
                        column: x => x.ManufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Consumables_Sellers_SellerId",
                        column: x => x.SellerId,
                        principalTable: "Sellers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Consumables_StorageLocations_StorageLocationId",
                        column: x => x.StorageLocationId,
                        principalTable: "StorageLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Tools",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ManufacturerId = table.Column<int>(type: "INTEGER", nullable: true),
                    ProductCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ToolCategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Condition = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    StorageLocationId = table.Column<int>(type: "INTEGER", nullable: true),
                    PurchaseDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    SellerId = table.Column<int>(type: "INTEGER", nullable: true),
                    OriginalCostAmount = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    OriginalCostCurrency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    CostUsd = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CostEur = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CostLocal = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    LocalCurrencyCode = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    ExchangeRateUpdatedAt = table.Column<string>(type: "TEXT", nullable: true),
                    ProductUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    SerialNumber = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    WarrantyExpirationDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    IsFavorite = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsMaintenanceTrackingEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tools", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tools_Manufacturers_ManufacturerId",
                        column: x => x.ManufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Tools_Sellers_SellerId",
                        column: x => x.SellerId,
                        principalTable: "Sellers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Tools_StorageLocations_StorageLocationId",
                        column: x => x.StorageLocationId,
                        principalTable: "StorageLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Tools_ToolCategories_ToolCategoryId",
                        column: x => x.ToolCategoryId,
                        principalTable: "ToolCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ToolConsumables",
                columns: table => new
                {
                    ToolId = table.Column<int>(type: "INTEGER", nullable: false),
                    ConsumableId = table.Column<int>(type: "INTEGER", nullable: false),
                    RelationshipType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ToolConsumables", x => new { x.ToolId, x.ConsumableId, x.RelationshipType });
                    table.ForeignKey(
                        name: "FK_ToolConsumables_Consumables_ConsumableId",
                        column: x => x.ConsumableId,
                        principalTable: "Consumables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ToolConsumables_Tools_ToolId",
                        column: x => x.ToolId,
                        principalTable: "Tools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ToolMaintenanceRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ToolId = table.Column<int>(type: "INTEGER", nullable: false),
                    MaintenanceDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    MaintenanceType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    PartsReplaced = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    OriginalCostAmount = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    OriginalCostCurrency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    CostUsd = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CostEur = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    CostLocal = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    LocalCurrencyCode = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                    ExchangeRateUpdatedAt = table.Column<string>(type: "TEXT", nullable: true),
                    PerformedBy = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    NextMaintenanceDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ToolMaintenanceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ToolMaintenanceRecords_Tools_ToolId",
                        column: x => x.ToolId,
                        principalTable: "Tools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConsumableCategories_Name",
                table: "ConsumableCategories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_ConsumableCategoryId",
                table: "Consumables",
                column: "ConsumableCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_ExpirationDate",
                table: "Consumables",
                column: "ExpirationDate");

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_ManufacturerId",
                table: "Consumables",
                column: "ManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_Name",
                table: "Consumables",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_SellerId",
                table: "Consumables",
                column: "SellerId");

            migrationBuilder.CreateIndex(
                name: "IX_Consumables_StorageLocationId",
                table: "Consumables",
                column: "StorageLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_StorageLocations_Name",
                table: "StorageLocations",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ToolCategories_Name",
                table: "ToolCategories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ToolConsumables_ConsumableId",
                table: "ToolConsumables",
                column: "ConsumableId");

            migrationBuilder.CreateIndex(
                name: "IX_ToolConsumables_ToolId_ConsumableId_RelationshipType",
                table: "ToolConsumables",
                columns: new[] { "ToolId", "ConsumableId", "RelationshipType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ToolMaintenanceRecords_NextMaintenanceDate",
                table: "ToolMaintenanceRecords",
                column: "NextMaintenanceDate");

            migrationBuilder.CreateIndex(
                name: "IX_ToolMaintenanceRecords_ToolId_MaintenanceDate",
                table: "ToolMaintenanceRecords",
                columns: new[] { "ToolId", "MaintenanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Tools_Condition",
                table: "Tools",
                column: "Condition");

            migrationBuilder.CreateIndex(
                name: "IX_Tools_ManufacturerId",
                table: "Tools",
                column: "ManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Tools_Name",
                table: "Tools",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Tools_SellerId",
                table: "Tools",
                column: "SellerId");

            migrationBuilder.CreateIndex(
                name: "IX_Tools_Status",
                table: "Tools",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Tools_StorageLocationId",
                table: "Tools",
                column: "StorageLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_Tools_ToolCategoryId",
                table: "Tools",
                column: "ToolCategoryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ToolConsumables");

            migrationBuilder.DropTable(
                name: "ToolMaintenanceRecords");

            migrationBuilder.DropTable(
                name: "Consumables");

            migrationBuilder.DropTable(
                name: "Tools");

            migrationBuilder.DropTable(
                name: "ConsumableCategories");

            migrationBuilder.DropTable(
                name: "StorageLocations");

            migrationBuilder.DropTable(
                name: "ToolCategories");
        }
    }
}
