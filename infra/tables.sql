-- Edits the table catalog by hand (docs/ARCHITECTURE.md, section 7.4). The server reads the catalog when it is asked
-- for it, so a change applies at once: no restart, no deploy, no client release.
--
-- Keep the statements you need, put your values in and run the file with psql. It ends with ROLLBACK, so a run only
-- shows what the catalog would become. Replace ROLLBACK with COMMIT to keep the change.
--
-- * Never edit the entry of a row: players who are looking for a match were checked against it. A table with another
--   entry is a new row, and the old one is closed.
-- * Never delete a row: the matches played at the table refer to it. Close it instead.
-- * A new min_rating also reaches the matches that are running: a bot plays at the min_rating its table has when the
--   match ends.
-- * Keep one table with entry 0 open to everyone, or a player without coins has nowhere to play. A table with
--   event_only does not count: it is open only while one of its events runs (events.sql).

BEGIN;

-- Add a table. Pick an id no row has had before. At a table with an entry the prize lies between the entry and two
-- entries: the winner must gain, and the difference leaves the economy. The database refuses anything else.
-- min_rating NULL is a table for everyone; opens_at and closes_at NULL is a table without a window. event_only true is
-- a table for events: nobody sees it until events.sql schedules one.
INSERT INTO tables (id, entry, prize, min_rating, turn_seconds, opens_at, closes_at, event_only)
VALUES (5, 5000, 9000, 1500, 30, NULL, NULL, false);

-- Change a prize. A match that is already dealt keeps the prize it was dealt with. Keep it below the boost_prize of the
-- table's events that are not over: nothing checks that here, and such an event would lower the prize.
UPDATE tables SET prize = 950 WHERE id = 3;

-- Close a table now, or at a given moment: closes_at = '2027-01-31 20:00+00'. Nobody joins it from then on. Players
-- who joined before are still dealt in, and running matches are played to the end. NULL opens it again. A closed table
-- stays closed during its events too.
UPDATE tables SET closes_at = now() WHERE id = 4;

SELECT * FROM tables ORDER BY entry, id;

ROLLBACK;
