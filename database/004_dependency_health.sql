CREATE TABLE IF NOT EXISTS public.dependency_health(id integer PRIMARY KEY CHECK(id=1),payload jsonb NOT NULL);
INSERT INTO public.schema_versions(version) VALUES(4) ON CONFLICT DO NOTHING;
