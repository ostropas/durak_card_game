-- Edits the schedule of events by hand (docs/ARCHITECTURE.md, section 8.2). The server reads the schedule when it is
-- asked for the tables, at a join and at a deal, so a change applies at once: no restart, no deploy, no client release.
--
-- Keep the statements you need, put your values in and run the file with psql. It ends with ROLLBACK, so a run only
-- shows what the schedule would become. Replace ROLLBACK with COMMIT to keep the change.
--
-- * An event is one run: a period of one table. When it comes back, add another row with the same table. Two events
--   of one table never overlap, but one may start at the moment the other ends. The database refuses anything else.
-- * theme is a name of EventTheme in Durak.Contracts: Special, Weekend, Blitz or HappyHour. It chooses the name and
--   the picture in the client; an event nobody planned for is Special.
-- * boost_prize is paid instead of the table's prize while the event runs; NULL leaves the prize alone. It is above
--   the table's prize and, at a table with an entry, below two entries. The database checks it when the event is
--   written, not when the table's prize is edited later.
-- * A table with event_only is open only while one of its events runs. A table's own window comes first: an event does
--   not open a table that is closed by it, and when the table closes during an event, players see the event end then.
-- * Never delete an event that has started: matches may refer to it. End it instead.
-- * Write every time with its offset (+00 is UTC), or it is read in the time zone of your psql.

BEGIN;

-- Tables for events. Their rules are in tables.sql. Create them once and schedule them as often as you like.
INSERT INTO tables (id, entry, prize, min_rating, turn_seconds, event_only) VALUES
    (6, 200, 380, NULL, 10, true),
    (7, 1000, 1900, NULL, 30, true);

-- Schedule a month: the weekend table twice, a blitz week, and a happy hour at the free table.
INSERT INTO events (theme, table_id, starts_at, ends_at, boost_prize) VALUES
    ('Weekend', 7, '2027-02-05 16:00+00', '2027-02-07 22:00+00', NULL),
    ('Blitz', 6, '2027-02-08 08:00+00', '2027-02-15 08:00+00', NULL),
    ('HappyHour', 1, '2027-02-17 17:00+00', '2027-02-17 19:00+00', 100),
    ('Weekend', 7, '2027-02-19 16:00+00', '2027-02-21 22:00+00', NULL);

-- Move an event that has not started. Name it by its id, or by its table and its start as here.
UPDATE events SET starts_at = '2027-02-18 17:00+00', ends_at = '2027-02-18 19:00+00'
WHERE table_id = 1 AND starts_at = '2027-02-17 17:00+00' AND starts_at > now();

-- End the running event of a table now. Players who are still looking for a match there are dealt in at the table's
-- own prize, and running matches are played to the end at the prize they were dealt with.
UPDATE events SET ends_at = now() WHERE table_id = 6 AND starts_at < now() AND ends_at > now();

-- Delete an event that has not started.
DELETE FROM events WHERE table_id = 7 AND starts_at = '2027-02-19 16:00+00' AND starts_at > now();

SELECT events.id, theme, table_id, starts_at, ends_at, entry, prize, boost_prize, turn_seconds, event_only,
    CASE WHEN ends_at <= now() THEN 'over' WHEN starts_at <= now() THEN 'running' ELSE 'ahead' END AS state
FROM events JOIN tables ON tables.id = events.table_id
ORDER BY starts_at, events.id;

ROLLBACK;
