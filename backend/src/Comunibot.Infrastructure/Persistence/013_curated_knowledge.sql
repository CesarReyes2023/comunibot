DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 13) THEN
        CREATE TABLE knowledge_topics (material text PRIMARY KEY CHECK (material IN ('basura', 'reciclaje')));
        INSERT INTO knowledge_topics VALUES ('basura'), ('reciclaje');
        CREATE TABLE knowledge_revisions (
            id uuid PRIMARY KEY,
            material text NOT NULL REFERENCES knowledge_topics(material),
            title text NOT NULL CHECK (length(title) BETWEEN 1 AND 120),
            source_url text NOT NULL CHECK (length(source_url) BETWEEN 1 AND 400),
            guidance text NOT NULL CHECK (length(guidance) BETWEEN 1 AND 600),
            recipient text NOT NULL CHECK (length(recipient) BETWEEN 1 AND 120),
            contact_url text NOT NULL CHECK (length(contact_url) BETWEEN 1 AND 400),
            review_by date NOT NULL,
            state text NOT NULL DEFAULT 'draft' CHECK (state IN ('draft', 'approved', 'withdrawn')),
            version bigint NOT NULL DEFAULT 1 CHECK (version > 0),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE UNIQUE INDEX knowledge_one_approved ON knowledge_revisions(material) WHERE state = 'approved';
        CREATE TABLE knowledge_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            revision_id uuid NOT NULL REFERENCES knowledge_revisions(id),
            actor_subject text NOT NULL,
            actor_issuer text NOT NULL,
            action text NOT NULL CHECK (action IN ('created', 'approved', 'withdrawn', 'superseded')),
            version bigint NOT NULL,
            occurred_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE TABLE message_knowledge (
            message_sequence bigint PRIMARY KEY REFERENCES messages(sequence),
            revision_id uuid NOT NULL REFERENCES knowledge_revisions(id)
        );
        INSERT INTO schema_migrations(version) VALUES (13);
    END IF;
END $$;
