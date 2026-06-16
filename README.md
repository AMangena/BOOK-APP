# 📚 BookApp — a CI/CD practice project

A tiny ASP.NET Core 8 web app (a book library) built to practise a **production-style GitHub Actions pipeline** that deploys to **Azure App Service**.

The pipeline demonstrates three professional patterns:

- **`needs:`** — the deploy stage only runs if build + tests pass.
- **`environment: production`** — the deploy stage pauses for a human to approve before anything goes live.
- **OIDC (passwordless auth)** — the deploy logs into Azure with a short-lived federated token; no Azure password is stored in the repo.

## What's inside

```
book-app/
├── src/BookApp/              the web app (a list of books)
├── tests/BookApp.Tests/      xUnit tests (these gate the deploy)
├── .github/workflows/cicd.yml  the CI/CD pipeline
├── BookApp.sln
└── SETUP_GUIDE.md            👈 START HERE
```

## Run it locally

```bash
dotnet restore
dotnet run --project src/BookApp
```

Then open the URL it prints (e.g. `https://localhost:5001`).

## Run the tests

```bash
dotnet test
```

## Set up the pipeline + deploy to Azure

Follow **[SETUP_GUIDE.md](./SETUP_GUIDE.md)** step by step. It walks you through Azure setup, GitHub secrets, the manual-approval environment, and a hands-on exercise where you change the app and watch it flow through the pipeline to your live site.
