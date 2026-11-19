DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 14) THEN
        CREATE TABLE local_draft_review_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            message_sequence bigint NOT NULL REFERENCES message_knowledge(message_sequence),
            content_hash varchar(64) NOT NULL,
            decision text NOT NULL CHECK (decision IN ('approved', 'rejected', 'revoked')),
            version bigint NOT NULL CHECK (version > 0),
            actor_subject varchar(256) NOT NULL,
            actor_issuer varchar(256) NOT NULL,
            scope text NOT NULL DEFAULT 'local_operator_test' CHECK (scope = 'local_operator_test'),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            UNIQUE(message_sequence, version)
        );
        INSERT INTO schema_migrations(version) VALUES (14);
    END IF;
END $$;
