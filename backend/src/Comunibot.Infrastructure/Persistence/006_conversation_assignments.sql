DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 6) THEN
        ALTER TABLE conversations
            ADD COLUMN assigned_subject varchar(256),
            ADD COLUMN assigned_issuer varchar(256),
            ADD CONSTRAINT conversation_assignment_pair CHECK (
                (assigned_subject IS NULL AND assigned_issuer IS NULL)
                OR (assigned_subject IS NOT NULL AND assigned_issuer IS NOT NULL
                    AND length(btrim(assigned_subject)) > 0 AND length(btrim(assigned_issuer)) > 0));
        CREATE TABLE conversation_assignment_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            conversation_id uuid NOT NULL REFERENCES conversations(id),
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0),
            assigned_subject varchar(256),
            assigned_issuer varchar(256),
            occurred_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX ix_conversation_assignment_events ON conversation_assignment_events(conversation_id, id);
        INSERT INTO schema_migrations(version) VALUES (6);
    END IF;
END $$;
