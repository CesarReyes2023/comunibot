DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 4) THEN
        ALTER TABLE whatsapp_inbox DROP CONSTRAINT whatsapp_inbox_state_check;
        ALTER TABLE whatsapp_inbox DROP CONSTRAINT whatsapp_inbox_check;
        ALTER TABLE whatsapp_inbox
            ADD COLUMN conversation_id uuid REFERENCES conversations(id),
            ADD COLUMN message_sequence bigint UNIQUE REFERENCES messages(sequence),
            ADD COLUMN processed_at timestamptz,
            ADD COLUMN rejection_code varchar(32),
            ADD CONSTRAINT whatsapp_inbox_state_check CHECK (state IN ('pending', 'unsupported', 'processed', 'rejected')),
            ADD CONSTRAINT whatsapp_inbox_content_check CHECK (
                (message_type = 'text' AND body IS NOT NULL AND length(body) BETWEEN 1 AND 65536 AND state IN ('pending', 'processed', 'rejected'))
                OR (message_type <> 'text' AND body IS NULL AND state = 'unsupported')),
            ADD CONSTRAINT whatsapp_inbox_result_check CHECK (
                (state IN ('pending', 'unsupported') AND processed_at IS NULL AND conversation_id IS NULL AND message_sequence IS NULL AND rejection_code IS NULL)
                OR (state = 'processed' AND processed_at IS NOT NULL AND conversation_id IS NOT NULL AND message_sequence IS NOT NULL AND rejection_code IS NULL)
                OR (state = 'rejected' AND processed_at IS NOT NULL AND conversation_id IS NULL AND message_sequence IS NULL AND rejection_code IS NOT NULL AND rejection_code IN ('empty_text', 'text_too_long')));

        CREATE TABLE whatsapp_conversations (
            phone_number_id varchar(128) NOT NULL,
            sender_id varchar(128) NOT NULL,
            conversation_id uuid NOT NULL UNIQUE REFERENCES conversations(id),
            PRIMARY KEY (phone_number_id, sender_id)
        );
        CREATE TABLE whatsapp_processing_events (
            inbox_id uuid PRIMARY KEY REFERENCES whatsapp_inbox(id),
            outcome varchar(32) NOT NULL CHECK (outcome IN ('processed', 'rejected')),
            occurred_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        INSERT INTO schema_migrations(version) VALUES (4);
    END IF;
END $$;
