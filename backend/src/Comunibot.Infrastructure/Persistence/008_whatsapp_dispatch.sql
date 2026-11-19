DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 8) THEN
        ALTER TABLE whatsapp_outbox DROP CONSTRAINT whatsapp_outbox_state_check;
        ALTER TABLE whatsapp_outbox ADD CONSTRAINT whatsapp_outbox_state_check
            CHECK (state IN ('pending_review', 'approved', 'cancelled', 'dispatching', 'accepted', 'rejected', 'unknown'));
        ALTER TABLE whatsapp_outbox_events DROP CONSTRAINT whatsapp_outbox_events_action_check;
        ALTER TABLE whatsapp_outbox_events ADD CONSTRAINT whatsapp_outbox_events_action_check
            CHECK (action IN ('prepared', 'read', 'approved', 'cancelled', 'dispatching', 'accepted', 'rejected', 'unknown'));
        CREATE TABLE whatsapp_dispatch_attempts (
            outbox_id uuid PRIMARY KEY REFERENCES whatsapp_outbox(id),
            attempt_id uuid NOT NULL UNIQUE,
            started_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            completed_at timestamptz,
            provider_message_id varchar(512),
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0)
        );
        CREATE UNIQUE INDEX ix_whatsapp_dispatch_provider_message
            ON whatsapp_dispatch_attempts(provider_message_id) WHERE provider_message_id IS NOT NULL;
        INSERT INTO schema_migrations(version) VALUES (8);
    END IF;
END $$;
