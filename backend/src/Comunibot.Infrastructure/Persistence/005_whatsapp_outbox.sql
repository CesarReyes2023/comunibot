DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 5) THEN
        CREATE TABLE whatsapp_outbox (
            id uuid PRIMARY KEY,
            inbox_id uuid NOT NULL UNIQUE REFERENCES whatsapp_inbox(id),
            conversation_id uuid NOT NULL REFERENCES conversations(id),
            body text NOT NULL CHECK (length(btrim(body)) BETWEEN 1 AND 4000),
            kind varchar(32) NOT NULL DEFAULT 'acknowledgement' CHECK (kind = 'acknowledgement'),
            state varchar(32) NOT NULL DEFAULT 'pending_review' CHECK (state IN ('pending_review', 'approved', 'cancelled')),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE TABLE whatsapp_outbox_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            outbox_id uuid NOT NULL REFERENCES whatsapp_outbox(id),
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0),
            action varchar(32) NOT NULL CHECK (action IN ('prepared', 'read', 'approved', 'cancelled')),
            occurred_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX ix_whatsapp_outbox_events ON whatsapp_outbox_events(outbox_id, id);
        INSERT INTO schema_migrations(version) VALUES (5);
    END IF;
END $$;
