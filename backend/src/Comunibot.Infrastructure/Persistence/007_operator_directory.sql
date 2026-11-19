DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 7) THEN
        CREATE TABLE operators (
            subject varchar(256) NOT NULL CHECK (length(btrim(subject)) > 0),
            issuer varchar(256) NOT NULL CHECK (length(btrim(issuer)) > 0),
            enabled boolean NOT NULL,
            updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            PRIMARY KEY (subject, issuer)
        );
        CREATE TABLE operator_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            subject varchar(256) NOT NULL CHECK (length(btrim(subject)) > 0),
            issuer varchar(256) NOT NULL CHECK (length(btrim(issuer)) > 0),
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0),
            action varchar(32) NOT NULL CHECK (action IN ('enabled', 'disabled', 'read', 'not_found')),
            occurred_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX ix_operator_events_identity ON operator_events(subject, issuer, id);
        INSERT INTO schema_migrations(version) VALUES (7);
    END IF;
END $$;
