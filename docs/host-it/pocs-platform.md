# Set up the PoC platform

This page walks a platform team through setting up PoC hosting once, from an empty cluster namespace to the first PoC answering at its own address. What a PoC maker sees is on [PoCs](../how-it-works/pocs.md). Every key of a target is described in [Settings: PoCs](../configure-it/settings.md#pocs); this page tells you which ones matter, in what order, and what breaks when one is missing.

To try the whole chain, use the sample in the repository, [`samples/poc-weather`](https://github.com/codeably-ai/codeably/tree/main/samples/poc-weather): a small FastAPI weather app with one port, a non-root user and one plain variable.

## The chain

A maker uploads a ZIP. From there, each PoC revision goes through the same stages, and the PoC's page shows each one with its state:

```mermaid
flowchart LR
  A[Upload ZIP] --> B[Checks]
  B --> C[Code scan]
  C --> D[Source commit]
  D --> E[Build]
  E --> F[Image scan]
  F --> G[Push]
  G --> H[Seal secrets]
  H --> I[Deployment commit]
  I --> J[Argo CD rollout]
  J --> K[Live]
```

1. **Checks.** The archive is checked in the browser and again on the server: safe paths, plain files, size limits, no secrets or compose files, and a `Dockerfile` at the top level with one TCP `EXPOSE`.
2. **Code scan.** Secret patterns and dependency vulnerabilities (OSV-Scanner). A blocked upload is never committed.
3. **Source commit.** The folder `<root>/<key>/` is committed to the PoC's own branch in the source repo, `poc/<target>/<key>`, cut from the default branch and never merged. Neither names a person. Older PoCs keep `<root>/<project>/<key>/` on `poc/<target>/<project>/<key>`, so nothing that is already running moves.
4. **Build.** The source repo's host pipeline builds the image on that branch, at that commit, without any registry credential.
5. **Image scan.** Trivy scans the built image in the same pipeline. A vulnerability with a CVSS score of 9.0 or more blocks; so does a critical one with no fixed version while `pocs.scan.unfixed_critical_block` is on (the default).
6. **Push.** The push job signs in to the registry, pushes the image and reports its digest, which codeably records.
7. **Seal secrets.** Secret variables are sealed to the cluster's Sealed Secrets certificate, so no plaintext ever reaches git.
8. **Deployment commit.** codeably fills the app template and commits one file per PoC, `<key>.yaml`, to the GitOps repo.
9. **Argo CD rollout.** Your app-of-apps applies the file; codeably reads Argo CD until the PoC is Synced and Healthy.
10. **Live.** The PoC answers at its address.

Who sees what: nobody can upload until an admin grants them the `poc` role, through an Entra app role, a directory group or a person grant (see [Letting PoC makers in](../how-it-works/pocs.md#letting-poc-makers-in)). Each maker gets their own `poc-<person>` project at their first import and sees only the PoCs they own or co-make; an owner adds co-makers on the PoC's page (see [Working on a PoC together](../how-it-works/pocs.md#working-on-a-poc-together)). Admins see and act on every PoC and can hand one to a new owner.

## Two repos per target

A target names two repositories. They can be on different hosts.

| Repo | What it holds | Who writes it |
|---|---|---|
| **Source repo** | One branch per PoC (`poc/<target>/<key>`, the code under `<root>/<key>/`; older PoCs keep `poc/<target>/<project>/<key>` and `<root>/<project>/<key>/`) and the build pipeline file on the default branch | codeably commits the PoC branches; Install writes the pipeline file and, on Azure DevOps, creates the pipeline |
| **GitOps repo** | The app template folder (`poc-template/app/` by default) and one `<key>.yaml` per PoC at the deploy root | codeably only, over git (a sparse clone and a push); your Argo CD reads it |

Leave the GitOps repo empty and the source repo serves as both. A separate GitOps repo is simpler to reason about, because then the deploy root holds nothing but PoC files.

A PoC has three names:

- **Title.** Free text, what people call it ("Weather"). Two PoCs may share one, and it can be changed.
- **Address.** The subdomain it answers at, a DNS label unique on the target. It fills `{app}` in the target's host pattern (`{app}.poc.example.com`), and it can be changed; the PoC is then deployed again with the new host.
- **Technical key.** Fixed when the PoC is created: `<id>-<slug of the title>`, for example `42-weather`. It names the branch, the namespace `poc-<key>`, the Argo CD Application `poc-<key>`, the GitOps file `<key>.yaml` and the image.

## Credentials and least privilege

codeably holds as little as it can. The cluster pulls images by itself (for example an AKS kubelet identity with AcrPull on the registry), so there is no pull credential anywhere. Give each credential only what the table names.

| Credential | Where it lives | What it needs |
|---|---|---|
| Source repo token | The source repo's connection | Create, push and delete `poc/*` branches, and write the pipeline file to the default branch. **Azure DevOps:** Code read & write, Build read & execute, and **Edit build pipeline** on the project, because Install creates the pipeline `poc-build-<target>` and writes its secret variables. **GitHub:** contents write, `actions: write` and the `workflow` scope. **GitLab:** `api`, with a role allowed to set pipeline variables. |
| GitOps read token | The GitOps repo's connection | Read only: GitLab `read_repository` (or the equivalent read scope). It clones the template and the PoC files. |
| GitOps push token | The target's `gitops_push_secret`, a secrets-catalog entry | GitLab `write_repository` on that one project, with a role that may push to the protected default branch: Maintainer, or an entry in the branch's "Allowed to push and merge". Install checks it with a dry-run push before writing anything. Leave it empty and the connection's token pushes too. |
| Registry push user and password | The target's registry block; the password is a secrets-catalog entry | Push to the PoC repository path only: on ACR, a repository-scoped token with push on `<repository>/*`. On Azure DevOps, Install writes both into the pipeline as the secret variables `POC_REGISTRY_USER` and `POC_REGISTRY_PASSWORD`, and only the push step maps them; run Install again after you rotate the password. On GitHub and GitLab you store them yourself (an environment `poc-push`, or protected variables). |
| Argo CD read token | An installation secret named in `argo.token_secret` | A role on the AppProject the PoC Applications live in, with the single policy `applications, get, <project>/*`. codeably never syncs, rolls back or deletes through Argo CD. Mint it with `--expires-in`, so the settings warn before it runs out. |
| Sealed Secrets certificate | The target's secrets block, as a plain field | Nothing: it is the controller's public certificate (`kubeseal --fetch-cert`). Check its fingerprint if you fetch it over http. |

Install, the commits and the builds all run under the machine identity in `pocs.machine`, not under the person who clicked.

## Build agents

The image is built, scanned and pushed by the source repo's own pipeline. On Azure DevOps and GitHub it runs on the host's own `ubuntu-latest` agents unless the target names an agent pool (on GitHub, a runner label); GitLab keeps its shared runners.

### Why you usually need a self-hosted pool

A registry behind a firewall refuses Microsoft-hosted agents, because their IP addresses are not on its allow list and change all the time. The push job then fails like this:

```text
Error response from daemon: Get "https://registry.example.azurecr.io/v2/": denied:
client with IP '203.0.113.10' is not allowed access.
Refer https://aka.ms/acr/firewall to grant access.
```

The build and the scan go through; only the push stops. The fix is an agent that runs inside your network, in a pool such as `poc-build-pool`, and the target's agent pool (`agent_pool`) naming it. Run Install again after you change it, because the pool is written into the pipeline file.

### What an agent needs

Every job calls `docker` (`docker build --pull`, Trivy as a container, `docker push`), so the agent needs a Docker daemon. On Kubernetes that is a Docker-in-Docker sidecar, which runs privileged, or a node's Docker socket.

It also needs network access to:

- the registry, for the push;
- the registries the makers' base images come from (Docker Hub for `python:3.12-slim`, for instance), and the Trivy image (`aquasec/trivy` on Docker Hub, unless you mirror it in `pocs.scan.trivy_image`);
- Trivy's vulnerability database on `mirror.gcr.io` and `ghcr.io` (the `aquasec/trivy-db` and `aquasecurity/trivy-db` artifacts);
- the Git host, to fetch the commit, and the pipeline service itself.

### Keep PoC builds away from production builds

A PoC build runs code nobody reviewed. Every `RUN` line in a maker's Dockerfile executes during `docker build`, and on a self-hosted agent it executes inside a privileged Docker-in-Docker pod on your nodes. The archive checks refuse the obvious escapes (`RUN --security=insecure`, `--network=host`, ssh and secret mounts), but they cannot make arbitrary build code safe.

So keep them apart:

- Use a dedicated agent pool for PoCs, not the pool that builds your production software. A malicious build on a shared agent could read a cache, a workspace or a token another pipeline left behind.
- Register its agents with their own PAT, scoped to that one pool (Agent Pools: read & manage).
- Ideally run them on their own nodes: taint a node pool (`dedicated=poc-build:NoSchedule`) and give only the PoC agents the matching toleration and node selector.
- Make the agents ephemeral (one job, then a fresh pod) if your agent setup allows it, so nothing carries from one PoC build to the next.
- Restrict the pool's egress to the hosts listed above.

## The app template

Each PoC is deployed from one app template in the GitOps repo, at `<template_path>/app/`. Install writes a plain-manifest starter there (Namespace, Deployment, Service and a Gateway API HTTPRoute) while the folder is empty. From then on the template is yours. The common choice on a cluster that already runs Argo CD is to replace the starter with one Argo CD Application over your shared Helm chart.

### Placeholders

Placeholders are plain text replacement, done before the YAML is read:

| Placeholder | Becomes |
|---|---|
| `{app}` | the PoC's technical key, `<id>-<slug>`: it may start with a digit, so use it for labels, file names and images, not for names that must start with a letter |
| `{namespace}` | `poc-<key>`: starts with a letter, so take a Service name, a Helm release name or a chart's `name` value from it |
| `{host}` | the target's host pattern, with the PoC's address for `{app}` |
| `{port}` | the port the Dockerfile exposes |
| `{image}` | the image by digest, `<login server>/<repository>/<key>:<commit>@sha256:…` |
| `{replicas}` | 1, or 0 for a stopped PoC |
| `{variables_checksum}` | a checksum of the PoC's variables; put it in a pod annotation so a variable change restarts the pods |
| `{variables}` | the plain variables as a YAML map; when there are none, a line `<key>: {variables}` is left out, anywhere else it is `{}` |
| `{sealed_variables}` | the secret variables as a map of sealed ciphertexts; when there are none, a line `<key>: {sealed_variables}` is left out, anywhere else it is `{}` |

Quote the string placeholders (`"{app}"`) and leave `{replicas}` and `{port}` unquoted where the field takes an integer. `{variables}` and `{sealed_variables}` only stand as a whole value. A line that holds only `<key>: {variables}` (or `{sealed_variables}`, quoted or with a trailing comment) disappears for a PoC that has none, so a chart whose values schema rejects an empty map (`minProperties: 1`) still deploys; as a list item or inside a `{ }` map the placeholder stays `{}`. When the dropped line was the only key of its parent, the parent is left as `{}`, so give it another key. The full rules are in [The app template](../configure-it/settings.md#the-app-template).

### Secrets scope

The target's `secrets.scope` decides what a sealed value is bound to:

| Scope | Bound to | Pick it when |
|---|---|---|
| `strict` (default) | namespace `poc-<key>` and the secret name `poc-secrets` | The template lets codeably write `poc-secrets` and takes it with `envFrom` |
| `namespace-wide` | namespace `poc-<key>`, any secret name | Your chart creates its own SealedSecret from `{sealed_variables}` inside `{namespace}` |
| `cluster-wide` | nothing | Your chart annotates its SealedSecret `sealedsecrets.bitnami.com/cluster-wide: "true"` and you cannot change that |

`cluster-wide` is the weakest: anyone who may create a SealedSecret anywhere in the cluster can decrypt a value copied out of the GitOps repo. Use it only for a chart that insists on it.

### An example template

A template that hands everything to a shared Helm chart. Its values are your chart's, not codeably's; only the placeholders are filled. This one assumes a chart at `https://git.example.com/platform/helm-charts.git`, path `app-deployment`, that creates a ConfigMap and a SealedSecret from inline values and annotates the SealedSecret cluster-wide, so the target's `secrets.scope` is `cluster-wide`:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: Application
metadata:
  name: poc-{app}
  namespace: argocd
  finalizers:
    - resources-finalizer.argocd.argoproj.io
spec:
  project: pocs
  source:
    repoURL: https://git.example.com/platform/helm-charts.git
    path: app-deployment
    targetRevision: main
    helm:
      valuesObject:
        name: "{namespace}"
        image: "{image}"
        replicas: {replicas}
        port: {port}
        podAnnotations:
          agent-smith.io/variables-checksum: "{variables_checksum}"
        configMap: {variables}
        sealedSecret: {sealed_variables}
        route:
          hostname: "{host}"
          gateway: { name: shared-gateway, namespace: gateway }
  destination:
    server: https://kubernetes.default.svc
    namespace: "{namespace}"
  syncPolicy:
    automated: { prune: true, selfHeal: true }
    syncOptions: [CreateNamespace=true]
    retry:
      limit: 5
      backoff: { duration: 10s, factor: 2, maxDuration: 3m }
```

Name the Application `poc-{app}`: the rollout follow reads exactly that Application. Its AppProject (here `pocs`) has to allow the `poc-*` namespaces as destinations, the chart repository as a source, and the kinds the chart renders. The resources finalizer makes a delete prune what the Application deployed.

### The app-of-apps

codeably writes nothing to Argo CD. Your own Application has to pick up the PoC files from the deploy root. With the deploy root at the GitOps repo's root:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: Application
metadata:
  name: pocs
  namespace: argocd
spec:
  project: default
  source:
    repoURL: https://gitlab.example.com/platform/k8s-poc.git
    targetRevision: main
    path: .
    directory:
      recurse: false
      include: "*.yaml"
  destination:
    server: https://kubernetes.default.svc
    namespace: argocd
  syncPolicy:
    automated: { prune: true, selfHeal: true }
```

Keep it **non-recursive**. With `recurse: true` Argo CD also applies the template folder, for example `poc-template/app/poc.yaml` with its unfilled `{namespace}` and `{replicas}`. That file is no valid manifest, so the whole sync of this Application fails, no PoC's Application is ever created, and every rollout then ends in a 403 (see [Troubleshooting](#troubleshooting)). `include: "*.yaml"` keeps a `.gitlab-ci.yml` at the root out. Argo CD also needs a repository credential for the GitOps repo and one for each chart repository.

If the Application has to recurse, say because other folders below the deploy root hold manifests too, exclude the template folder instead:

```yaml
    directory:
      recurse: true
      exclude: "poc-template/**"
```

codeably cannot see this Application: the Argo CD read token may read only the PoC Applications, and nothing says which Application reads the deploy root. So whenever the template folder lies below the deploy root (always, when the deploy root is the repo root), **Check template** shows a `sync_scope` warning and Install ends with the same sentence. It is a reminder to check `recurse` or `exclude`, not a failure.

## Install, check, upload

1. **Fill the target** in Settings > **PoCs**: source repo, GitOps repo and push token, registry, host pattern, Sealed Secrets certificate, Argo CD URL, token and project, and the agent pool if you need one. Switch PoCs on.
2. **Install.** In the target's section, Install writes the pipeline file into the source repo's default branch, creates the pipeline on Azure DevOps (`poc-build-<target>`) with its push variables, and writes the starter template into an empty template folder. **Check build setup** then shows what it found: the pipeline file, the pipeline and its variables.
3. **Replace the starter** with your own template if you use a chart, and commit it to the GitOps repo.
4. **Check template.** It fills the template for an example PoC and shows the one file a deploy would write, and the same file for a PoC without variables, with a checklist: the image and host reach the output, the variables reach the container, the scope fits `{sealed_variables}`, an Application `poc-1-example` is there when Argo CD is set, and no Service, release or chart name starts with a digit (the example key `1-example` is shaped like a real one). It writes nothing.
5. **Grant makers** the `poc` role.
6. **Upload the sample.** Zip the contents of `samples/poc-weather` so the `Dockerfile` is at the top level, import it with a title and an address, and add `DEFAULT_CITY` as a plain variable. Follow the stages on the PoC's page. Once it is live, set `/healthz` as its readiness path.

## Troubleshooting

These are the failures seen when the chain was first set up against a real cluster, with what each one means.

**The build fails at once: `project '…' has no pipeline named 'poc-build-<target>'`.** Install has not run, or ran before the pipeline could be created. Run Install, then Check build setup; it says `run Install` for every part still missing. Then **Retry** the revision.

**The deployment commit fails: `remote: GitLab: You are not allowed to push into this branch`** (HTTP 403). The push token's role may not push to the GitOps repo's protected default branch. Give it Maintainer, or add it to the branch's allowed-to-push list. A `read_repository` token alone fails the same way: set `gitops_push_secret` to a `write_repository` token.

**The push job fails: `client with IP '…' is not allowed access`.** The registry's firewall refuses the build agent. See [Build agents](#build-agents): run the pipeline on a self-hosted pool inside the network, or allow the agents' egress addresses on the registry.

**The image scan blocks on CVE-2019-1010022 (glibc).** Debian ships this one without a fix, and upstream disputes that it is a vulnerability at all, but its CVSS score is 9.8. With `pocs.scan.unfixed_critical_block` on, a critical with no fixed version blocks. Two ways through:

- Someone holding `pocs.overrule` overrules the block on the revision's page, with a reason. That covers this revision of this PoC only: the build runs again with that CVE on Trivy's ignore list.
- Switch `pocs.scan.unfixed_critical_block` off for the installation. Trivy then ignores every unfixed vulnerability, for every PoC. It is the broader change, so prefer the overrule unless every Debian-based PoC hits it.

**The rollout fails: Argo CD answers 403 for `api/v1/applications/poc-<name>`.** Argo CD answers 403, not 404, for an Application that does not exist, so that it never tells a caller what exists. A 403 therefore has two causes:

- **The Application does not exist.** The deployment commit landed, but no Application `poc-<name>` was created. Open your app-of-apps Application in Argo CD's UI: a failed sync there (often because it recurses into the template folder, see [The app-of-apps](#the-app-of-apps)) or a deploy root it does not read leaves the PoC's Application uncreated. Also check that the template's Application is named `poc-{app}`.
- **The token may not read it.** The role lacks `applications, get` on the project, the Application lives in another AppProject than `argo.project` names, or the token expired; Test connection shows its expiry. For a token of a local account, the minimal policy in `argocd-rbac-cm` is (an AppProject role grants the same as `applications, get, <project>/*`):

```text
p, role:codeably-read, applications, get, <project>/*, allow
g, <account>, role:codeably-read
```

**Fixing a failed PoC.** On the PoC's page:

- **Retry** starts the failed revision again without a new upload, after you fixed the cause outside codeably (ran Install, changed a token, opened the firewall). Steps that already succeeded are reused, not repeated.
- **Upload new version** takes a fixed ZIP for the same PoC, keeping its title, address and variables.
- **Delete**, in the danger zone at the bottom of the page, removes the PoC's GitOps file (Argo CD then prunes it) and its source branch. You confirm it by typing the PoC's title.

## Why the build runs in your pipeline

codeably could build the images itself, and for the operator that would be simpler: no pipeline to install, no agent pool, no push credential in a pipeline. It would also mean codeably runs privileged or rootless-BuildKit build pods in its own namespace and holds build infrastructure: a builder image, its cache, its network access and its credentials.

The host pipeline keeps the builds on infrastructure the platform team already runs, audits and can isolate, under the policies it already has for build agents. codeably stays an orchestrator: it commits, starts the pipeline, reads the digest, and never sees a registry credential at run time on GitHub or GitLab. For now the build stays in the host pipeline. An in-house rootless BuildKit build may come later, as a spec of its own.

## Next

- [PoCs](../how-it-works/pocs.md): what a maker sees and does.
- [Settings: PoCs](../configure-it/settings.md#pocs): every key of a target.
- [PoC targets on Argo CD](../configure-it/settings.md#poc-targets-on-argo-cd): the AppProject, the role token and the follow in detail.
