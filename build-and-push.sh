#!/bin/sh
# Builds this folder's image and pushes it to the private registry, per the
# workflow documented in /docker/registry/README.md. Run this on a host that can
# actually reach registry.internal and has a working `docker build` (see that
# app's own README for why that currently isn't this devbox).
#
# Usage: ./build-and-push.sh [tag]   (tag defaults to "latest")
set -e

TAG="${1:-latest}"
IMAGE="registry.internal/slide-control:${TAG}"

cd "$(dirname "$0")"
docker build -t "$IMAGE" .
docker push "$IMAGE"

echo
echo "Pushed $IMAGE"
echo "On a host running it: docker pull $IMAGE && (cd /docker/slide-control && docker compose up -d)"
