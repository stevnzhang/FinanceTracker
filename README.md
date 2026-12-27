# FinanceTracker

My self-hosted budgeting app. It runs in Docker on this Windows PC and I reach it from my phone and laptop over Tailscale.

This README is the manual: every command, and what to know to run the app. It's updated with every change that adds or changes one. For what the app does and why, see `docs/` (start with `docs/product.md`).

---

## Everyday use

Open the app's Tailscale address, `https://<pc-name>.<tailnet>.ts.net` (shown by `tailscale serve status`), on any of my devices with Tailscale connected. On this PC http://127.0.0.1:8080 also works.

Run these from the repo folder:

| What | Command |
|---|---|
| Start, or update after code changes | `docker compose up -d --build` |
| Stop (data is kept) | `docker compose down` |
| Is it running? | `docker compose ps` |
| App logs | `docker compose logs app` (add `-f` to follow) |
| Set or reset the password | `docker compose exec app reset-password` |
| List backups | `docker compose exec app restore-backup` |
| Restore a backup | `docker compose exec app restore-backup <file name>` |

**Things to know**
- The app works only while the PC is on and Docker Desktop is running. Docker Desktop should start when I sign in to Windows (Docker Desktop › Settings › General). The app and database then start on their own.
- Tailscale on the iPhone: keep **VPN On Demand** on (Tailscale app › Settings) so it's always connected. Only traffic to my own devices goes through it; normal browsing is unaffected.
- The app is never on the public internet: never run `tailscale funnel`.

---

## Sign-in

- One password, no username. 5 wrong tries pause sign-in for 15 minutes.
- **Change it, forgot it, or paused?** On the PC, in the repo folder, `docker compose exec app reset-password` sets a new one (8+ characters, typed twice), clears the pause and signs out every device.

---

## Backups

- **When:** every day at 1:00 PM. If the PC was off at 1:00 PM, a backup runs as soon as the app starts. Also automatically before every database update (migration) and before every restore.
- **Where:** the `backups` folder in the repo (ignored by Git). Files look like `financetracker-20261214-180000Z-daily.backup`; the time is UTC.
- **Kept:** 30 days, and always the newest 10. Older ones are deleted only after a new backup succeeds.
- **Encrypted** with `BACKUP_PASSPHRASE` from `.env`. **Without that passphrase no backup can be opened.** Keep a copy in my password manager. If I ever change it, old backups still need the old one.
- **On this PC only:** if the disk dies, the data and the backups go together. Copying them elsewhere is a future feature (X-BAK).
- **Is it working?** Settings › Data & backups shows the newest backup's time and size, in orange when it's over 2 days old; **Back up now** there makes one at once (a `manual` file). `docker compose exec app restore-backup` also lists the backups. Failures show in `docker compose logs app` as "Backup failed".

**Export:** Settings › Data & backups › Export everything downloads every table as **CSV** (a zip, one file per table, with a header row) or **JSON** (one file, each table's rows under its name). Deleted rows are included with their `DeletedAt` time; the sign-in table (password hash) is left out. Exports aren't encrypted, so keep them somewhere private.

**To restore a backup**
1. `docker compose exec app restore-backup` and pick a file name from the list.
2. `docker compose exec app restore-backup financetracker-...-daily.backup` and type `yes`. The current data is backed up first (a `before-restore` file), so a restore can itself be undone.
3. `docker compose restart app`, then sign in with the password that was set when that backup was made.

**If the app doesn't start** (such as after a failed update), use `docker compose run --rm app restore-backup <file name>` in step 2, and the same without a file name in step 1.

**After a disk failure or on a new PC:** set up as below with the same `BACKUP_PASSPHRASE`, copy the backup files into the `backups` folder, start the app, then restore.

---

## First-time setup (once per PC)

1. **Install:** Docker Desktop, Tailscale, Git, .NET 10 SDK, Node 26, and the PostgreSQL 18 command-line tools (needed by the backup tests; the app's own copy is inside Docker). In PowerShell, approving the admin prompt:
   ```powershell
   winget install -e --id PostgreSQL.PostgreSQL.18 --override "--mode unattended --unattendedmodeui minimal --disable-components server,pgAdmin,stackbuilder"
   ```
   Then close and reopen VS Code (and terminals), so new programs are found.
2. **Create `.env`:** copy `.env.example` to `.env` and fill it in:
   - `POSTGRES_PASSWORD`: any long random string.
   - `BACKUP_PASSPHRASE`: a long random string, **also saved in the password manager**. To make one in PowerShell:
     ```powershell
     $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })
     ```
   - `TZ`: my time zone, e.g. `America/New_York`.
3. **Start:** `docker compose up -d --build`
4. **Set the password:** `docker compose exec app reset-password`
5. **Development connection** (once, so `dotnet run` finds the test database; the password is `POSTGRES_PASSWORD` from `.env`, stored outside the repo):
   ```powershell
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=financetracker;Username=financetracker;Password=<POSTGRES_PASSWORD>" --project backend/src/FinanceTracker.Api
   ```
6. **Bank sync (optional):** to try it with Plaid's test bank, put the client id and Sandbox secret from https://dashboard.plaid.com/developers/keys into `.env` as `PLAID_CLIENT_ID` and `PLAID_SECRET`, then run step 3 again. For `dotnet run`, set them once:
   ```powershell
   dotnet user-secrets set "Plaid:ClientId" "<client id>" --project backend/src/FinanceTracker.Api
   dotnet user-secrets set "Plaid:Secret" "<sandbox secret>" --project backend/src/FinanceTracker.Api
   ```
   In Settings › Bank connections, connect **First Platypus Bank** (user `user_transactions_dynamic`, any password). Its accounts are set up by themselves and sync once a day, or with **Sync now**.

   **Real bank:** set `PLAID_ENV=production` and the Production secret in `.env` (for `dotnet run`, the user secret `Plaid:Environment` = `production`), then run step 3 again. A test bank connection stops working after the switch; remove it with **Disconnect** in Settings. The Trial plan allows 10 connections ever, so don't connect a real bank to experiment, and `docker compose down -v` or restoring on another PC means connecting again.
7. **HTTPS for my devices:** `tailscale serve --bg http://127.0.0.1:8080` (once; it survives restarts). Check with `tailscale serve status`; stop with `tailscale serve --https=443 off`.
8. **iPhone:** install Tailscale, turn on VPN On Demand, open the app's Tailscale address in Safari, sign in, then Share › Add to Home Screen. Open it from the new icon and sign in once more, since it keeps its own sign-in.

---

## Development

Backend, from `backend/`. Docker Desktop must be running: the tests start their own PostgreSQL.

| What | Command |
|---|---|
| Build | `dotnet build` |
| All tests | `dotnet test` |
| Install `dotnet ef` (once per PC) | `dotnet tool restore` |
| Add a database migration | `dotnet ef migrations add <Name> -p src/FinanceTracker.Api -o Platform/Database/Migrations` |
| Set the dev password | `dotnet run --project src/FinanceTracker.Api -- reset-password` |

Migrations are forward-only and applied when the app starts.

**Test database:** `dotnet run` and `npm run dev` use a separate test database, never the app's own. Try anything there; the app at http://127.0.0.1:8080 is unaffected.

| What | Command (from the repo folder) |
|---|---|
| Start it | `docker compose --profile test up -d testdb` |
| Replace its data with a fresh copy of the app's database | `.\scripts\copy-to-test-db.ps1` |
| Stop it (data is kept) | `docker compose --profile test stop testdb` |
| Run the backend against it | `dotnet run --project backend/src/FinanceTracker.Api` |
| The same without a password (test data only) | `$env:Auth__SkipPassword='true'; dotnet run --project backend/src/FinanceTracker.Api` |
| Screenshot pages at iPhone and desktop size (a throwaway copy filled with the test ledger; password `secret123`) | `node scripts/ui-check.mjs inbox transactions` (add `--phone` or `--desktop` for one size; `--empty` for an app with no data; `--click "Settings"`, repeatable, clicks before each screenshot, only inside an open dialog while one is open; `--key n` presses a key and `--swipe "Edit Groceries"` swipes a phone row left, in order with the clicks) |

- Copying wipes the test database first, so anything you tried there is gone. It's safe to run anytime.
- New migrations are applied to the test database when `dotnet run` starts, before they ever reach the app's database.
- `Auth__SkipPassword` lasts until you close that terminal. The everyday app ignores it, and so does the test copy when `Plaid:Environment` is `production`. Don't use it with a copy of real data: anyone who can open the page is in.
- It's reachable only from this PC (port 5433), never from the network or Tailscale.
- Once the app holds real money, so does a copy. It stays on this PC like the app's database; never use it in automated tests or examples.

Frontend, from `frontend/`:

| What | Command |
|---|---|
| Install packages (once, and after they change) | `npm install` |
| Dev server at http://localhost:5173 (`/api` goes to the backend on port 5156; `/design` shows every token and component) | `npm run dev` |
| Type-check and build | `npm run build` |
| Lint | `npm run lint` |
| Tests (`frontend/tests`; no browser needed) | `npm test` |
| Regenerate the API types after a backend change (build the backend first) | `npm run api` |

**Troubleshooting**
- `docker` or another newly installed command "is not recognized" in VS Code: close every VS Code window and reopen it.
