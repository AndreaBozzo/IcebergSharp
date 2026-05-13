# IcebergSharp

> A vendor-neutral .NET reader for [Apache Iceberg](https://iceberg.apache.org) tables.

[![CI](https://github.com/andreabozzo/IcebergSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/andreabozzo/IcebergSharp/actions/workflows/ci.yml)
[![License: MIT OR Apache-2.0](https://img.shields.io/badge/license-MIT%20OR%20Apache--2.0-blue)](#license)
[![.NET](https://img.shields.io/badge/.NET-9.0%20%7C%208.0-512BD4)](#requirements)

IcebergSharp lets .NET applications read Apache Iceberg tables directly from a REST
catalog (Apache Polaris, Project Nessie, Snowflake Open Catalog, AWS Glue, lakekeeper,
Unity Catalog) without going through Spark, Trino, or any JVM service.

The library handles the things that make Iceberg interesting and hard to get right:
field-id resolution for schema evolution, partition pruning at the manifest level,
column-stats pruning at the data-file level, and time travel via snapshots.

> **Status:** Phase 0 — repository scaffolding only. No public API yet. See the
> [roadmap](#roadmap) for what is coming and when.

---

## Scope (what this library does and does NOT do)

**In scope for v1:**

- Read-only access to Iceberg tables.
- REST Catalog client (spec-compliant, with dynamic endpoint discovery).
- AWS Glue Iceberg REST endpoint (SigV4 auth).
- Local, S3, and Azure Data Lake Storage Gen2 file IO.
- Parquet data files with field-id resolution.
- Partition pruning, column-stats pruning, projection pushdown.
- Time travel: scan any historical snapshot by id or timestamp.
- Schema evolution: add column, drop column, rename column, type promotion.
- Apache Arrow output adapter for zero-copy interop with DuckDB.NET / Polars.NET / ML.NET.

**Out of scope for v1 (explicit non-goals):**

- ❌ **No write path.** No `CREATE TABLE`, no `INSERT`, no commits, no snapshot creation,
  no manifest writing. Writing Iceberg correctly is ~70% of the engineering effort and
  ~90% of the bugs in existing implementations. The goal of v1 is "read-only, done well."
- ❌ **No merge-on-read / delete files.** v1 reads copy-on-write tables only. Position
  and equality delete files are skipped with a clear warning. Most analytical workloads
  on Iceberg are still COW-dominant.
- ❌ **No Hive Metastore.** REST catalogs only. If you are on HMS, point an Iceberg REST
  adapter at it and use IcebergSharp against the adapter.
- ❌ **No bundled SQL engine.** IcebergSharp exposes `IAsyncEnumerable<RecordBatch>` and
  Arrow streams; bring your own query layer (DuckDB.NET, Microsoft.Data.Analysis, etc.).

These boundaries are load-bearing. Re-discussing them risks turning the project into a
half-finished Iceberg engine instead of a focused, reliable reader.

---

## Requirements

- .NET 9 SDK (recommended) or .NET 8 SDK.
- For integration tests: Docker (for Polaris + MinIO containers).

The shipped packages multi-target `net9.0` and `net8.0`. `net8.0` is supported until
its LTS end-of-life (November 2026).

---

## Installation (planned, not yet published)

```bash
dotnet add package IcebergSharp.Core
dotnet add package IcebergSharp.Catalog
dotnet add package IcebergSharp.Reader
dotnet add package IcebergSharp.IO          # local + S3 + ADLS
dotnet add package IcebergSharp.Arrow       # optional: Apache Arrow output
```

---

## Quick start (target API for v1.0)

```csharp
using IcebergSharp;
using IcebergSharp.Catalog.Rest;
using IcebergSharp.Expressions;

// 1. Connect to a REST catalog (Polaris, Nessie, Glue, Snowflake Open Catalog, ...).
var catalog = new RestCatalog(new RestCatalogOptions
{
    Uri       = new Uri("https://polaris.example.com/api/catalog"),
    Warehouse = "analytics",
    Auth      = new OAuth2ClientCredentials(clientId, clientSecret),
});

// 2. Load a table.
var table = await catalog.LoadTableAsync(("sales", "orders"));

// 3. Plan a scan with predicate + projection pushdown.
var scan = table.NewScan()
    .Filter(Expressions.And(
        Expressions.GreaterThan("order_date", new DateOnly(2024, 1, 1)),
        Expressions.Equal("region", "EU")))
    .Select("order_id", "customer_id", "amount");

// 4. Stream the results — each task is one data file with an optional residual filter.
await foreach (var task in scan.PlanFilesAsync())
{
    using var reader = await task.OpenReaderAsync();
    await foreach (var record in reader.ReadAsync())
    {
        Console.WriteLine($"{record["order_id"]}: {record["amount"]}");
    }
}

// 5. Time travel — same API, historical snapshot.
var lastWeek = table.NewScan()
    .UseSnapshot(snapshotId: 1234567890L)
    .Select("*");
```

---

## Compatibility

See [docs/compatibility-matrix.md](docs/compatibility-matrix.md) for the up-to-date
matrix of supported catalogs, table-format versions, and storage backends.

Target servers for v1:

- Apache Polaris (reference implementation)
- Project Nessie
- AWS Glue Iceberg REST
- Snowflake Open Catalog
- lakekeeper

---

## Roadmap

| Phase | Weeks | Deliverable |
| --- | --- | --- |
| 0. Scaffolding | done | Repo, CI, license, solution layout |
| 1. Core types & metadata | 1-2 | `Schema`, `TableMetadata`, JSON parser |
| 2. Avro manifest reader | 3-4 | Custom mini Avro OCF reader for manifests |
| 3. REST catalog client | 5-6 | OAuth2 / Bearer / SigV4, dynamic discovery |
| 4. Scan planning & pruning | 7-8 | Partition + stats pruning, residual filters |
| 5. Parquet + schema evolution | 9-10 | Field-id resolution, add/drop/rename column |
| 6. Polish & release | 11-12 | NuGet 1.0.0, Power BI sample, blog post |

---

## Architecture overview

```
Catalog
  └─ Namespace (e.g. "analytics.sales")
       └─ Table
            └─ TableMetadata (pointer held by the catalog)
                 ├─ Schema (with field-ids)
                 ├─ PartitionSpec[]   ← evolves over time
                 ├─ SortOrder[]
                 └─ Snapshot[]
                      └─ Manifest list file (Avro)
                           └─ ManifestFile[]
                                └─ DataFile[] (Parquet w/ field-id annotations)
```

The reader's job is: given `catalog.LoadTable(...)`, walk this tree, apply partition +
stats pruning, and stream rows from Parquet with correct field-id resolution.

---

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). The project is in early development — the
fastest way to help is to try the prerelease packages once Phase 1 ships and report
incompatibilities against your specific catalog.

---

## License

Dual licensed under your choice of:

- [MIT License](LICENSE-MIT)
- [Apache License, Version 2.0](LICENSE-APACHE)

This product is **not** affiliated with, endorsed by, or sponsored by the Apache
Software Foundation. Apache, Apache Iceberg, Iceberg, and the Apache feather logo are
trademarks of the Apache Software Foundation.
