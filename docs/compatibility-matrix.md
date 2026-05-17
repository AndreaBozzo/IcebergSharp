# Compatibility matrix

> Last updated: Phase 3 development. Catalog client entries marked _unit-covered_
> are implemented against fake HTTP responses but not yet validated against live
> catalog servers.

## Catalogs

| Catalog | Version tested | Auth | Status |
| --- | --- | --- | --- |
| Apache Polaris | _unit-covered_ | OAuth2 client credentials | 🟡 live validation pending |
| Project Nessie | _unit-covered_ | Bearer token | 🟡 live validation pending |
| AWS Glue (Iceberg REST) | _unit-covered_ | AWS SigV4 | 🟡 live validation pending |
| Snowflake Open Catalog | _unit-covered_ | OAuth2 client credentials | 🟡 live validation pending |
| lakekeeper | _unit-covered_ | OAuth2 | 🟡 live validation pending |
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
| Local filesystem | `System.IO` | 🟡 planned for Phase 5 |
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

Legend: 🟡 planned or pending validation · 🟢 stretch / nice-to-have · ⛔ explicitly out of scope · ✅ validated
