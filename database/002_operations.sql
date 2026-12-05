ALTER TABLE public.outbox ADD COLUMN IF NOT EXISTS event_key text;
CREATE TABLE IF NOT EXISTS public.dispatch_keys(event_key text NOT NULL,recipient text NOT NULL,backup boolean NOT NULL,created_at timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(event_key,recipient,backup));
CREATE TABLE IF NOT EXISTS public.license_renewals(schedule_id uuid NOT NULL,period text NOT NULL,at timestamptz NOT NULL,actor text NOT NULL,PRIMARY KEY(schedule_id,period));
INSERT INTO public.schema_versions(version) VALUES(2) ON CONFLICT DO NOTHING;
