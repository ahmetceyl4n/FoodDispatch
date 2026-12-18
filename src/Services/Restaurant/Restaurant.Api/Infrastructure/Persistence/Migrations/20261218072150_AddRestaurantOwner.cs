using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Restaurant.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRestaurantOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR-0017. Kolon eklenmeden önce oluşmuş satırlar Guid.Empty alır: kimse sahibi olmadığı için değiştiremez.
            // Bu sadece lokal geliştirme verisini etkiler (gerçek veri yok); örnek restoranlar için volume sıfırlanır.
            migrationBuilder.AddColumn<Guid>(
                name: "owner_id",
                table: "restaurants",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "owner_id",
                table: "restaurants");
        }
    }
}
