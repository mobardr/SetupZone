using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SetupZone.Migrations
{
    /// <inheritdoc />
    public partial class ProductDiscounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DiscountEnd",
                table: "Products",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercent",
                table: "Products",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DiscountStart",
                table: "Products",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_Discount",
                table: "Products",
                sql: "([DiscountPercent] IS NULL AND [DiscountStart] IS NULL AND [DiscountEnd] IS NULL)\nOR ([DiscountPercent] IS NOT NULL AND [DiscountStart] IS NOT NULL AND [DiscountEnd] IS NOT NULL\n    AND [DiscountPercent] > 0 AND [DiscountPercent] < 100\n    AND [DiscountEnd] > [DiscountStart] AND [DiscountEnd] <= DATEADD(day, 7, [DiscountStart]))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_Discount",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DiscountEnd",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DiscountStart",
                table: "Products");
        }
    }
}
