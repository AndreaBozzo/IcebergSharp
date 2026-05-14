# Integration tests

Spins up Apache Polaris + MinIO via `docker compose` and validates IcebergSharp
end-to-end against a real REST catalog backed by real object storage.

## Run locally

```bash
docker compose up -d --wait
dotnet test
docker compose down -v
```

## Notes

- The `polaris` service depends on `minio-bootstrap` completing, which creates a
  `warehouse` bucket in MinIO. Without that bucket Polaris cannot register a
  warehouse pointing at `s3://warehouse/`.
- Bootstrap credentials: realm `default-realm`, principal `root`, secret `s3cr3t`.
- MinIO credentials: `minioadmin` / `minioadmin`.
- The Polaris image is pinned to `apache/polaris:1.4.1`. Bump deliberately when
  testing newer releases; do not float to `:latest`.
