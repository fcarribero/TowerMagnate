-- Sessions now store the sha256 of the token as hex, so a leaked table cannot be used as logins.
-- The raw tokens in the old rows cannot be told apart from hashes, so every session is dropped
-- and users log in again.
delete from sessions;

alter table sessions rename column token to token_hash;
alter table sessions add constraint sessions_token_hash_hex check (token_hash ~ '^[0-9a-f]{64}$');
