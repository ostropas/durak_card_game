using Durak.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Durak.Server.IntegrationTests.Support;

internal static class TestGrants
{
    public static async Task FailTheFirstGrantAsync(DurakDbContext database)
    {
        // A sequence keeps its count when the transaction is rolled back.
        await database.Database.ExecuteSqlAsync($"""
            CREATE SEQUENCE grant_attempts;
            CREATE FUNCTION fail_the_first_grant() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('grant_attempts') = 1 THEN
                    RAISE EXCEPTION 'The first grant fails.';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER fail_the_first_grant BEFORE INSERT ON reward_grants FOR EACH ROW EXECUTE FUNCTION fail_the_first_grant();
            """);
    }

    public static async Task<IDbContextTransaction> HoldGrantsAsync(DurakDbContext database)
    {
        await database.Database.ExecuteSqlAsync($"""
            CREATE FUNCTION wait_for_the_test() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_advisory_xact_lock(1);
                RETURN NEW;
            END $$;
            CREATE TRIGGER wait_for_the_test BEFORE INSERT ON reward_grants FOR EACH ROW EXECUTE FUNCTION wait_for_the_test();
            """);
        var held = await database.Database.BeginTransactionAsync();
        await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(1)");
        return held;
    }

    public static async Task WaitUntilWritesAreHeldAsync(DurakDbContext database, int count)
    {
        // The wait for a row is a lock without a database, so its transaction is found by the other locks it has.
        while (await database.Database.SqlQuery<int>($"""
            SELECT count(DISTINCT waiting.pid)::int AS "Value"
            FROM pg_locks waiting JOIN pg_locks other ON other.pid = waiting.pid
            WHERE NOT waiting.granted AND other.database = (SELECT oid FROM pg_database WHERE datname = current_database())
            """).SingleAsync() < count)
        {
            await Task.Delay(10);
        }
    }
}
