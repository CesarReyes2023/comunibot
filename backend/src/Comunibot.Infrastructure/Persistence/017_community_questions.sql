DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 17) THEN
        ALTER TABLE knowledge_topics DROP CONSTRAINT knowledge_topics_material_check;
        ALTER TABLE knowledge_topics ADD CONSTRAINT knowledge_topics_material_check
            CHECK (material IN ('basura', 'reciclaje') OR material ~ '^faq-(0[1-9]|10)-0[1-5]$');
        INSERT INTO knowledge_topics(material)
            SELECT 'faq-' || lpad(t::text, 2, '0') || '-' || lpad(q::text, 2, '0')
            FROM generate_series(1,10) t CROSS JOIN generate_series(1,5) q;
        INSERT INTO schema_migrations(version) VALUES (17);
    END IF;
END $$;
