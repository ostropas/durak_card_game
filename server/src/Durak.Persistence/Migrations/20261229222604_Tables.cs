using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Durak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Tables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tables",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    entry = table.Column<long>(type: "bigint", nullable: false),
                    prize = table.Column<long>(type: "bigint", nullable: false),
                    min_rating = table.Column<int>(type: "integer", nullable: true),
                    turn_seconds = table.Column<int>(type: "integer", nullable: false),
                    opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tables", x => x.id);
                    table.CheckConstraint("ck_tables_stake", "entry >= 0 AND prize > entry AND (entry = 0 OR prize < 2 * entry)");
                    table.CheckConstraint("ck_tables_turn_seconds", "turn_seconds > 0");
                    table.CheckConstraint("ck_tables_window", "opens_at < closes_at");
                });

            // Inserted once and not HasData: a later migration must not write over rows edited with SQL.
            migrationBuilder.Sql("""
                INSERT INTO tables (id, entry, prize, min_rating, turn_seconds) VALUES
                    (1, 0, 50, NULL, 30),
                    (2, 100, 180, NULL, 30),
                    (3, 500, 900, 1100, 30),
                    (4, 2000, 3600, 1300, 30);
                """);

            // The defaults are the free table. They stay in the database: the previous revision goes on dealing matches without these columns.
            migrationBuilder.AddColumn<int>(
                name: "table_id",
                table: "matches",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<long>(
                name: "entry",
                table: "matches",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "prize",
                table: "matches",
                type: "bigint",
                nullable: false,
                defaultValue: 50L);

            migrationBuilder.CreateIndex(
                name: "ix_matches_table_id",
                table: "matches",
                column: "table_id");

            migrationBuilder.AddForeignKey(
                name: "fk_matches_tables_table_id",
                table: "matches",
                column: "table_id",
                principalTable: "tables",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_matches_tables_table_id",
                table: "matches");

            migrationBuilder.DropTable(
                name: "tables");

            migrationBuilder.DropIndex(
                name: "ix_matches_table_id",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "entry",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "prize",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "table_id",
                table: "matches");
        }
    }
}
