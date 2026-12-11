CREATE ROLE hookd LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE;

SELECT format('ALTER ROLE hookd PASSWORD %L',
    pg_read_file('/run/secrets/hookd_database_password')) \gexec

ALTER DATABASE hookd OWNER TO hookd;
ALTER SCHEMA public OWNER TO hookd;
