DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 9) THEN
        CREATE TABLE whatsapp_delivery_events (
            phone_number_id varchar(128) NOT NULL,
            provider_message_id varchar(512) NOT NULL,
            recipient_id varchar(128) NOT NULL,
            status varchar(64) NOT NULL,
            occurred_at timestamptz NOT NULL,
            received_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            PRIMARY KEY (phone_number_id, provider_message_id, recipient_id, status, occurred_at),
            CHECK (length(btrim(phone_number_id)) > 0),
            CHECK (length(btrim(provider_message_id)) > 0),
            CHECK (length(btrim(recipient_id)) > 0),
            CHECK (length(btrim(status)) > 0)
        );
        INSERT INTO schema_migrations(version) VALUES (9);
    END IF;
END $$;
