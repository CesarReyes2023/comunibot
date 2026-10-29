CREATE TABLE IF NOT EXISTS schema_migrations (
    version integer PRIMARY KEY,
    applied_at timestamptz NOT NULL DEFAULT now()
);
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 1) THEN
        CREATE TABLE conversations (
            id uuid PRIMARY KEY,
            created_at timestamptz NOT NULL DEFAULT now()
        );
        CREATE TABLE messages (
            sequence bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            conversation_id uuid NOT NULL REFERENCES conversations(id),
            role text NOT NULL CHECK (role IN ('citizen', 'assistant')),
            content text NOT NULL CHECK (length(btrim(content)) > 0 AND length(content) <= 4000),
            created_at timestamptz NOT NULL DEFAULT now()
        );
        CREATE INDEX ix_messages_conversation_sequence ON messages(conversation_id, sequence);
        INSERT INTO schema_migrations(version) VALUES (1);
    END IF;
END $$;
