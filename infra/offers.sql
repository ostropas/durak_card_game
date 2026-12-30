-- Edits the offers of the shop by hand (docs/ARCHITECTURE.md, section 7.6). The server reads the offers when it is asked
-- for the shop and at a purchase, so a change applies at once: no restart, no deploy, no client release.
--
-- Keep the statements you need, put your values in and run the file with psql. It ends with ROLLBACK, so a run only
-- shows what the shop would become. Replace ROLLBACK with COMMIT to keep the change.
--
-- * Never edit the currency, the price or the reward (crystals, look) of a row: players who have the shop open pay what
--   they saw, and a payment that is on its way gets the reward its offer had. Another price or another reward is a new
--   row, and the old one is closed. The position and the window may change.
-- * Pick an id no row has had before. The id of an offer in money is also its product id in every store, and a store
--   neither renames a product nor gives its id away again. An id has lowercase letters, digits, _ and . and starts with
--   a letter or a digit.
-- * Never delete a row: payments refer to it. Close it instead.
-- * An offer in Money sells crystals, and its price is in euro cents. An offer in Coins or Crystals sells a look: a name
--   of LookId in Durak.Contracts, except the two looks every player has. The database refuses anything else.
-- * Two offers of one look are never open at the same time, but one may open at the moment the other closes. Close the
--   old one before you add the new one, or the database refuses the new one.
-- * The shop has three shelves: crystals, card backs and felts. position is the place on the shelf, lowest first, and the
--   offers of one shelf need different ones only to stand in a certain order.
-- * opens_at and closes_at NULL is an offer without a window. Write every time with its offset (+00 is UTC), or it is
--   read in the time zone of your psql.

BEGIN;

-- Sell a look cheaper from now to a given moment. The usual offer moves its window behind the sale, so it is closed now
-- and opens again by itself. To end the usual offer for good, set its closes_at instead, as further below.
UPDATE offers SET opens_at = '2027-02-15 08:00+00' WHERE id = 'back_walnut';
INSERT INTO offers (id, currency, price, crystals, look, position, opens_at, closes_at)
VALUES ('back_walnut_2027_02', 'Coins', 3000, NULL, 'WalnutBack', 3, now(), '2027-02-15 08:00+00');

-- Add a pack of crystals. Create the product with this id in every store first: an offer a store does not know cannot
-- be paid for there. The test store knows every offer.
INSERT INTO offers (id, currency, price, crystals, look, position)
VALUES ('crystals_2500', 'Money', 1999, 2500, NULL, 4);

-- Close an offer now, or at a given moment: closes_at = '2027-01-31 20:00+00'. Nobody buys it from then on. A look that
-- was bought stays with the player, and a payment that was under way is still paid out. NULL opens the offer again.
UPDATE offers SET closes_at = now() WHERE id = 'felt_moss';

-- Change the order of a shelf.
UPDATE offers SET position = CASE id WHEN 'back_onyx' THEN 1 WHEN 'back_burgundy' THEN 5 END
WHERE id IN ('back_onyx', 'back_burgundy');

SELECT id, currency, price, crystals, look, position, opens_at, closes_at,
    CASE WHEN closes_at <= now() THEN 'closed' WHEN opens_at > now() THEN 'ahead' ELSE 'open' END AS state
FROM offers
ORDER BY crystals IS NULL, look LIKE '%Felt', position, id;

ROLLBACK;
