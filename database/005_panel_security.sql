CREATE INDEX IF NOT EXISTS ix_panel_access_time ON public.audit(at DESC,id DESC) WHERE operation LIKE 'panel.%';
CREATE INDEX IF NOT EXISTS ix_panel_access_actor_time ON public.audit(actor,at DESC,id DESC) WHERE operation LIKE 'panel.%';
INSERT INTO public.schema_versions(version) VALUES(5) ON CONFLICT DO NOTHING;
