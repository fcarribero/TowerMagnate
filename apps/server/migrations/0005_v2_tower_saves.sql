create table towers_v2 (
  user_id bigint primary key references users (id) on delete cascade,
  seed bigint not null check (seed >= 0 and seed < 4294967296),
  play_token text,
  created_at timestamptz not null default now()
);

create table tower_saves_v2 (
  id bigint generated always as identity primary key,
  user_id bigint not null references towers_v2 (user_id) on delete cascade,
  schema_version integer not null check (schema_version >= 1),
  save_gz bytea not null,
  saved_at timestamptz not null default clock_timestamp()
);

alter table tower_saves_v2 alter column save_gz set storage external;

create index tower_saves_v2_latest_idx on tower_saves_v2 (user_id, saved_at desc, id desc);
