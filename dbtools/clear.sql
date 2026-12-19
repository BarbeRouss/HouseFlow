-- Empties the public schema before a restore: `dbtools restore` runs it, in the same
-- transaction as the restore itself (psql -1).
--
-- Identity sequences (GENERATED … AS IDENTITY, which EF's UseIdentityByDefaultColumn emits)
-- belong to their column: PostgreSQL refuses to drop one on its own ("cannot drop sequence …
-- because column … requires it"), and which comes first, the table or its sequence, depends
-- on the order of pg_class. They are skipped here and leave with their table (DROP TABLE …
-- CASCADE). `serial` sequences (deptype 'a') and standalone ones are dropped as before.
DO $$
DECLARE stmt text;
BEGIN
  FOR stmt IN
    SELECT format('DROP %s IF EXISTS %I.%I CASCADE',
                  CASE c.relkind WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW'
                                 WHEN 'S' THEN 'SEQUENCE' ELSE 'TABLE' END,
                  n.nspname, c.relname)
    FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
    WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm', 'S')
      AND NOT (c.relkind = 'S' AND EXISTS (
        SELECT 1 FROM pg_depend d
        WHERE d.classid = 'pg_class'::regclass AND d.objid = c.oid AND d.deptype = 'i'))
  LOOP
    EXECUTE stmt;
  END LOOP;
END $$;
