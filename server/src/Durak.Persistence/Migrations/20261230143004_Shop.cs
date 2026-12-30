using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Durak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Shop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Players first: the running server locks a player before the wallet and the grants, and the other order could deadlock with it.
            migrationBuilder.AddColumn<string>(
                name: "card_back",
                table: "players",
                type: "text",
                nullable: false,
                defaultValue: "EmeraldBack");

            migrationBuilder.AddColumn<string>(
                name: "felt",
                table: "players",
                type: "text",
                nullable: false,
                defaultValue: "GreenFelt");

            migrationBuilder.AddColumn<long>(
                name: "crystals",
                table: "wallets",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "crystals",
                table: "reward_grants",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "offers",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    currency = table.Column<string>(type: "text", nullable: false),
                    price = table.Column<long>(type: "bigint", nullable: false),
                    crystals = table.Column<int>(type: "integer", nullable: true),
                    look = table.Column<string>(type: "text", nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    opens_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closes_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offers", x => x.id);
                    table.CheckConstraint("ck_offers_amounts", "price > 0 AND crystals > 0");
                    table.CheckConstraint("ck_offers_currency", "currency IN ('Coins', 'Crystals', 'Money')");
                    table.CheckConstraint("ck_offers_id", "id ~ '^[a-z0-9][a-z0-9_.]*$'");
                    table.CheckConstraint("ck_offers_look", "look IN ('BurgundyBack', 'MidnightBack', 'WalnutBack', 'FrostBack', 'OnyxBack', 'WineFelt', 'NavyFelt', 'MossFelt', 'TobaccoFelt', 'GraphiteFelt')");
                    table.CheckConstraint("ck_offers_reward", "(crystals IS NULL) = (look IS NOT NULL) AND (crystals IS NOT NULL) = (currency = 'Money')");
                    table.CheckConstraint("ck_offers_window", "opens_at < closes_at");
                });

            // A text has no gist index in a plain PostgreSQL, but a range of one text does. Without a look the range would be unbounded and meet every other.
            migrationBuilder.Sql("""
                CREATE TYPE textrange AS RANGE (subtype = text);

                ALTER TABLE offers ADD CONSTRAINT ex_offers_look_window
                    EXCLUDE USING gist (textrange(look, look, '[]') WITH &&, tstzrange(opens_at, closes_at) WITH &&) WHERE (look IS NOT NULL);
                """);

            // Inserted once and not HasData: a later migration must not write over rows edited with SQL.
            migrationBuilder.Sql("""
                INSERT INTO offers (id, currency, price, crystals, look, position) VALUES
                    ('crystals_100', 'Money', 99, 100, NULL, 1),
                    ('crystals_550', 'Money', 499, 550, NULL, 2),
                    ('crystals_1200', 'Money', 999, 1200, NULL, 3),
                    ('back_burgundy', 'Coins', 2000, NULL, 'BurgundyBack', 1),
                    ('back_midnight', 'Coins', 2000, NULL, 'MidnightBack', 2),
                    ('back_walnut', 'Coins', 5000, NULL, 'WalnutBack', 3),
                    ('back_frost', 'Crystals', 100, NULL, 'FrostBack', 4),
                    ('back_onyx', 'Crystals', 300, NULL, 'OnyxBack', 5),
                    ('felt_wine', 'Coins', 2000, NULL, 'WineFelt', 1),
                    ('felt_navy', 'Coins', 2000, NULL, 'NavyFelt', 2),
                    ('felt_moss', 'Coins', 5000, NULL, 'MossFelt', 3),
                    ('felt_tobacco', 'Crystals', 100, NULL, 'TobaccoFelt', 4),
                    ('felt_graphite', 'Crystals', 300, NULL, 'GraphiteFelt', 5);
                """);

            migrationBuilder.CreateTable(
                name: "owned_looks",
                columns: table => new
                {
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    look = table.Column<string>(type: "text", nullable: false),
                    acquired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owned_looks", x => new { x.player_id, x.look });
                    table.ForeignKey(
                        name: "fk_owned_looks_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                columns: table => new
                {
                    store = table.Column<string>(type: "text", nullable: false),
                    transaction_id = table.Column<string>(type: "text", nullable: false),
                    player_id = table.Column<Guid>(type: "uuid", nullable: false),
                    offer_id = table.Column<string>(type: "text", nullable: false),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payments", x => new { x.store, x.transaction_id });
                    table.ForeignKey(
                        name: "fk_payments_offers_offer_id",
                        column: x => x.offer_id,
                        principalTable: "offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_payments_offer_id",
                table: "payments",
                column: "offer_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_player_id",
                table: "payments",
                column: "player_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owned_looks");

            migrationBuilder.DropTable(
                name: "payments");

            migrationBuilder.DropTable(
                name: "offers");

            migrationBuilder.Sql("DROP TYPE textrange;");

            migrationBuilder.DropColumn(
                name: "crystals",
                table: "wallets");

            migrationBuilder.DropColumn(
                name: "crystals",
                table: "reward_grants");

            migrationBuilder.DropColumn(
                name: "card_back",
                table: "players");

            migrationBuilder.DropColumn(
                name: "felt",
                table: "players");
        }
    }
}
