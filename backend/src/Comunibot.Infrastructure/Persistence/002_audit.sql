DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 2) THEN
        CREATE TABLE audit_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0),
            action varchar(64) NOT NULL CHECK (action IN ('conversation.created', 'conversation.appended', 'conversation.read', 'conversation.not_found')),
            conversation_id uuid NOT NULL,
            occurred_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX ix_audit_conversation ON audit_events(conversation_id, occurred_at);
        INSERT INTO schema_migrations(version) VALUES (2);
    END IF;
END $$;
