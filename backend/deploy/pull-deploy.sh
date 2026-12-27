#!/bin/sh
# Pull deploy for a server that CI cannot reach (a home server behind a Cloudflare tunnel, no inbound SSH).
# CI pushes the backend image to GHCR (tag "development" from develop, "production" from main); a systemd
# timer runs this script every 2 minutes per environment and deploys the image when its tag moved:
#   sh pull-deploy.sh /srv/resort-island-prod
# The directory holds .env (the app's configuration, from server.env.example) and deploy.env:
#   IMAGE=ghcr.io/samom225/resort_island-backend:production
#   CONTAINER=resort-island-prod
#   PORT=8097
# The database is external (DB_HOST in .env), so the stack is a single container on 127.0.0.1:PORT.
# A failing migration or health check leaves the previous container running and exits non-zero.
set -eu

dir="${1:?usage: pull-deploy.sh <environment directory>}"
cd "$dir"
. ./deploy.env
: "${IMAGE:?deploy.env: IMAGE}" "${CONTAINER:?deploy.env: CONTAINER}" "${PORT:?deploy.env: PORT}"

docker pull --quiet "$IMAGE" > /dev/null
new=$(docker image inspect --format '{{.Id}}' "$IMAGE")
current=$(docker inspect --format '{{.Image}}' "$CONTAINER" 2> /dev/null || true)
[ "$new" = "$current" ] && exit 0

echo "==> Deploying $IMAGE ($new) as $CONTAINER"

echo "==> Running migrations and seeding initial data"
docker run --rm --env-file .env "$IMAGE" php artisan migrate --force --seed

echo "==> Replacing the container"
docker rm --force "$CONTAINER-previous" > /dev/null 2>&1 || true
if docker inspect "$CONTAINER" > /dev/null 2>&1; then
    docker stop "$CONTAINER" > /dev/null
    docker rename "$CONTAINER" "$CONTAINER-previous"
fi
docker run --detach --name "$CONTAINER" --restart unless-stopped --env-file .env \
    --publish "127.0.0.1:$PORT:8080" "$IMAGE" > /dev/null

echo "==> Health check"
status=000
for _ in $(seq 1 40); do
    sleep 3
    status=$(curl --silent --output /dev/null --write-out '%{http_code}' "http://127.0.0.1:$PORT/up" || true)
    [ "$status" = 200 ] && break
done

if [ "$status" != 200 ]; then
    echo "Health check failed (HTTP $status), rolling back" >&2
    docker logs --tail 40 "$CONTAINER" >&2 || true
    docker rm --force "$CONTAINER" > /dev/null
    if docker inspect "$CONTAINER-previous" > /dev/null 2>&1; then
        docker rename "$CONTAINER-previous" "$CONTAINER"
        docker start "$CONTAINER" > /dev/null
    fi
    exit 1
fi

docker rm --force "$CONTAINER-previous" > /dev/null 2>&1 || true
docker image prune --force > /dev/null
echo "==> Deployed $IMAGE as $CONTAINER"
