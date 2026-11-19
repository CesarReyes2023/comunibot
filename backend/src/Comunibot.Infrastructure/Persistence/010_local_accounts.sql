DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 10) THEN
        CREATE TABLE local_accounts (
            username varchar(64) PRIMARY KEY,
            subject varchar(256) NOT NULL UNIQUE,
            password_hash bytea NOT NULL CHECK (octet_length(password_hash) = 32),
            salt bytea NOT NULL CHECK (octet_length(salt) = 32),
            iterations integer NOT NULL CHECK (iterations = 600000),
            role varchar(32) NOT NULL CHECK (role = 'Administrator'),
            enabled boolean NOT NULL DEFAULT true,
            failures integer NOT NULL DEFAULT 0,
            locked_until timestamptz,
            created_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        CREATE TABLE local_account_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            subject varchar(256) NOT NULL REFERENCES local_accounts(subject),
            action varchar(32) NOT NULL CHECK (action IN ('created', 'login', 'denied')),
            created_at timestamptz NOT NULL DEFAULT clock_timestamp()
        );
        INSERT INTO schema_migrations(version) VALUES (10);
    END IF;
END $$;
