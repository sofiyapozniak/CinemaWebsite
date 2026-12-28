#!/bin/sh
set -eu
[ -n "${MINIO_ROOT_USER:-}" ] && [ "$MINIO_ROOT_USER" != minioadmin ] || { echo 'Set a non-default root user' >&2; exit 1; }
[ "${#MINIO_ROOT_PASSWORD}" -ge 20 ] && [ "$MINIO_ROOT_PASSWORD" != minioadmin ] || { echo 'Set a root password of at least 20 characters' >&2; exit 1; }
exec minio server /mnt/data --license /run/secrets/minio_license --console-address ":9001"
