-- Run as a PostgreSQL superuser with psql. Safe to re-run; prompts for the application role's password.
\set ON_ERROR_STOP on

SELECT 'CREATE ROLE hotel_rental_app LOGIN'
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'hotel_rental_app')
\gexec

\password hotel_rental_app

SELECT 'CREATE DATABASE hrms OWNER hotel_rental_app ENCODING ''UTF8'' TEMPLATE template0'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'hrms')
\gexec
