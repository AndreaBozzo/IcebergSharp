# Changelog

All notable changes to IcebergSharp are documented here. The format is based on
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and this project follows
[Semantic Versioning](https://semver.org/).

Until the 1.0.0 release the public API is unstable. Minor and patch entries during
the 0.x line may include breaking changes; they will always be called out under
**Changed** with a `BREAKING:` prefix.

## [Unreleased]

### Added
- Phase 0 scaffolding: solution layout, CI, license, scope and roadmap.
- Phase 1 core types and metadata: `Schema`, `IcebergType` hierarchy,
  `TableMetadata` JSON parser, and fixture-based round-trip tests.
- Phase 2 Avro manifest reading: stream-based manifest-list and manifest readers,
  Avro OCF `null` / `deflate` codecs, dynamic schema parsing, and Phase 2 smoke
  coverage from metadata to manifests.
- Phase 3 REST catalog client: config discovery, namespace and table listing,
  table metadata loading, REST error mapping, and bearer / OAuth2 client
  credentials / AWS SigV4 authentication.

### Changed
- CI now enforces whitespace, style, and analyzer fixes explicitly with
  `dotnet format --verify-no-changes`.

### Fixed
- Hardened Avro decoding and schema parsing against truncated schema JSON,
  oversized encoded lengths, invalid block headers, and invalid logical-type
  annotations.

[Unreleased]: https://github.com/AndreaBozzo/IcebergSharp/commits/main
