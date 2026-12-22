#!/bin/sh
set -eu
[ -n "${MINIO_ACCESS_KEY:-}" ] && [ "$MINIO_ACCESS_KEY" != "$MINIO_ROOT_USER" ] && [ "$MINIO_ACCESS_KEY" != minioadmin ] || { echo 'Set a separate API user' >&2; exit 1; }
[ "${#MINIO_SECRET_KEY}" -ge 20 ] && [ "$MINIO_SECRET_KEY" != "$MINIO_ROOT_PASSWORD" ] || { echo 'Set a separate API secret of at least 20 characters' >&2; exit 1; }
# Do not enable shell tracing here. Credentials must never appear in logs.
attempt=0
until mc alias set cinema http://aistor:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null 2>&1 && mc ready cinema >/dev/null 2>&1; do
    attempt=$((attempt + 1))
    [ "$attempt" -lt 60 ] || { echo 'AIStor readiness timeout' >&2; exit 1; }
    sleep 2
done
for bucket in movie-posters movie-stills movie-trailers; do
    mc mb --ignore-existing "cinema/$bucket" >/dev/null
    mc anonymous set none "cinema/$bucket" >/dev/null
done
mc admin policy create cinema cinema-media /config/policy.json >/dev/null
mc admin user add cinema "$MINIO_ACCESS_KEY" "$MINIO_SECRET_KEY" >/dev/null
mc admin policy attach cinema cinema-media --user "$MINIO_ACCESS_KEY" >/dev/null
echo 'Media buckets and API account are ready'
