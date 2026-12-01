#!/bin/sh
set -eu

: "${REDIS_ADMIN_PASSWORD:?defina REDIS_ADMIN_PASSWORD no src/Asta.API/.env}"
: "${REDIS_APP_PASSWORD:?defina REDIS_APP_PASSWORD no src/Asta.API/.env}"

# ACL gerado no start: a senha não fica versionada.
# - admin: tudo (administração/inspeção).
# - asta: só as chaves e canais com prefixo "asta:", só read/write/pubsub/connection.
cat > /tmp/users.acl <<EOF
user default off
user admin on >${REDIS_ADMIN_PASSWORD} ~* &* +@all
user asta on >${REDIS_APP_PASSWORD} ~asta:* &asta:* +@read +@write +@pubsub +@connection
EOF

chmod 600 /tmp/users.acl

exec "$@"
