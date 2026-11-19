DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 18) THEN
        CREATE TABLE citizen_consent_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            conversation_id uuid NOT NULL REFERENCES conversations(id),
            inbox_id uuid NOT NULL UNIQUE REFERENCES whatsapp_inbox(id),
            notice_version text NOT NULL,
            notice_hash varchar(64) NOT NULL,
            notice_text text NOT NULL,
            state varchar(16) NOT NULL CHECK (state IN ('offered','accepted','declined','revoked')),
            recorded_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX citizen_consent_conversation ON citizen_consent_events(conversation_id,id DESC);
        INSERT INTO schema_migrations(version) VALUES (18);
    END IF;
END $$;
