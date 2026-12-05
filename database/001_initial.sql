CREATE TABLE IF NOT EXISTS schema_versions(version int PRIMARY KEY, applied_at timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS configuration(id int PRIMARY KEY CHECK(id=1),version int NOT NULL,payload jsonb NOT NULL);
CREATE TABLE IF NOT EXISTS signins(tenant uuid NOT NULL,id text NOT NULL,occurred_at timestamptz NOT NULL,user_id text,category text NOT NULL,payload jsonb NOT NULL,PRIMARY KEY(tenant,id));
CREATE INDEX IF NOT EXISTS ix_signins_time ON signins(occurred_at);
CREATE INDEX IF NOT EXISTS ix_signins_user_time ON signins(user_id,occurred_at);
CREATE TABLE IF NOT EXISTS checkpoints(stream text PRIMARY KEY,collected_through timestamptz NOT NULL);
CREATE TABLE IF NOT EXISTS incidents(id uuid PRIMARY KEY,fingerprint text NOT NULL,updated_at timestamptz NOT NULL,last_seen timestamptz NOT NULL,status text NOT NULL,payload jsonb NOT NULL);
CREATE UNIQUE INDEX IF NOT EXISTS ix_incident_open ON incidents(fingerprint) WHERE status IN ('Open','Investigating');
CREATE INDEX IF NOT EXISTS ix_incident_time ON incidents(updated_at);
CREATE TABLE IF NOT EXISTS audit(id uuid PRIMARY KEY,at timestamptz NOT NULL,actor text NOT NULL,operation text NOT NULL,target text NOT NULL,detail text NOT NULL);
CREATE TABLE IF NOT EXISTS actions(id uuid PRIMARY KEY,incident_id uuid NOT NULL,user_id text NOT NULL,action text NOT NULL,requested_by text NOT NULL,at timestamptz NOT NULL,status text NOT NULL,reason text NOT NULL);
CREATE UNIQUE INDEX IF NOT EXISTS ix_action_once ON actions(incident_id,user_id,action) WHERE status IN ('Pending','Succeeded','Unknown');
CREATE TABLE IF NOT EXISTS outbox(id uuid PRIMARY KEY,incident_id uuid NOT NULL,recipient text NOT NULL,backup bool NOT NULL,subject text NOT NULL,body text NOT NULL,attempts int NOT NULL DEFAULT 0,next_attempt timestamptz NOT NULL DEFAULT now(),created_at timestamptz NOT NULL DEFAULT now(),status text NOT NULL DEFAULT 'Pending',error text);
CREATE INDEX IF NOT EXISTS ix_outbox_due ON outbox(next_attempt) WHERE status='Pending';
INSERT INTO schema_versions(version) VALUES(1) ON CONFLICT DO NOTHING;
CREATE OR REPLACE FUNCTION public.guard_cleanup(raw_days integer, incident_days integer) RETURNS void
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,public AS $$
BEGIN
 IF raw_days<7 OR raw_days>730 OR incident_days<raw_days OR incident_days>3650 THEN RAISE EXCEPTION 'Invalid retention'; END IF;
 DELETE FROM public.signins WHERE ctid IN (SELECT ctid FROM public.signins WHERE occurred_at<now()-raw_days*interval '1 day' LIMIT 2000);
 DELETE FROM public.incidents WHERE ctid IN (SELECT ctid FROM public.incidents WHERE last_seen<now()-incident_days*interval '1 day' LIMIT 2000);
 DELETE FROM public.audit WHERE ctid IN (SELECT ctid FROM public.audit WHERE at<now()-incident_days*interval '1 day' LIMIT 2000);
 DELETE FROM public.outbox WHERE ctid IN (SELECT ctid FROM public.outbox WHERE created_at<now()-interval '30 days' AND status<>'Pending' LIMIT 2000);
 DELETE FROM public.actions WHERE ctid IN (SELECT ctid FROM public.actions WHERE at<now()-incident_days*interval '1 day' AND status<>'Pending' LIMIT 2000);
END; $$;
REVOKE ALL ON FUNCTION public.guard_cleanup(integer,integer) FROM PUBLIC;
