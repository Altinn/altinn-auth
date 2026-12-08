-- Deleting a resource now also removes its access list connections. Resources deleted before
-- that still have theirs, and a resource created again with the same identifier would inherit
-- them. Remove those connections here, once, the way the application removes one: as a
-- 'resource_connection_deleted' event that also bumps the version of the access list.
--
-- A connection made after the resource was deleted is kept. Connecting an access list does not
-- require the resource to exist, so it may have been set up for a resource that is created later.
WITH stale AS (
    SELECT c.aggregate_id, c.resource_identifier
    FROM resourceregistry.access_list_resource_connections_state c
    JOIN resourceregistry.resource_identifier ri ON ri.identifier = c.resource_identifier
    WHERE ri.deleted
      AND c.created <= ri.last_changed
), events AS (
    INSERT INTO resourceregistry.access_list_events (etime, kind, aggregate_id, identifier)
    SELECT now(), 'resource_connection_deleted'::resourceregistry.access_list_event_kind, stale.aggregate_id, stale.resource_identifier
    FROM stale
    RETURNING eid, aggregate_id
), removed AS (
    DELETE FROM resourceregistry.access_list_resource_connections_state c
    USING stale
    WHERE c.aggregate_id = stale.aggregate_id
      AND c.resource_identifier = stale.resource_identifier
)
UPDATE resourceregistry.access_list_state a
SET modified = now(),
    version = latest.eid
FROM (
    SELECT aggregate_id, max(eid) AS eid
    FROM events
    GROUP BY aggregate_id
) latest
WHERE a.aggregate_id = latest.aggregate_id;
