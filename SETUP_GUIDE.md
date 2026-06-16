# 🚀 Setup Guide — from zero to a live, gated CI/CD pipeline (with OIDC)

This guide takes you from the project on your laptop to a **live Azure site** that redeploys automatically when you push code — protected by a **build/test gate**, a **manual approval gate**, and **passwordless OIDC authentication** (no stored Azure password anywhere).

Work top to bottom. First-time total: ~45–60 minutes. You only do Steps 2–7 once; after that you just code and push.

---

## What you'll have at the end

```
You push code to main
      │
      ▼
┌─────────────────────┐
│  JOB 1: build       │  checkout → setup .NET → restore → build → TEST → publish
│  (always runs)      │
└─────────┬───────────┘
          │  tests pass?  ── no ──► pipeline stops, nothing deploys ✗   (GATE 1)
          │  yes
          ▼
┌─────────────────────┐
│  JOB 2: deploy      │  ⏸ waits for YOUR approval click               (GATE 2)
│  (push only)        │  → OIDC login (no password) → deploy to Azure 🚀
└─────────┬───────────┘
          ▼
   Live on Azure
```

- **GATE 1** = `needs: build` — automatic; tests must pass.
- **GATE 2** = `environment: production` — human; you must approve.
- **OIDC** = the deploy logs into Azure with a short-lived token, not a stored secret.

---

## Part 0 — Prerequisites

Install / have ready:

1. **.NET 8 SDK** — https://dotnet.microsoft.com/download/dotnet/8.0 → verify: `dotnet --version` prints `8.x.x`
2. **Git** — https://git-scm.com/downloads
3. **Azure CLI** — https://learn.microsoft.com/cli/azure/install-azure-cli → verify: `az version`
   (The OIDC setup is dramatically easier via CLI. This guide leads with CLI and gives a Portal alternative.)
4. A **GitHub account** and an **Azure account** (you have credits — good).

---

## Part 1 — Run the project locally

Before any cloud, confirm the app works on your machine.

```bash
cd book-app
dotnet restore
dotnet test                       # all 3 tests should pass
dotnet run --project src/BookApp
```

Open the printed URL (e.g. `https://localhost:5001`). You should see the **📚 My Book Library** table with three books. `Ctrl+C` to stop.

> If `dotnet test` fails here, fix it before continuing — the pipeline runs these same tests and will block on them.

---

## Part 2 — Push the project to GitHub

1. On GitHub: **New repository** → name it `book-app` → leave it **empty** (no README) → **private is fine**.
2. In your terminal, inside the `book-app` folder:

```bash
git init
git add .
git commit -m "Initial commit: BookApp with CI/CD pipeline"
git branch -M main
git remote add origin https://github.com/YOUR-USERNAME/book-app.git
git push -u origin main
```

Replace `YOUR-USERNAME`. After pushing, the **Actions** tab shows the workflow running. It will **fail at the deploy step** (Azure isn't set up yet) — expected. We fix it in the next parts.

---

## Part 3 — Create the Azure Web App

This is **where your app runs live**.

### CLI (recommended)

Set some variables once (edit the values), then run the block:

```bash
# ---- EDIT THESE ----
RG=book-app-rg
PLAN=book-app-plan
APP=book-app-yourname-1234           # must be GLOBALLY UNIQUE → becomes your URL
LOCATION=westeurope
# --------------------

az login
az group create --name $RG --location $LOCATION
az appservice plan create --name $PLAN --resource-group $RG --sku B1 --is-linux
az webapp create --name $APP --resource-group $RG --plan $PLAN --runtime "DOTNETCORE:8.0"
```

`--sku B1` (Basic) is a good choice with your credits — it won't sleep like the Free tier. Your live URL will be `https://<APP>.azurewebsites.net`.

### Portal alternative

App Services → Create → Web App → Publish: **Code**, Runtime: **.NET 8 (LTS)**, OS: **Linux**, Plan: **Basic B1**. Note the **name** you pick.

Then put that name into the workflow — open `.github/workflows/cicd.yml` and edit:

```yaml
  AZURE_WEBAPP_NAME: 'my-book-app'   # ← change to your $APP name
```

---

## Part 4 — Set up passwordless OIDC authentication

This replaces the old "store an Azure password as a secret" approach. Instead, you create an Azure identity that **trusts your GitHub repo's production environment** and hands out short-lived tokens. Nothing secret is ever stored in GitHub.

There are 4 sub-steps: create an app identity → give it permission on your Azure app → tell it to trust your GitHub repo → copy 3 ID values to GitHub.

### CLI (recommended)

Run this **after** Part 3 (it reuses `$RG` and `$APP`). Edit the GitHub values:

```bash
# ---- EDIT THESE ----
GH_ORG=YOUR-USERNAME                 # your GitHub username or org
GH_REPO=book-app                     # your repo name
# --------------------

# 1. Create an Entra ID application + service principal (the "identity")
az ad app create --display-name "book-app-github-oidc"
APP_ID=$(az ad app list --display-name "book-app-github-oidc" --query "[0].appId" -o tsv)
az ad sp create --id $APP_ID

# 2. Give that identity permission to deploy to your resources
SUB_ID=$(az account show --query id -o tsv)
az role assignment create \
  --assignee $APP_ID \
  --role "Contributor" \
  --scope "/subscriptions/$SUB_ID/resourceGroups/$RG"

# 3. Tell Azure to TRUST your GitHub repo's "production" environment.
#    The subject MUST match exactly how GitHub identifies the deploy job.
az ad app federated-credential create --id $APP_ID --parameters "{
  \"name\": \"github-book-app-production\",
  \"issuer\": \"https://token.actions.githubusercontent.com\",
  \"subject\": \"repo:${GH_ORG}/${GH_REPO}:environment:production\",
  \"audiences\": [\"api://AzureADTokenExchange\"]
}"

# 4. Print the 3 values you need to put into GitHub
echo "AZURE_CLIENT_ID       = $APP_ID"
echo "AZURE_TENANT_ID       = $(az account show --query tenantId -o tsv)"
echo "AZURE_SUBSCRIPTION_ID = $SUB_ID"
```

> Why `:environment:production`? Our deploy job runs inside `environment: production`. When it does, GitHub stamps its OIDC token with the subject `repo:OWNER/REPO:environment:production`. The federated credential must match that exact string, or Azure rejects the login. This binding is what makes it secure: **only** the production deploy of **this** repo can use this identity — not other repos, not other branches.

### Portal alternative

1. **Entra ID** → **App registrations** → **New registration** → name `book-app-github-oidc` → Register. Copy the **Application (client) ID** and **Directory (tenant) ID** from the overview.
2. Your **Web App** → **Access control (IAM)** → **Add role assignment** → role **Contributor** → assign to your new app registration.
3. Back in the app registration → **Certificates & secrets** → **Federated credentials** → **Add credential** → scenario **"GitHub Actions deploying Azure resources"**. Fill: Organization = your GitHub username, Repository = `book-app`, Entity type = **Environment**, Environment name = **production**. Save.
4. Get your **Subscription ID** from the Subscriptions blade.

### Put the 3 values into GitHub

These are **identifiers, not passwords** (they're not sensitive), but we store them as secrets by convention. In your GitHub repo → **Settings** → **Secrets and variables** → **Actions** → **New repository secret**, create three:

| Secret name | Value |
|---|---|
| `AZURE_CLIENT_ID` | the client/app ID |
| `AZURE_TENANT_ID` | the tenant/directory ID |
| `AZURE_SUBSCRIPTION_ID` | the subscription ID |

The workflow references these in the `azure/login@v2` step.

---

## Part 5 — Create the `production` environment with an approval gate (GATE 2)

This is the human gate **and** the thing the OIDC credential is bound to, so it must exist and be named exactly `production`.

1. GitHub repo → **Settings** → **Environments** → **New environment** → name it **`production`**.
2. Open it → under **Deployment protection rules**, tick **Required reviewers** → add **yourself** → **Save protection rules**.

Now any job targeting `environment: production` halts until you approve.

---

## Part 6 — Run the full pipeline for the first time

Trigger a run by pushing the app-name change from Part 3:

```bash
git add .
git commit -m "Configure Azure app name for deployment"
git push
```

Go to the **Actions** tab and watch:

1. **build** runs → checkout, setup, restore, build, **test**, publish, upload artifact. ✓
2. **deploy** appears as **“Waiting”** — blocked by your approval rule. 🎉 (GATE 2 working.)
3. Click **Review deployments** → tick **production** → **Approve and deploy**.
4. deploy runs → downloads the artifact → **OIDC login** (no password) → deploys.
5. When green, open `https://<your-app>.azurewebsites.net`. **Your library is live.** (First load can take 30–60s to warm up.)

---

## Part 7 — 🧪 The main exercise: change the app, watch it propagate

1. Open `src/BookApp/Services/BookService.cs` and add a fourth book:

   ```csharp
   new Book { Id = 4, Title = "Refactoring", Author = "Martin Fowler", Year = 1999 },
   ```

2. That breaks the “3 books” test (good — proves the gate works). Update `tests/BookApp.Tests/BookServiceTests.cs`:

   ```csharp
   Assert.Equal(4, books.Count);   // was 3
   ```

   (Optional: change `Version 1` → `Version 2` in `src/BookApp/Pages/Index.cshtml` so the change is obvious on screen.)

3. Push:

   ```bash
   git add .
   git commit -m "Add Refactoring to the library"
   git push
   ```

4. Watch: build → tests pass → deploy waits → **you approve** → it deploys.
5. Refresh your Azure URL → **four books**. You shipped a change end-to-end. 🚀

---

## Part 8 — See the gates actually *stop* bad code

**A) Tests block a deploy (GATE 1).** Add a fifth book but **don't** update the test count. Push. The **build** job goes red at the test step, and **deploy never starts** — nothing reaches Azure. Fix the count, push again, it flows through. That's `needs: build`.

**B) A pull request runs CI without deploying.** Make a branch, change something, open a PR to `main`:

```bash
git checkout -b try-a-change
# edit something small, then:
git commit -am "Trying a change on a branch"
git push -u origin try-a-change
```

On the PR, **build** runs (✓/✗ shown right there) but **deploy is skipped** (because of `if: github.event_name == 'push'`). Merge it, and the push to `main` then triggers the deploy with approval. That's the safe review flow real teams use.

---

## The mental model to keep

- **One push, two jobs.** `build` proves the code is good; `deploy` ships it.
- **Two gates guard production.** `needs: build` (automatic — tests must pass) and `environment: production` (human — you approve).
- **Artifacts bridge the jobs.** Each job is a fresh machine, so `build` uploads the package and `deploy` downloads it.
- **OIDC means no stored password.** GitHub gets a short-lived token; Azure trusts it only for *this repo's production environment*. Nothing secret sits in the repo.

---

## Troubleshooting

| Symptom | Likely cause / fix |
|---|---|
| Login step: `AADSTS70021` / no matching federated credential | The credential **subject** doesn't match. It must be exactly `repo:OWNER/REPO:environment:production`. Check spelling, case, and that the deploy job has `environment: production`. |
| Login step: insufficient privileges / can't see resources | The role assignment (Part 4 step 2) didn't apply, or wrong scope. Re-run the `az role assignment create` for the resource group. |
| Deploy step: `app-name` 404 / resource doesn't exist | `AZURE_WEBAPP_NAME` in `cicd.yml` doesn't match your real Azure app name. |
| Deploy never pauses for approval | The `production` environment or its **Required reviewers** rule isn't set (Part 5). |
| `id-token` permission error | The deploy job needs `permissions: id-token: write` — it's already in the workflow; don't remove it. |
| Build fails at test step | A test is failing — usually the book-count assertion is out of sync with `BookService.cs`. |
| Site errors after deploy | Wait 60s for warm-up; confirm Azure runtime is **.NET 8** and OS is **Linux**. |
| Workflow doesn't run at all | The file must be at `.github/workflows/cicd.yml` on the `main` branch. |

---

## Where to go next

- **Add a `staging` environment** that deploys automatically (no approval), then promotes to `production` with approval — a realistic two-stage release. You'd add a second federated credential with subject `...:environment:staging`.
- **Scope the role tighter**: swap `Contributor` for **Website Contributor** scoped to just the web app, for least privilege.
- **Add a build status badge** to your README.
