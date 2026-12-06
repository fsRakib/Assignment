# Branching and release flow

| Branch | Environment | Purpose |
|---|---|---|
| `main` | **Production** | What is live. Always releasable. The default branch. |
| `uat` | User acceptance testing | Release candidate being signed off by the business. |
| `stage` | Staging / pre-production | Production-like environment for integration and performance checks. |
| `dev` | Development | Integration branch; all feature work lands here first. |

```
feature/*  fix/*  docs/*  test/*
        \            |
         `-------->  dev  -->  stage  -->  uat  -->  main (prod)
```

## Rules

1. **Never commit directly to `dev`, `stage`, `uat` or `main`.** Work happens on a short-lived branch cut from `dev`:
   `feature/<name>`, `fix/<name>`, `test/<name>`, `docs/<name>`, `chore/<name>`.
2. Merge into `dev` with a pull request (or locally with `git merge --no-ff`), after CI is green.
3. **Promote in one direction only:** `dev` -> `stage` -> `uat` -> `main`. Each promotion is a `--no-ff` merge so the
   release history is visible, and nothing skips a stage.
4. **Hotfixes:** branch `fix/<name>` from `main`, merge into `main`, then merge `main` back down into `uat`, `stage` and
   `dev` so the fix is not lost by the next promotion.
5. Commits follow [Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `test:`, `docs:`,
   `chore:`, `style:`, with an optional scope, e.g. `feat(api): ...`.
6. Database changes ship as EF Core migrations committed with the code that needs them; migrations apply on startup
   (or as a separate release step with `Database__MigrateOnStartup=false`).

## Promoting

```bash
git checkout stage && git merge --no-ff dev   -m "chore(release): promote dev to stage"
git checkout uat   && git merge --no-ff stage -m "chore(release): promote stage to uat"
git checkout main  && git merge --no-ff uat   -m "chore(release): promote uat to main (production)"
```

## Recommended GitHub settings (cannot be set from the repository)

- Protect `main`, `uat`, `stage` and `dev`: require a pull request and the **CI** check to pass; block force pushes
  and deletions.
- Keep `main` as the default branch.

## CI

`.github/workflows/ci.yml` runs on every push and pull request to these four branches: backend build and tests (the
integration tests start PostgreSQL through Testcontainers) and the frontend type-check and build.
