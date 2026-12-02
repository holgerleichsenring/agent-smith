# PoCs

A PoC is a small app a person uploads as a ZIP to have it hosted for a while. codeably checks the archive, scans the code, commits it to the PoC's own branch of a source repository, has that repository's host pipeline build and scan the image there, and rolls it out to a Kubernetes cluster through GitOps and Argo CD. The PoC then answers at its own address, behind your auth proxy when the target sets one, until it expires.

Use it for a demo or a prototype that someone built outside a project and wants to show. A PoC is not a product: it has no tickets, no specs and no review, and its deployment is deleted when its lifetime ends.

## Before anyone can upload

PoCs are off by default. While they are off there is no **PoCs** item in the sidebar and every PoC route answers `404`. An admin switches them on in Settings > **PoCs** and sets up one target: the source repository, the GitOps repository (the source repository unless you name another), the container registry, the build pipeline and Sealed Secrets, optionally the Gateway the starter template routes through and the Argo CD a run follows the rollout on. Routing, auth, network policy, quota and resources live in the Kubernetes template, which **Check template** shows filled for an example PoC. Every field is described in [Settings: PoCs](../configure-it/settings.md#pocs), the files a PoC is rendered from in [The app template](../configure-it/settings.md#the-app-template), and what Argo CD needs in [PoC targets on Argo CD](../configure-it/settings.md#poc-targets-on-argo-cd). **Install** in the target's section writes the build pipeline into the source repository and the app template into the GitOps repository; your cluster's own Argo CD app-of-apps deploys each PoC's file. The whole setup, step by step, is in [Set up the PoC platform](../host-it/pocs-platform.md).

From the environment, a target needs a Git host (GitHub, Azure DevOps or GitLab) whose pipeline builds and pushes, a container registry the cluster can pull from by itself, a Kubernetes cluster with the Sealed Secrets controller and Argo CD; with the starter template also a Gateway API implementation whose Gateway admits routes from `poc-*` namespaces. codeably never builds images itself and holds no pull credential: the pipeline's push job signs in, the cluster pulls. On Azure DevOps codeably holds the push credential only to write it into the pipeline at Install.

The target install, the source and GitOps commits and the builds run under the machine identity in `pocs.machine` (the same block as a project's `machine:`), not under the person who clicked.

## Who can do what

| Permission | Lets you |
|---|---|
| `pocs.read` | open the PoCs area |
| `pocs.write` | import PoCs and act on the ones you own or work on |
| `pocs.overrule` | lift a scan block, with a reason |
| `pocs.admin` | act on every PoC, extend past the owner's limit, install a target |

The built-in `poc` role holds `pocs.read` and `pocs.write`, so a person who only hosts PoCs gets that role. Operators hold `pocs.read`; admins hold all four. Each person's PoCs run in their own `poc-<person>` project, created at their first import. Which PoCs you see is decided on each PoC: the ones you own or work on as a co-maker. Someone who reads runs across the installation (the `reader` role) sees every PoC and acts on none; `pocs.admin` sees and acts on every one. See [Access control](../reference/security/access-control.md).

## Letting PoC makers in

Signing in grants nothing. A person who signs in before an admin gave them a role sees one screen: they are signed in and have no access yet, with the name they signed in as and a link to what their sign-in sent. Grant the `poc` role ahead of time, one of three ways, and sign-in must be enforced (`auth.enforce: true`), because without enforcement nothing is checked:

1. **An app role (preferred on Entra ID).** On the app registration the dashboard signs in with, add an app role whose value is `poc`. In the matching Enterprise Application, under **Users and groups**, assign the people or groups who may make PoCs to that role. Entra sends it in the `roles` claim, which is the default `role_claim`, so nothing else is configured here. New people are added in Entra, not here.
2. **A group.** Map the directory group's value onto `poc` on the Access page's **Groups** pane (`role_mapping.group_roles`). On Entra ID the value is the group's object id. A token carries at most about 200 groups; past that Entra leaves the groups out and the identity page reports it (see [A directory that hides its groups](../reference/security/access-control.md#a-directory-that-hides-its-groups)), so prefer the app role for large tenants.
3. **A person grant.** On the Access page's **People** pane, add the person by the value of the name claim before they ever sign in and grant `poc`.

After their first import each person also holds their own `poc-<person>` project. They see only the PoCs they own or were added to, never another person's other PoCs.

## Upload a PoC

On **PoCs**, choose **Import ZIP**. Drop one ZIP with a `Dockerfile` at the top level and pick the target. The page checks the archive at once and lists what it checked:

- **Safe paths**: nothing points outside the folder.
- **Plain files only**: no links, devices or encrypted entries.
- **Within the size limits**: the ZIP, its unpacked size, the file count and the compression ratio (the `pocs.archive` keys).
- **No secrets or compose files**: no `.env`, keys or `docker-compose` files.
- **Dockerfile at the top level**: a `FROM`, a numeric final `USER` if one is set, and exactly one TCP `EXPOSE` in the final stage. A `# syntax=` directive, `RUN --security=insecure`, `RUN --network=host`, `RUN --mount=type=ssh|secret` and `ADD` from a URL or a Git remote are refused, each naming its line.

Then say which app this is: **Update** one of your PoCs, or **New app** with a title (free text, what people call it) and an address (lowercase letters, digits and dashes; it becomes the PoC's host, and the form says at once whether it is free). The PoC also gets a fixed technical name, its id and its title, which names its branch, namespace, file and image; the title and the address can be changed later on its page. When an update differs a lot from the last checked version, or its port or entrypoint changes, the page asks whether it is really the same app before it goes on. **Start import** starts a run.

You can add variables on the import page and later on the PoC. A secret variable is stored encrypted and never shown again; a plain variable is committed in plain text, so never put a secret there. Both reach the container as environment variables.

## What the run does

The run is a `poc-deploy` run in your `poc-` project. Its steps:

1. **Validate**: the archive is checked again on the server.
2. **Code scan**: secret patterns and dependency vulnerabilities (OSV-Scanner). A blocked upload is never committed.
3. **Source commit**: the folder `<root>/<key>/` is committed to the PoC's branch `poc/<target>/<key>` of the source repository, cut from its default branch and never merged. Neither names a person, so whoever works on the PoC commits to the same place. A PoC created before this layout keeps its `<root>/<project>/<key>/` folder on `poc/<target>/<project>/<key>`.
4. **Pipeline build**: the host pipeline builds the image, scans it with Trivy and pushes it. codeably records the digest the push job reports.
5. **Seal variables**: secret variables are sealed to the cluster's Sealed Secrets certificate, in the target's seal scope (strict by default). The template decides how they reach the container: as the ConfigMap `poc-config` and the SealedSecret `poc-secrets` codeably writes into the PoC's file, or as maps the template places with `{variables}` and `{sealed_variables}` for a chart that creates its own objects. A line holding only `<key>: {variables}` or `<key>: {sealed_variables}` disappears when the PoC has none, so charts that reject empty maps work.
6. **GitOps commit**: the app template is filled into the PoC's one file, `<deploy_root>/<poc>.yaml`, and committed to the GitOps repository by codeably; your Argo CD app-of-apps deploys it, and the build pipeline never touches it. That app-of-apps must not recurse into the template folder, or its sync fails on the unfilled template and the PoC's Application is never created; **Check template** warns when the template lies below the deploy root ([The app-of-apps](../host-it/pocs-platform.md#the-app-of-apps)).
7. **Rollout**: Argo CD is read until the PoC is healthy, or until the rollout deadline fails the run. A 403 from Argo CD means the token may not read the PoC's Application, or that the Application does not exist: Argo CD answers 403 for a missing one too ([Troubleshooting](../host-it/pocs-platform.md#troubleshooting)). Without Argo CD, or when it refuses, the run checks the PoC's address instead, and only an answer that confirms the app makes it Live: a 2xx or 3xx, or a 401/403 on `/` from an auth proxy or the app; on its readiness path only a 2xx or 3xx. A 404 means nothing is routed there yet, so the PoC reads 'Deployed, not followed' and Live 'not confirmed', not failed.

## What you see

**PoCs** lists your PoCs as cards with their state (Importing, Refused, Blocked, Ready, Failed, Stopped, Deleted), their address (a link once the PoC is ready), the last run and, near the end of their lifetime, an "expires in N days" badge. A filter narrows the list by state.

A blocked revision's page lists each block (a secret, a vulnerability or a note) with how to fix it. A secret block can never be lifted. A vulnerability block can be lifted by someone holding `pocs.overrule`, who gives a reason; otherwise import a fixed ZIP. The revision page also shows the ten stages of the revision as the run has them, from upload to live, and the image digest once it is built; someone who works on more than PoCs also sees the run and the build pipeline's link.

A rollout's page shows one line per reading of Argo CD (sync, health, image, replicas) and, once healthy, the address the PoC runs at.

The PoC's detail page tells its story: every revision with its ten stages (upload, code scan, source commit, build, image scan, push, seal, deployment commit, rollout, live), each with its state, its time and one sentence, the newest and the running revision open, older ones a click away. While a run of the PoC is under way the page updates itself every few seconds. Beside the story it shows its desired state (replicas, revision, image digest, readiness probe), its variables, its history and its lifetime. Its actions are **Stop**, **Start**, **Roll back** to an earlier healthy revision, **Apply** (for example a new readiness path) and **Delete**, which you confirm by typing its title. Each is a run that commits the PoC's desired state to the GitOps repository; Argo CD carries it out. The PoC's owner, its co-makers and anyone holding `pocs.admin` act on it; **Delete** is the owner's or an admin's.

## Working on a PoC together

A PoC has one owner, the person who uploaded it, and can have co-makers. The **People** panel on its page lists them. The owner, or someone holding `pocs.admin`, adds a co-maker with **Add someone** and removes one with **Remove**. The list offers people who may make PoCs (the `poc` role, or any role holding `pocs.write`) and have signed in at least once; someone who has never signed in isn't offered yet.

A co-maker does what the owner does: uploads a new version, retries, changes variables, the readiness probe, the title, the address and the picture, stops, starts, applies and extends. Two things stay with the owner and `pocs.admin`: deleting the PoC and changing who works on it. The PoC shows up on the co-maker's list marked **Shared with you**. A removed co-maker loses access at their next request.

Someone holding `pocs.admin` can hand the PoC to someone else with **Change owner**. The former owner stays on as a co-maker until someone removes them. The per-person limit counts the PoCs a person owns; handing a PoC over is not checked against it. The PoC keeps its folder and branch and moves into the new owner's `poc-<person>` project (created the way a first import creates it, when they have none yet), so its next runs run there and a former owner reads them only while still a co-maker. Earlier runs stay in the project they ran in and stay on the PoC's page; a former owner can still read those through their own project. An owner change waits until a run of the PoC under way has ended.

The history on the PoC's page records every change of who works on it: who was added or removed, whose PoC it became, and who did it.

## Lifetime

A PoC expires its target's lifetime (90 days by default) after it was created. From the first reminder day (14 days before), its page shows a banner; there is no mail. The owner or a co-maker can **Extend** it twice by default, `pocs.admin` beyond that. When a PoC expires, its deployment is deleted, whether anyone saw the banner or not. The PoC stays, not deployed, with its revisions, variables, name and address: extend it, then deploy a revision again, or remove it for good with Delete PoC. Nothing deletes a whole PoC automatically. The exact keys are under `pocs.lifetime` in [Settings: PoCs](../configure-it/settings.md#pocs).

## Next

- [Set up the PoC platform](../host-it/pocs-platform.md): the walkthrough for the platform team, with a sample PoC.
- [Settings: PoCs](../configure-it/settings.md#pocs): every key of a target.
- [Deployment templates](../configure-it/deployment-templates.md): delivering a project's own contexts, and the Deployments page.
- [Access control](../reference/security/access-control.md): the `poc` role and the `pocs.*` permissions.
