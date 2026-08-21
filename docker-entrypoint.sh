#!/bin/sh
# Runs as root: a bind-mounted ./data (the common docker-compose case) is created
# owned by whoever runs the Docker daemon, not by the appuser uid inside the
# container, so appuser can't write the sqlite db or DataProtection key ring without
# this fixup. Then drop to appuser for the actual process.
set -e

chown appuser:appuser "${DATA_DIR:-/data}"

exec gosu appuser "$@"
