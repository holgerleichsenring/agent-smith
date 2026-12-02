#!/usr/bin/env bash
# apply-k8s-secret.sh
#
# Syncs your local .env into the Kubernetes agentsmith-secrets secret.
# Run this once after initial setup and whenever you change .env.
#
# Usage:
#   chmod +x apply-k8s-secret.sh
#   ./apply-k8s-secret.sh
#   ./apply-k8s-secret.sh --namespace agentsmith   # optional: target namespace

set -euo pipefail

# --- defaults ---
ENV_FILE=".env"
SECRET_NAME="agentsmith-secrets"
NAMESPACE="default"

# --- parse optional args ---
while [[ $# -gt 0 ]]; do
  case "$1" in
    --namespace|-n) NAMESPACE="$2"; shift 2 ;;
    --env-file)     ENV_FILE="$2";  shift 2 ;;
    --help|-h)
      echo "Usage: $0 [--namespace <ns>] [--env-file <path>]"
      exit 0 ;;
    *) echo "Unknown argument: $1"; exit 1 ;;
  esac
done

# --- checks ---
if [[ ! -f "$ENV_FILE" ]]; then
  echo "❌  $ENV_FILE not found. Copy .env.example and fill in your values."
  exit 1
fi

if ! command -v kubectl &>/dev/null; then
  echo "❌  kubectl not found. Install it and make sure your cluster is reachable."
  exit 1
fi

if ! kubectl cluster-info &>/dev/null; then
  echo "❌  Cannot reach Kubernetes cluster. Is Docker Desktop / your cluster running?"
  exit 1
fi

echo "📦  Reading $ENV_FILE ..."

# --- load .env (skip comments and empty lines) ---
set -a
# shellcheck disable=SC1090
source <(grep -v '^\s*#' "$ENV_FILE" | grep -v '^\s*$')
set +a

# --- build kubectl args ---
LITERAL_ARGS=()

add_literal() {
  local key="$1"
  local value="${2:-}"
  LITERAL_ARGS+=("--from-literal=${key}=${value}")
}

add_literal "anthropic-api-key"   "${ANTHROPIC_API_KEY:-}"
add_literal "openai-api-key"      "${OPENAI_API_KEY:-}"
add_literal "gemini-api-key"      "${GEMINI_API_KEY:-}"
add_literal "github-token"        "${GITHUB_TOKEN:-}"
# 2026-09-23-4722b: an agent naming its own api_key_secret needs that name as a key here too.
# The derivation is the env var lower-cased with underscores turned into dashes, so
# COPILOT_TOKEN_TEAM_A becomes copilot-token-team-a. Add it with add_literal beside these.
add_literal "copilot-github-token" "${COPILOT_GITHUB_TOKEN:-}"
# 2026-10-02-5f89a: a repo, connection or tracker authenticates with the secret its auth names;
# a second GitLab instance or Azure DevOps organization needs its own variable, added here with
# add_literal and mapped in the configmap's secrets: catalog.
add_literal "azure-devops-token"  "${AZURE_DEVOPS_TOKEN:-}"
add_literal "gitlab-token"        "${GITLAB_TOKEN:-}"
add_literal "jira-token"          "${JIRA_TOKEN:-}"
add_literal "jira-email"          "${JIRA_EMAIL:-}"
add_literal "slack-bot-token"     "${SLACK_BOT_TOKEN:-}"
add_literal "slack-signing-secret" "${SLACK_SIGNING_SECRET:-}"

# p0506: the webhook shared secrets. jira-webhook-secret has been declared in
# 4-secret-template.yaml since it was written and nothing ever wrote it.
add_literal "github-webhook-secret" "${GITHUB_WEBHOOK_SECRET:-}"
add_literal "gitlab-webhook-token"  "${GITLAB_WEBHOOK_TOKEN:-}"
add_literal "azdo-webhook-secret"   "${AZDO_WEBHOOK_SECRET:-}"
add_literal "jira-webhook-secret"   "${JIRA_WEBHOOK_SECRET:-}"

# p0503b: the token authority. Empty authority = nothing authenticates, which is
# what the deployment does without these keys.
add_literal "auth-authority" "${CODEABLY_AUTH_AUTHORITY:-${AGENTSMITH_AUTH_AUTHORITY:-}}"
add_literal "auth-audience"  "${CODEABLY_AUTH_AUDIENCE:-${AGENTSMITH_AUTH_AUDIENCE:-}}"
add_literal "auth-enforce"   "${CODEABLY_AUTH_ENFORCE:-${AGENTSMITH_AUTH_ENFORCE:-}}"

# p0503d: the claim names, and the grant that makes lockout impossible. An empty
# grant is the normal steady state — it is set while a mapping is being worked out.
add_literal "auth-role-claim"  "${CODEABLY_AUTH_ROLE_CLAIM:-${AGENTSMITH_AUTH_ROLE_CLAIM:-}}"
add_literal "auth-group-claim" "${CODEABLY_AUTH_GROUP_CLAIM:-${AGENTSMITH_AUTH_GROUP_CLAIM:-}}"
add_literal "auth-name-claim"  "${CODEABLY_AUTH_NAME_CLAIM:-${AGENTSMITH_AUTH_NAME_CLAIM:-}}"
add_literal "admin-grant"      "${CODEABLY_ADMIN_GRANT:-${AGENTSMITH_ADMIN_GRANT:-}}"

# Redis URL the server and its sandbox pods reach: the in-cluster Redis service name.
# Override via REDIS_URL in .env if your Redis runs elsewhere.
# 2026-10-25-c1bf: REDIS_PASSWORD is optional. When set, Redis requires it and the default
# URLs carry it; when empty, Redis runs without a password as before.
add_literal "redis-password" "${REDIS_PASSWORD:-}"
# 2026-10-25-c5a7c: sandbox-redis-url is used only with k8s/sandbox-isolation/, where sandbox
# pods run in agentsmith-sandboxes and need the service's full name. Harmless without it.
SANDBOX_REDIS_HOST="redis.agentsmith.svc.cluster.local:6379"
if [ -n "${REDIS_PASSWORD:-}" ]; then
  add_literal "redis-url" "${REDIS_URL:-redis:6379,password=${REDIS_PASSWORD}}"
  add_literal "sandbox-redis-url" "${SANDBOX_REDIS_URL:-${SANDBOX_REDIS_HOST},password=${REDIS_PASSWORD}}"
else
  add_literal "redis-url" "${REDIS_URL:-redis:6379}"
  add_literal "sandbox-redis-url" "${SANDBOX_REDIS_URL:-${SANDBOX_REDIS_HOST}}"
fi

echo "🔐  Applying secret '$SECRET_NAME' in namespace '$NAMESPACE' ..."

kubectl create secret generic "$SECRET_NAME" \
  --namespace="$NAMESPACE" \
  "${LITERAL_ARGS[@]}" \
  --dry-run=client -o yaml \
  | kubectl apply -f -

echo ""
echo "✅  Secret '$SECRET_NAME' applied successfully."
echo ""
echo "Keys written:"
kubectl get secret "$SECRET_NAME" -n "$NAMESPACE" \
  -o jsonpath='{.data}' \
  | python3 -c "
import sys, json
data = json.load(sys.stdin)
sensitive = {'anthropic-api-key','openai-api-key','gemini-api-key','github-token',
             'copilot-github-token',
             'azure-devops-token','gitlab-token','jira-token','slack-bot-token',
             'slack-signing-secret','github-webhook-secret','gitlab-webhook-token',
             'azdo-webhook-secret','jira-webhook-secret'}
for k in sorted(data.keys()):
    val = '***' if k in sensitive else '(set)' if data[k] else '(empty)'
    print(f'  {k:<28} {val}')
"
