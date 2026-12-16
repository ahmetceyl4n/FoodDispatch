using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Restaurant.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestaurantVersionCounter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // xmin Postgres'in sistem kolonu: EF onu kolon sanıp adını değiştirmeye çalışıyordu.
            // Gerçekte sadece yeni bir sayaç kolonu ekleniyor (ADR-0014). Var olan satırlar 0'dan başlar.
            migrationBuilder.AddColumn<long>(
                name: "version",
                table: "restaurants",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "version",
                table: "restaurants");
        }
    }
}
