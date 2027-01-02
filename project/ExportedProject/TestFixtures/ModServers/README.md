# Mod server fixtures

- `signed-site/`: a server's files as `tools/mod-catalog.py --sign` makes them (a throwaway key, its private half
  deleted; its public half is `signed-site.key.pub`, fingerprint `B91A 5062 2470 E94D`): Lantern Tales 1.2.0 with
  1.1.0 as its earlier version and 1.3.0 revoked as malicious, Ember Isles 2.0.0, and Ashen Road revoked in every
  version (only its revocation is listed). The game's tests and the catalog tool's tests both check its signature.
- `lantern-1.3.0.zip`: the revoked Lantern Tales 1.3.0, which the server no longer serves, for tests that start with it
  installed.
