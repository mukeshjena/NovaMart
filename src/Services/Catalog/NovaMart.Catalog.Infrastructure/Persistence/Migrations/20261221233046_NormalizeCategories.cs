using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaMart.Catalog.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221233046_NormalizeCategories : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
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

        migrationBuilder.CreateIndex(
            name: "IX_Products_Category",
            schema: "catalog",
            table: "Products",
            column: "Category");

        migrationBuilder.AddForeignKey(
            name: "FK_Products_Categories_Category",
            schema: "catalog",
            table: "Products",
            column: "Category",
            principalSchema: "catalog",
            principalTable: "Categories",
            principalColumn: "Name",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Products_Categories_Category",
            schema: "catalog",
            table: "Products");

        migrationBuilder.DropTable(
            name: "Categories",
            schema: "catalog");

        migrationBuilder.DropIndex(
            name: "IX_Products_Category",
            schema: "catalog",
            table: "Products");
    }
}
