DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 3) THEN
        CREATE TABLE whatsapp_inbox (
            id uuid PRIMARY KEY,
            phone_number_id varchar(128) NOT NULL,
            provider_message_id varchar(512) NOT NULL,
            sender_id varchar(128) NOT NULL,
            sent_at timestamptz NOT NULL,
            received_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            message_type varchar(64) NOT NULL,
            body text,
            state varchar(32) NOT NULL CHECK (state IN ('pending', 'unsupported')),
            UNIQUE (phone_number_id, provider_message_id),
            CHECK ((message_type = 'text' AND body IS NOT NULL AND length(body) BETWEEN 1 AND 65536 AND state = 'pending')
                OR (message_type <> 'text' AND body IS NULL AND state = 'unsupported'))
        );
        CREATE INDEX ix_whatsapp_inbox_pending ON whatsapp_inbox(received_at) WHERE state = 'pending';
        INSERT INTO schema_migrations(version) VALUES (3);
    END IF;
END $$;
