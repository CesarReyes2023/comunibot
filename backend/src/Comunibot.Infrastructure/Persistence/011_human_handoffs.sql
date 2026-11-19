DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 11) THEN
        CREATE TABLE human_handoffs (
            conversation_id uuid PRIMARY KEY REFERENCES conversations(id),
            reason varchar(32) NOT NULL CHECK (reason IN ('missing_evidence', 'citizen_request', 'out_of_scope')),
            state varchar(32) NOT NULL DEFAULT 'pending' CHECK (state IN ('pending', 'in_progress', 'closed')),
            version bigint NOT NULL DEFAULT 1 CHECK (version > 0),
            updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX ix_human_handoffs_open ON human_handoffs(conversation_id) WHERE state <> 'closed';
        CREATE TABLE human_handoff_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            conversation_id uuid NOT NULL REFERENCES human_handoffs(conversation_id),
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0),
            action varchar(32) NOT NULL CHECK (action IN ('requested', 'read', 'pending', 'in_progress', 'closed')),
            version bigint NOT NULL,
            created_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX ix_human_handoff_events_conversation ON human_handoff_events(conversation_id, id);
        INSERT INTO schema_migrations(version) VALUES (11);
    END IF;
END $$;
