using Libero.API.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Libero.API.Migrations;

[DbContext(typeof(AppDbContext)), Migration("20261226173000_CatalogSearch")]
public sealed class CatalogSearch : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Other database consumers may also use this extension.
    }
}