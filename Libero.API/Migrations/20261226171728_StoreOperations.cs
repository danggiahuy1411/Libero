using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Libero.API.Migrations
{
    /// <inheritdoc />
    public partial class StoreOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reviews_BookId",
                table: "Reviews");

            migrationBuilder.DropIndex(
                name: "IX_OrderDetails_BookId",
                table: "OrderDetails");

            migrationBuilder.AddColumn<int>(
                name: "BookId",
                table: "Promotions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Promotions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Damaged",
                table: "Orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "Orders",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AllocatedDiscount",
                table: "OrderDetails",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundShare",
                table: "OrderDetails",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ReplacementCost",
                table: "OrderDetails",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Requested",
                table: "OrderDetails",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "OrderDetails",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AverageCost",
                table: "Books",
                type: "numeric",
                nullable: true);

            // Existing campaigns applied to the whole basket. Allocate the rounding remainder by book ID.
            migrationBuilder.Sql("""
                WITH running AS (
                    SELECT d."Id", d."OrderId", d."BookId", o."Discount",
                        sum(d."UnitPrice"*d."Quantity") OVER (PARTITION BY d."OrderId" ORDER BY d."BookId") AS subtotal,
                        sum(d."UnitPrice"*d."Quantity") OVER (PARTITION BY d."OrderId") AS total
                    FROM "OrderDetails" d JOIN "Orders" o ON o."Id"=d."OrderId" WHERE o."Discount">0
                ), portions AS (
                    SELECT "Id", floor("Discount"*subtotal/nullif(total,0)) -
                        lag(floor("Discount"*subtotal/nullif(total,0)),1,0) OVER (PARTITION BY "OrderId" ORDER BY "BookId") AS amount
                    FROM running
                )
                UPDATE "OrderDetails" d SET "AllocatedDiscount"=p.amount FROM portions p WHERE d."Id"=p."Id";
                """);

            migrationBuilder.CreateTable(
                name: "AuditEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActorId = table.Column<int>(type: "integer", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Receipts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SupplierId = table.Column<int>(type: "integer", nullable: false),
                    SupplierName = table.Column<string>(type: "text", nullable: false),
                    Number = table.Column<string>(type: "text", nullable: false),
                    StaffId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Total = table.Column<decimal>(type: "numeric", nullable: false),
                    Details = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Receipts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Contact = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_BookId_Hidden_Id",
                table: "Reviews",
                columns: new[] { "BookId", "Hidden", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderEvents_Status_CreatedAt_OrderId",
                table: "OrderEvents",
                columns: new[] { "Status", "CreatedAt", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderDetails_BookId_OrderId",
                table: "OrderDetails",
                columns: new[] { "BookId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_Books_IsActive_CreatedAt_Id",
                table: "Books",
                columns: new[] { "IsActive", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Receipts_SupplierId_Number",
                table: "Receipts",
                columns: new[] { "SupplierId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditEntries");

            migrationBuilder.DropTable(
                name: "Receipts");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_BookId_Hidden_Id",
                table: "Reviews");

            migrationBuilder.DropIndex(
                name: "IX_OrderEvents_Status_CreatedAt_OrderId",
                table: "OrderEvents");

            migrationBuilder.DropIndex(
                name: "IX_OrderDetails_BookId_OrderId",
                table: "OrderDetails");

            migrationBuilder.DropIndex(
                name: "IX_Books_IsActive_CreatedAt_Id",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "BookId",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "Damaged",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "AllocatedDiscount",
                table: "OrderDetails");

            migrationBuilder.DropColumn(
                name: "RefundShare",
                table: "OrderDetails");

            migrationBuilder.DropColumn(
                name: "ReplacementCost",
                table: "OrderDetails");

            migrationBuilder.DropColumn(
                name: "Requested",
                table: "OrderDetails");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "OrderDetails");

            migrationBuilder.DropColumn(
                name: "AverageCost",
                table: "Books");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_BookId",
                table: "Reviews",
                column: "BookId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDetails_BookId",
                table: "OrderDetails",
                column: "BookId");
        }
    }
}
