DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 15) THEN
        CREATE TABLE community_cases (
            id uuid PRIMARY KEY,
            conversation_id uuid NOT NULL UNIQUE REFERENCES conversations(id),
            snapshot jsonb NOT NULL CHECK (jsonb_typeof(snapshot) = 'object'),
            state text NOT NULL DEFAULT 'open' CHECK (state IN ('open', 'in_progress', 'resolved', 'closed')),
            outcome text CHECK (outcome IN ('collection_completed', 'redirected', 'unable_to_confirm')),
            follow_up_at timestamptz,
            version bigint NOT NULL DEFAULT 1 CHECK (version > 0),
            updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            CHECK ((state IN ('open', 'in_progress') AND outcome IS NULL) OR
                (state IN ('resolved', 'closed') AND outcome IS NOT NULL AND follow_up_at IS NULL))
        );
        CREATE INDEX cases_follow_up ON community_cases(follow_up_at) WHERE follow_up_at IS NOT NULL;
        CREATE TABLE community_case_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            case_id uuid NOT NULL REFERENCES community_cases(id),
            action text NOT NULL CHECK (action IN ('created', 'updated')),
            state text NOT NULL,
            outcome text,
            follow_up_at timestamptz,
            version bigint NOT NULL,
            actor_subject varchar(256) NOT NULL CHECK (length(btrim(actor_subject)) > 0),
            actor_issuer varchar(256) NOT NULL CHECK (length(btrim(actor_issuer)) > 0),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
            UNIQUE(case_id, version)
        );
        INSERT INTO schema_migrations(version) VALUES (15);
    END IF;
END $$;
