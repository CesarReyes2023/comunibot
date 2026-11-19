DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 12) THEN
        CREATE TABLE collection_intakes (
            conversation_id uuid PRIMARY KEY REFERENCES conversations(id),
            state jsonb NOT NULL CHECK (jsonb_typeof(state) = 'object'),
            updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        INSERT INTO schema_migrations(version) VALUES (12);
    END IF;
END $$;
