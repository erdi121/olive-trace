-- One table holds the whole history of the estate.
-- The app runs this file at every start, so it only creates what is missing.

create table if not exists events (
    sequence      bigint      primary key check (sequence > 0),
    recorded_at   timestamptz not null,
    recorded_by   text        not null check (recorded_by <> ''),
    -- json and not jsonb: jsonb sorts the keys, and then the hash would no longer fit the text.
    payload       json        not null check (payload ->> 'type' is not null),
    previous_hash text        not null check (length(previous_hash) = 64),
    hash          text        not null unique check (length(hash) = 64)
);

comment on table events is 'Everything that happened at the estate, in order. Rows are only added.';

-- The history is final: the database refuses changes, even from the app itself.
create or replace function refuse_change() returns trigger
language plpgsql as $$
begin
    raise exception 'Events are final. Record a new event instead.' using errcode = 'restrict_violation';
end;
$$;

create or replace trigger events_are_final
    before update or delete on events
    for each row execute function refuse_change();

create or replace trigger events_stay
    before truncate on events
    for each statement execute function refuse_change();
