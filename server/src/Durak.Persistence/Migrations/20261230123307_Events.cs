using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Durak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Events : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "event_only",
                table: "tables",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "event_id",
                table: "matches",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "events",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    theme = table.Column<string>(type: "text", nullable: false),
                    table_id = table.Column<int>(type: "integer", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    boost_prize = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_events", x => x.id);
                    table.CheckConstraint("ck_events_period", "starts_at < ends_at");
                    table.CheckConstraint("ck_events_theme", "theme IN ('Special', 'Weekend', 'Blitz', 'HappyHour')");
                    table.ForeignKey(
                        name: "fk_events_tables_table_id",
                        column: x => x.table_id,
                        principalTable: "tables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // The number as a range of one: ranges have a gist index in a plain PostgreSQL, integers need the btree_gist extension.
            migrationBuilder.Sql("""
                ALTER TABLE events ADD CONSTRAINT ex_events_table_period
                    EXCLUDE USING gist (int4range(table_id, table_id, '[]') WITH &&, tstzrange(starts_at, ends_at) WITH &&);
                """);

            // Only for the columns it reads: an event can still be moved or ended after an edit of its table's prize.
            migrationBuilder.Sql("""
                CREATE FUNCTION check_boost_prize() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM tables
                        WHERE id = NEW.table_id AND (NEW.boost_prize <= prize OR (entry > 0 AND NEW.boost_prize >= 2 * entry))
                    ) THEN
                        RAISE EXCEPTION 'boost_prize % must be above the prize of table % and, if it has an entry, below two entries', NEW.boost_prize, NEW.table_id
                            USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END $$;

                CREATE TRIGGER check_boost_prize BEFORE INSERT OR UPDATE OF table_id, boost_prize ON events
                    FOR EACH ROW EXECUTE FUNCTION check_boost_prize();
                """);

            migrationBuilder.CreateIndex(
                name: "ix_matches_event_id",
                table: "matches",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_events_table_id",
                table: "events",
                column: "table_id");

            migrationBuilder.AddForeignKey(
                name: "fk_matches_events_event_id",
                table: "matches",
                column: "event_id",
                principalTable: "events",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_matches_events_event_id",
                table: "matches");

            migrationBuilder.DropTable(
                name: "events");

            migrationBuilder.Sql("DROP FUNCTION check_boost_prize();");

            migrationBuilder.DropIndex(
                name: "ix_matches_event_id",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "event_only",
                table: "tables");

            migrationBuilder.DropColumn(
                name: "event_id",
                table: "matches");
        }
    }
}
