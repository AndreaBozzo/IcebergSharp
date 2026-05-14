# Contributing to IcebergSharp

Thanks for your interest. IcebergSharp is in early development. The fastest way to
help right now is to **stress-test prereleases against your own catalog** and open
issues with concrete reproductions.

## Before opening a PR

1. **Open an issue first.** For anything larger than a typo or a one-line fix, please
   discuss the change in an issue before sending a PR. IcebergSharp has a deliberately
   narrow scope (read-only, REST catalogs, copy-on-write) — see the [scope section][scope]
   in the README. PRs that expand the scope without prior discussion will likely be
   declined regardless of code quality.
2. **One concern per PR.** Refactors, features, and fixes should be separate PRs.
3. **Sign your commits.** `git commit -s` adds a `Signed-off-by:` trailer attesting
   to the [Developer Certificate of Origin](https://developercertificate.org).

[scope]: README.md#scope-what-this-library-does-and-does-not-do

## Development setup

```bash
git clone https://github.com/AndreaBozzo/IcebergSharp.git
cd IcebergSharp
dotnet restore
dotnet build
dotnet test --filter "Category!=Integration"
```

Requirements:

- .NET 9 SDK (matches `global.json`)
- Docker (for integration tests with Polaris + MinIO)

## Running integration tests

Integration tests live in `tests/IcebergSharp.Integration` and spin up Polaris and
MinIO via Testcontainers. They are gated and only run when you explicitly opt in:

```bash
dotnet test tests/IcebergSharp.Integration
```

They are excluded from the default `dotnet test` invocation in CI for unit-test runs.

## Code style

- `.editorconfig` is authoritative. Run `dotnet format` before committing.
- Nullable reference types are enabled everywhere — no `!` to silence the analyzer
  unless you can justify it in a comment.
- Public API uses `IAsyncEnumerable<T>` for streaming, not `Task<List<T>>`.
- No `async void` outside event handlers. No fire-and-forget without a comment.
- Prefer `readonly record struct` for small value types in hot paths.
- AOT-friendly: avoid reflection in the read path. `System.Text.Json` source generators
  for metadata DTOs.

## Commit messages

Conventional commits encouraged but not enforced:

```
feat(reader): pushdown null-count predicate to manifest pruning
fix(rest): handle 419 token-expired by retrying once with refreshed creds
docs(readme): clarify v1 non-goals
```

## License

By contributing you agree that your contributions will be dual-licensed under
[MIT](LICENSE-MIT) and [Apache 2.0](LICENSE-APACHE), matching the project license.
