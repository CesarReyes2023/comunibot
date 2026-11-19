DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 19) THEN
        CREATE TABLE citizen_submission_offers (
            id uuid PRIMARY KEY,
            conversation_id uuid NOT NULL REFERENCES conversations(id),
            inbox_id uuid NOT NULL UNIQUE REFERENCES whatsapp_inbox(id),
            message_sequence bigint NOT NULL REFERENCES message_knowledge(message_sequence),
            content_hash varchar(64) NOT NULL,
            evidence_id uuid NOT NULL REFERENCES knowledge_revisions(id),
            consent_event_id bigint NOT NULL REFERENCES citizen_consent_events(id),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            scope text NOT NULL DEFAULT 'local_channel_test' CHECK(scope='local_channel_test')
        );
        CREATE TABLE citizen_submission_decisions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            offer_id uuid NOT NULL REFERENCES citizen_submission_offers(id),
            inbox_id uuid NOT NULL UNIQUE REFERENCES whatsapp_inbox(id),
            decision text NOT NULL CHECK(decision IN ('approved','rejected','revoked')),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE INDEX citizen_submission_latest ON citizen_submission_decisions(offer_id,id DESC);
        INSERT INTO schema_migrations(version) VALUES (19);
    END IF;
END $$;
