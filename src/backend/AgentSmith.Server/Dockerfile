# Stage 1: Build
# 2026-10-26-9849: the SDK stage runs on the runner's own platform. The output is portable IL
# (both native RIDs bundled), so it serves every target; under QEMU the arm64 compile took 16 min.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files for restore (layer caching)
COPY src/backend/AgentSmith.Domain/AgentSmith.Domain.csproj                   src/backend/AgentSmith.Domain/
COPY src/backend/AgentSmith.Contracts/AgentSmith.Contracts.csproj             src/backend/AgentSmith.Contracts/
COPY src/backend/AgentSmith.Application/AgentSmith.Application.csproj         src/backend/AgentSmith.Application/
COPY src/backend/AgentSmith.Infrastructure.Core/AgentSmith.Infrastructure.Core.csproj src/backend/AgentSmith.Infrastructure.Core/
COPY src/backend/AgentSmith.Infrastructure/AgentSmith.Infrastructure.csproj   src/backend/AgentSmith.Infrastructure/
COPY src/backend/AgentSmith.Infrastructure.Persistence/AgentSmith.Infrastructure.Persistence.csproj src/backend/AgentSmith.Infrastructure.Persistence/
COPY src/backend/AgentSmith.Infrastructure.Persistence.SqlServer/AgentSmith.Infrastructure.Persistence.SqlServer.csproj src/backend/AgentSmith.Infrastructure.Persistence.SqlServer/
COPY src/backend/AgentSmith.Infrastructure.Persistence.Postgresql/AgentSmith.Infrastructure.Persistence.Postgresql.csproj src/backend/AgentSmith.Infrastructure.Persistence.Postgresql/
COPY src/backend/AgentSmith.Infrastructure.Migration/AgentSmith.Infrastructure.Migration.csproj src/backend/AgentSmith.Infrastructure.Migration/
COPY src/backend/AgentSmith.Server/AgentSmith.Server.csproj                   src/backend/AgentSmith.Server/
COPY src/backend/AgentSmith.Sandbox.Wire/AgentSmith.Sandbox.Wire.csproj       src/backend/AgentSmith.Sandbox.Wire/
# p0325: build-only dependency of Infrastructure.Core — validates the embedded
# skills tarball (master description lengths) during publish.
COPY src/backend/AgentSmith.SkillsPackaging/AgentSmith.SkillsPackaging.csproj    src/backend/AgentSmith.SkillsPackaging/

# 2026-10-06-8565b: the structure engine's native keep-list, imported by the project file.
COPY src/backend/build/ src/backend/build/

RUN dotnet restore src/backend/AgentSmith.Server/AgentSmith.Server.csproj

# Schemas embedded into AgentSmith.Application via Link (p0128a, p0315b).
# 2026-08-25-2103: the root schemas are copied as a SET, not as named files. c9c7 embedded
# context.schema.json and this list did not hear about it, so every image failed at publish
# with CS1566 while the checkout built green. ImageBuildCopiesEmbedsTests holds the pair.
COPY .codeably/schemas/ .codeably/schemas/
COPY .codeably/*.schema.json .codeably/

# Copy all source and publish
COPY src/ src/
# 2026-10-06-8565b: tree-sitter natives for the image's two Linux RIDs only.
RUN dotnet publish src/backend/AgentSmith.Server -c Release -o /app/publish --no-restore \
    "-p:StructureNativeRids=linux-x64 linux-arm64"

# ---

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Install curl for the health check. apt-get upgrade pulls current OS security
# patches at build time (defense-in-depth). Note: this image ships no libssh2
# (only curl; Ubuntu's libcurl is built without it), so it carries no exposure
# to CVE-2026-55200 (libssh2 RCE) regardless.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*

# Non-root user at UID/GID 1000 (matches k8s runAsUser: 1000) with a real home
# dir — DefaultPaths.ComputeCacheRoot falls back to $HOME/.cache/agentsmith when
# XDG_CACHE_HOME is unset, and AnalyzeProjectHandler.PersistCacheAsync writes the
# project-map cache there ($HOME is resolved from /etc/passwd by the runtime).
# .NET 10 base images pre-seed a user at UID 1000 (e.g. `ubuntu`, which carries
# sudo/adm group membership); remove it first so we run as a clean, dedicated
# user with no extra group memberships.
RUN if getent passwd 1000 >/dev/null; then userdel -r "$(getent passwd 1000 | cut -d: -f1)" 2>/dev/null || true; fi && \
    if getent group 1000 >/dev/null; then groupdel "$(getent group 1000 | cut -d: -f1)" 2>/dev/null || true; fi && \
    groupadd --gid 1000 dispatcher && \
    useradd --uid 1000 --gid 1000 --create-home dispatcher

COPY --from=build /app/publish .
# Release version (release-please's source of truth). Read by
# DispatcherBanner at startup so the running binary's version is
# visible in the log — operators no longer have to guess whether a
# pulled image actually carries the fix they expected.
COPY version.txt /app/version.txt

# 2026-08-25-8c97: which build this image was made from. The release version above moves
# only on a release commit while this image publishes on every push to the trunk, so the
# revision is the only value that actually tells two builds apart. Unset when the image is
# built by hand, and an image that does not know its build claims no identity at all.
ARG AGENTSMITH_BUILD_REVISION
ARG AGENTSMITH_RELEASE_VERSION
ENV AGENTSMITH_BUILD_REVISION=$AGENTSMITH_BUILD_REVISION
ENV AGENTSMITH_RELEASE_VERSION=$AGENTSMITH_RELEASE_VERSION

# Config is NOT baked into the image (p0107a). Mount codeably.yml at
# /app/config/codeably.yml (agentsmith.yml there is still read) via a K8s ConfigMap volume or a Docker bind-mount.
# If the file is missing, Server fails fast at startup with a clear error.
# 2026-11-22-747db: /var/lib/agentsmith too — this image also runs `database migrate`, and a fresh named
# volume mounted there takes the directory's owner.
RUN mkdir -p /app/config /tmp/agentsmith /var/lib/agentsmith && \
    chown -R dispatcher:dispatcher /app/config /tmp/agentsmith /var/lib/agentsmith /home/dispatcher

# 2026-09-07-d5f2: the GitHub Copilot CLI runtime, OPT-IN.
# The SDK's build targets would fetch a ~175 MB bundle before every build; the repository
# disables that (CopilotSkipCliDownload) and the binary is resolved at run time instead. Baking
# it into every image would move the same weight from the build to the pull, so it is off unless
# asked for: build with --build-arg COPILOT_CLI_VERSION=1.0.85 to include it. The version must be
# the one GitHub.Copilot.SDK expects (see build/GitHub.Copilot.SDK.props in the package).
# 2026-09-25-6b2e: the archive is the npm package @github/copilot under a package/ prefix, whose
# `copilot` bin entry is a LOADER SCRIPT — there is no file of that name in it, so the previous
# `find -name copilot` aborted every build that asked for the runtime. What the SDK spawns over
# stdio is copilot-runtime, and it needs its siblings (runtime.node) beside it, so the whole
# prebuilds directory for this architecture moves to ONE stable path — stable because the image
# builds for two architectures while COPILOT_CLI_PATH below is a single literal.
ARG COPILOT_CLI_VERSION=
RUN set -eu; \
    if [ -n "${COPILOT_CLI_VERSION}" ]; then \
      arch="$(uname -m)"; \
      case "$arch" in x86_64) plat=linux-x64 ;; aarch64|arm64) plat=linux-arm64 ;; \
        *) echo "unsupported architecture for the Copilot CLI: $arch" >&2; exit 1 ;; esac; \
      url="https://github.com/github/copilot-cli/releases/download/v${COPILOT_CLI_VERSION}/github-copilot-${COPILOT_CLI_VERSION}-${plat}.tgz"; \
      mkdir -p /opt/copilot; \
      curl -fsSL "$url" -o /tmp/copilot.tgz; \
      tar -xzf /tmp/copilot.tgz -C /opt/copilot; \
      rm /tmp/copilot.tgz; \
      src="/opt/copilot/package/prebuilds/${plat}"; \
      [ -x "$src/copilot-runtime" ] || { \
        echo "the Copilot CLI archive carried no ${plat}/copilot-runtime" >&2; exit 1; }; \
      mv "$src" /opt/copilot/runtime; \
      chmod +x /opt/copilot/runtime/copilot-runtime; \
    fi
# Deterministic whether or not the layer above ran: an image built without the build-arg simply
# has no binary there, and the runtime refuses by name instead of failing obscurely.
ENV COPILOT_CLI_PATH=/opt/copilot/runtime/copilot-runtime

USER dispatcher

EXPOSE 8081

ENV ASPNETCORE_URLS=http://+:8081
ENV ASPNETCORE_ENVIRONMENT=Production

# 2026-11-22-747db: liveness — answers once the port is bound and touches nothing.
HEALTHCHECK --interval=10s --timeout=3s --start-period=15s --retries=3 \
  CMD curl -f http://localhost:8081/health/live || exit 1

ENTRYPOINT ["dotnet", "AgentSmith.Server.dll"]
