DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 16) THEN
        CREATE TABLE whatsapp_guided_replies (
            inbox_id uuid PRIMARY KEY REFERENCES whatsapp_inbox(id),
            message_sequence bigint NOT NULL UNIQUE REFERENCES messages(sequence),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        INSERT INTO schema_migrations(version) VALUES (16);
    END IF;
END $$;
