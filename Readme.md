### Developer's manual

#### Backend

Run the commands below from the repository root. Set the JWT signing key once for local development; it must be at least 32 bytes:

```bash
dotnet user-secrets set "Jwt:Key" "YOUR_RANDOM_SECRET_AT_LEAST_32_BYTES_LONG" --project FillmichAPI
```

##### Use SQLite

On a clean local setup, SQLite is the default when `DATABASE_URL` and `Database:Provider` are unset. To explicitly select SQLite (for example, after configuring PostgreSQL), run:

```bash
dotnet user-secrets set "Database:Provider" "Sqlite" --project FillmichAPI
dotnet user-secrets remove "ConnectionStrings:Default" --project FillmichAPI
```

The app then uses `Data Source=database.sqlite`.

##### Use PostgreSQL locally

Store the provider and connection string in User Secrets, not in `appsettings.json`:

```bash
dotnet user-secrets set "Database:Provider" "Postgres" --project FillmichAPI
dotnet user-secrets set "ConnectionStrings:Default" \
  "Host=localhost;Port=5432;Database=fillmich_dev;Username=YOUR_USER;Password=YOUR_PASSWORD" \
  --project FillmichAPI
```

In Development, the app disables SSL for PostgreSQL connections. If `DATABASE_URL` is set in your shell, the app uses it instead of `ConnectionStrings:Default`; unset it to use the local connection string:

```bash
unset DATABASE_URL
```

##### Run in Development

Run with a launch profile:

```bash
dotnet run --project FillmichAPI --launch-profile http
```

The `http` and `https` profiles in `FillmichAPI/Properties/launchSettings.json` set `ASPNETCORE_ENVIRONMENT=Development`. This enables User Secrets and Development-specific behavior. To run without a launch profile, set the environment explicitly:

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project FillmichAPI --no-launch-profile
```

##### Run on Heroku

Attach a Heroku Postgres database; Heroku provides `DATABASE_URL`, which selects PostgreSQL when `Database:Provider` is unset. The app requires SSL for this URL outside Development. Heroku does not use `launchSettings.json`; ASP.NET Core runs in Production by default when no environment variable is set. Set `Jwt__Key` as a Heroku Config Var; the web process requires it even though the migration release process does not. Never commit database credentials or signing keys.

The root `Procfile` defines a Heroku `release` process that applies EF Core migrations before the new web dynos start. Heroku runs it after building the slug, with app Config Vars (including `DATABASE_URL`) available. If the release command fails, the deployment is not promoted; check its logs rather than starting the web process against an unmigrated database.