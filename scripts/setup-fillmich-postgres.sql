-- Run with psql while connected to a maintenance database such as postgres.
-- Replace the password placeholder before running; this script recreates fillmich.
-- PostgreSQL's default PUBLIC CONNECT can allow connections to other databases.
DROP DATABASE IF EXISTS fillmich WITH (FORCE);

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'fillmich-app') THEN
        CREATE ROLE "fillmich-app"
            LOGIN
            PASSWORD 'REPLACE_WITH_A_STRONG_PASSWORD'
            NOSUPERUSER
            NOCREATEDB
            NOCREATEROLE
            NOREPLICATION
            NOBYPASSRLS;
    ELSE
        ALTER ROLE "fillmich-app"
            LOGIN
            PASSWORD 'REPLACE_WITH_A_STRONG_PASSWORD'
            NOSUPERUSER
            NOCREATEDB
            NOCREATEROLE
            NOREPLICATION
            NOBYPASSRLS;
    END IF;
END
$$;

CREATE DATABASE fillmich OWNER "fillmich-app";

REVOKE ALL ON DATABASE fillmich FROM PUBLIC;
GRANT CONNECT, TEMPORARY ON DATABASE fillmich TO "fillmich-app";

\connect fillmich

REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT USAGE, CREATE ON SCHEMA public TO "fillmich-app";
