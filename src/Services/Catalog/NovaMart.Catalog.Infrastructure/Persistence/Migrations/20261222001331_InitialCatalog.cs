using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaMart.Catalog.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222001331_InitialCatalog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "catalog");

        migrationBuilder.CreateTable(
            name: "Categories",
            schema: "catalog",
            columns: table => new
            {
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Name);
            });

        migrationBuilder.CreateTable(
            name: "Products",
            schema: "catalog",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Sku = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                Stock = table.Column<int>(type: "int", nullable: false),
                ProductType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                WeightKg = table.Column<double>(type: "float", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
                table.CheckConstraint("CK_Products_Price", "[Price] >= 0");
                table.CheckConstraint("CK_Products_Stock", "[Stock] >= 0");
                table.ForeignKey(
                    name: "FK_Products_Categories_Category",
                    column: x => x.Category,
                    principalSchema: "catalog",
                    principalTable: "Categories",
                    principalColumn: "Name",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Products_Category",
            schema: "catalog",
            table: "Products",
            column: "Category");

        migrationBuilder.CreateIndex(
            name: "IX_Products_Sku",
            schema: "catalog",
            table: "Products",
            column: "Sku",
            unique: true,
            filter: "[IsDeleted] = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Products",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "Categories",
            schema: "catalog");
    }
}
