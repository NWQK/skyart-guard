ALTER TABLE public.outbox ADD COLUMN IF NOT EXISTS sent_at timestamptz;
ALTER TABLE public.outbox ADD COLUMN IF NOT EXISTS updated_at timestamptz NOT NULL DEFAULT now();
CREATE INDEX IF NOT EXISTS ix_outbox_status_created ON public.outbox(status,created_at DESC);
CREATE INDEX IF NOT EXISTS ix_outbox_event ON public.outbox(event_key);
CREATE INDEX IF NOT EXISTS ix_signins_tenant_time ON public.signins(tenant,occurred_at);
CREATE INDEX IF NOT EXISTS ix_signins_device_baseline ON public.signins(tenant,user_id,(payload->>'deviceId'),occurred_at DESC)
WHERE category='signIn' AND payload->>'errorCode'='0' AND coalesce(payload->>'deviceId','')<>'';
INSERT INTO public.schema_versions(version) VALUES(3) ON CONFLICT DO NOTHING;
