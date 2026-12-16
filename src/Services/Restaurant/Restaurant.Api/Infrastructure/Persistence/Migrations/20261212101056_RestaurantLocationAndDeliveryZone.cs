using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Restaurant.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestaurantLocationAndDeliveryZone : Migration
    {
        // Elle düzenlendi: EF'in ürettiği hali eski kolonları silip yeni kolonları NOT NULL ekliyordu;
        // dolu tabloda hata verir ve konumu kaybeder. Burada önce veri taşınır, sonra eski kolonlar silinir.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Point>(
                name: "location",
                table: "restaurants",
                type: "geometry(Point, 4326)",
                nullable: true);

            migrationBuilder.AddColumn<Polygon>(
                name: "delivery_zone",
                table: "restaurants",
                type: "geometry(Polygon, 4326)",
                nullable: true);

            // Konum eski enlem/boylamdan; bölgesi olmayan eski restoranlara konum çevresinde 3 km'lik daire.
            migrationBuilder.Sql("""
                UPDATE restaurants
                SET location = ST_SetSRID(ST_MakePoint(location_longitude, location_latitude), 4326);

                UPDATE restaurants
                SET delivery_zone = ST_Buffer(location::geography, 3000)::geometry;
                """);

            migrationBuilder.AlterColumn<Point>(
                name: "location",
                table: "restaurants",
                type: "geometry(Point, 4326)",
                nullable: false,
                oldClrType: typeof(Point),
                oldType: "geometry(Point, 4326)",
                oldNullable: true);

            migrationBuilder.AlterColumn<Polygon>(
                name: "delivery_zone",
                table: "restaurants",
                type: "geometry(Polygon, 4326)",
                nullable: false,
                oldClrType: typeof(Polygon),
                oldType: "geometry(Polygon, 4326)",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "location_latitude",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "location_longitude",
                table: "restaurants");

            migrationBuilder.CreateIndex(
                name: "ix_restaurants_delivery_zone",
                table: "restaurants",
                column: "delivery_zone")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_restaurants_delivery_zone",
                table: "restaurants");

            migrationBuilder.AddColumn<double>(
                name: "location_latitude",
                table: "restaurants",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "location_longitude",
                table: "restaurants",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.Sql("""
                UPDATE restaurants
                SET location_latitude = ST_Y(location), location_longitude = ST_X(location);
                """);

            migrationBuilder.DropColumn(
                name: "delivery_zone",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "location",
                table: "restaurants");
        }
    }
}
