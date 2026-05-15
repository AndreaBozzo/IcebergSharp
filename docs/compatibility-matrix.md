# Compatibility matrix

> Last updated: Phase 2 development. Entries marked _planned_ are targets, not
> validated yet.

## Catalogs

| Catalog | Version tested | Auth | Status |
| --- | --- | --- | --- |
| Apache Polaris | _planned_ (latest) | OAuth2 client credentials | 🟡 planned for Phase 3 |
| Project Nessie | _planned_ | Bearer token | 🟡 planned for Phase 3 |
| AWS Glue (Iceberg REST) | _planned_ | AWS SigV4 | 🟡 planned for Phase 3 |
| Snowflake Open Catalog | _planned_ | OAuth2 client credentials | 🟡 planned for Phase 3 |
| lakekeeper | _planned_ | OAuth2 | 🟡 planned for Phase 3 |
| Unity Catalog (OSS) | _planned_ | Bearer token | 🟢 stretch goal |
| Hive Metastore | not supported | — | ⛔ out of scope, use a REST adapter |

## Table format versions

| Spec version | Status |
| --- | --- |
| v1 | ✅ metadata JSON + Avro manifests covered by unit fixtures |
| v2 | ✅ metadata JSON + Avro manifests covered by unit fixtures |
| v3 | 🟢 stretch goal — depends on spec stability |

## Storage backends

| Backend | Driver | Status |
| --- | --- | --- |
| Local filesystem | `System.IO` | 🟡 planned for Phase 2 |
| AWS S3 | `AWSSDK.S3` | 🟡 planned for Phase 5 |
| Azure Data Lake Storage Gen2 | `Azure.Storage.Files.DataLake` | 🟡 planned for Phase 5 |
| Google Cloud Storage | TBD | 🟢 community contribution welcome |
| MinIO / S3-compatible | `AWSSDK.S3` with custom endpoint | 🟡 planned for Phase 5 |

## File formats inside the table

| Format | Read | Write |
| --- | --- | --- |
| Iceberg manifest Avro OCF | ✅ `null` + `deflate` codecs | ⛔ out of scope for v1 |
| Parquet | 🟡 planned for Phase 5 | ⛔ out of scope for v1 |
| ORC | ⛔ out of scope for v1 | ⛔ out of scope for v1 |
| Avro (data files, not manifests) | ⛔ out of scope for v1 | ⛔ out of scope for v1 |

## Iceberg features

| Feature | Status |
| --- | --- |
| Table metadata JSON parsing | ✅ validated with v1/v2 fixtures |
| Manifest-list reading | ✅ stream-based Avro OCF reader |
| Manifest reading | ✅ stream-based Avro OCF reader |
| Schema evolution (add / drop / rename / promote) | 🟡 planned for Phase 5 |
| Partition spec evolution | 🟡 planned for Phase 4 |
| Snapshot isolation / time travel | 🟡 planned for Phase 4 |
| Partition pruning | 🟡 planned for Phase 4 |
| Column-stats pruning | 🟡 planned for Phase 4 |
| Hidden partitioning (transforms) | 🟡 planned for Phase 4 |
| Sort orders | 🟢 informational only in v1 |
| Position delete files | ⛔ out of scope for v1 |
| Equality delete files | ⛔ out of scope for v1 |
| Branching / tagging | 🟢 stretch goal |

Legend: 🟡 planned · 🟢 stretch / nice-to-have · ⛔ explicitly out of scope · ✅ validated
