# Architecture

**Status:** Draft v0.5 (2026-12-13). Updated as decisions are made; decisions are recorded in `docs/decisions.md`.

---

## 1. Overview

A **modular monolith**: one backend application split into modules with strict boundaries. No microservices.

| Layer | Technology |
|---|---|
| Frontend | React + TypeScript, Vite, Tailwind CSS, Recharts, TanStack Query; base UI components on browser-native elements (D122) |
| Backend | ASP.NET Core Web API (.NET 10 LTS), EF Core |
| Database | PostgreSQL 18 |
| Deployment | Docker Compose on the Windows PC |
| Access | Tailscale (HTTPS via the tailnet name) |

```
iPhone / laptop ──(Tailscale, HTTPS)──► Windows PC
                                         └─ Docker Compose
                                             ├─ app   (ASP.NET Core: API + built frontend, 127.0.0.1 only; D100)
                                             └─ db    (PostgreSQL, not exposed)
```

---

## 2. Modules and the dependency rule

| Module | Owns | Status |
|---|---|---|
| **Ledger** | Accounts, transactions, lines, categories, payees, rules, change log | v1 |
| **Ingestion** | Source adapters (manual, CSV; later bank sync), normalize, dedupe, merge, Review inbox | v1 |
| **Reporting** | Read-only queries: dashboard totals, breakdowns, balances | v1 |
| Recurring | Schedules and matching | v1.x |
| Budgets | Category limits | v1.x |
| Net worth, Investments | Balance snapshots, holdings | Future |

**Dependency rule:** modules depend on **Ledger**, never the reverse. A module calls another module only through that module's public interface (`Modules/<Name>/Public`), never its internals. An architecture test enforces this. Adding a module means adding code, not editing the Ledger.

---

## 3. Code layout: feature folders

Code is grouped by **what the user does**, not by technical layer. One feature = one folder, so a change usually touches one place.

### Backend
```
backend/
├── src/FinanceTracker.Api/
│   ├── Program.cs
│   ├── Platform/                 ← cross-cutting: auth, database context, change log, backups
│   └── Modules/
│       ├── Ledger/
│       │   ├── Domain/           ← money rules (Transaction, Line, Account...). No web or database code.
│       │   ├── Persistence/      ← how the domain maps to tables (EF configuration)
│       │   ├── Public/           ← what other modules may call
│       │   └── Features/
│       │       ├── AddTransaction/      (endpoint + handler + validation)
│       │       ├── EditTransaction/
│       │       └── SearchTransactions/
│       ├── Ingestion/
│       │   └── Features/ImportCsv/, ReviewInbox/ ...
│       └── Reporting/
│           └── Features/DashboardSummary/ ...
└── tests/FinanceTracker.Tests/   ← mirrors the module and feature folders
```

### Frontend
```
frontend/src/
├── app/                ← routing, layout shell, providers
├── design/             ← tokens, base components, domain components, /design route
├── api/                ← generated client + types (never edited by hand)
└── features/
    ├── inbox/  transactions/  quick-add/  dashboard/  accounts/  import/  settings/
    │   └── each: components (display only) + hooks (screen logic, data fetching)
    └── ledger/         ← data hooks several screens share (accounts, categories, payees, today's date)
```

---

## 4. Ingestion pipeline

```
source adapter → normalize → dedupe / match → apply rules → Review inbox → ledger
 (manual, CSV,    (one shared   (duplicates,      (R16          (you confirm)
  later bank       format;       provisional       priority)
  sync)            signs fixed   merge R22,
                   per R03)      transfers R23)
```

A new source, such as another bank's CSV or a bank-sync provider, is **one new adapter**. Every later step is shared.

**What exists now (Ingestion, step 1):**
- **CSV adapter:** the module's own reader (`CsvReader`). The header row is matched to the account's saved column format, one per account. A file with no match gets a guessed column layout to confirm. Signs are converted to the account's point of view (R03).
- **Tables:** `ImportFormats` holds the saved column layout per account. `ImportBatches` holds one row per file, with `UndoneAt` set when it is undone. `ImportRecords` keeps every row as received, with its outcome (Added, PossibleDuplicate or AlreadyImported) and the transaction made from it.
- **Reaching the ledger:** Ingestion calls only `Modules/Ledger/Public/LedgerImports`, which adds waiting transactions, removes them and restores them. It never saves. The caller saves, so one import is one database transaction.
- **Preview and import:** both run the same planner and receive the files each time. Nothing is stored between the two steps.
- **Upload endpoints:** preview and import skip antiforgery tokens, because the session cookie is SameSite=Strict and HttpOnly.

**What exists now (Inbox, step 2):**
- **Bank names:** the Ledger's `PayeeBankNames` table holds the bank names each payee has learned (one payee per name). Merging a payee moves its bank names to the payee it is merged into.
- **Matching:** `Matching.Suggest` in Ingestion's Domain works out each waiting import's payee, category and Inbox section **when the Inbox loads** (R40, R16). Nothing is stored until you confirm, so a fix updates every other waiting item at once.
- **Reaching the ledger:** Ingestion calls `Modules/Ledger/Public/LedgerInbox` to read payees, categories and waiting transactions, and to confirm them. Confirming finds or creates the payee, saves the bank name and usual category on it (R33), and returns a receipt that undo sends back. It never saves.
- **Broken rules:** `LedgerRuleFilter` in the Ledger's Public folder turns a broken ledger rule into a 400 for the Ledger's endpoints and the Inbox's.
- **Details panel:** the "From your bank" line comes from Ingestion's `/api/transactions/{id}/bank-record`, so the Ledger never knows about imports.

**What exists now (provisional merge, step 3):**
- **Provisional entries:** a transaction carries `FromBank`, set when it came from a file or a bank record merged into it. Your own live entries without it (opening balances aside) are provisional (R22).
- **Finding matches:** Ingestion's `MergeFinder` asks `Modules/Ledger/Public/LedgerMerges` for provisional entries once per account, only between the rows' earliest and latest dates ±5 days, and `MergeMatching` picks exact matches, or a same-payee tip when there are none.
- **Merging:** an import row with one match that no other row claims merges during the import; the rest are offered in the Inbox's Possible duplicates when it loads. The record keeps the entry's previous date and amount, so undoing the import, or the merge, puts them back.
- **Waiting for your bank:** `/api/transactions/{id}/bank-record` answers FromBank, Waiting (provisional, in an account with imports) or 404.
- **Still to come:** transfer matching, as step 4.

---

## 5. Data conventions
- **Money:** `numeric(19,4)` / `decimal`; never floating point (R27). Each account has a currency (R18).
- **Dates:** a transaction's date is `date` / `DateOnly` (R12). Timestamps are UTC `timestamptz`.
- **IDs:** UUIDs, generated by the client (R19), so create calls can be safely retried.
- **Soft deletes:** a `DeletedAt` column. Queries exclude deleted rows by default.
- **API conventions:** a create sent again with the same id returns the record already made (safe to retry). A broken rule answers 400 with the input at fault (`{"errors": {"name": ["..."]}}`), so a screen can show it next to that field. Enums travel as their names.
- **Change log:** an append-only `ChangeLog` table (entity, id, field, old value, new value, timestamp, source = Manual | Rule | Import:batch | Sync). It is written in the same database transaction as the change.
- **Invariants are enforced twice:** in domain code, and in PostgreSQL. The database has foreign keys, CHECK constraints, and a deferred constraint trigger requiring the lines to sum to the transaction amount (R02) and transfer pairs to sum to zero (R07). A bug cannot write bad data.

## 6. Reporting
Totals are computed **in SQL** over `numeric`, using category kind (R05). They are never computed by loading rows and summing in C# or JavaScript. Pending (R13), Equity and Inbox-waiting (R32) rows are excluded by shared query helpers, so every report applies the same rules. The shared helper is the `ReportLines` database view, owned by the Ledger and named in `Modules/Ledger/Public`: one row per line that isn't deleted and isn't an import waiting in the Inbox (R32), with its category kind and the accounts' saving flags. Reporting reads only that view, never the Ledger's tables.

## 7. API and frontend contract
- REST + OpenAPI. The TypeScript client and types are **generated** from the OpenAPI document. The frontend never hand-writes request or response types.
- The flow: building the backend writes `backend/openapi/FinanceTracker.Api.json` (committed, so contract changes show in diffs); `npm run api` turns it into `frontend/src/api/schema.ts`; `frontend/src/app/apiClient.ts` is the one typed client.
- The server is the source of truth. TanStack Query caches it, with optimistic updates for edits. There is no global state library.

## 8. Operations and security
- **Network:** reachable only over Tailscale, with device approval on. ACLs allow only my devices to reach port 443 on the PC. **Tailscale Funnel is never enabled.** PostgreSQL is never exposed outside Docker.
- **Login:** single user (`Platform/Auth`). The password hash uses ASP.NET Core Identity's hasher. 5 wrong passwords pause sign-in for 15 minutes; attempts are handled one at a time (D104). Cookies are HttpOnly + Secure + SameSite=Strict, 90 days with "Keep me signed in". Every endpoint requires sign-in unless it is marked `AllowAnonymous`. The cookie keys persist (`DataProtection:KeysPath`) so restarts don't sign you out.
- **Secrets:** `.env` in production (gitignored) and user-secrets in development. Future bank-sync tokens are encrypted with ASP.NET Data Protection.
- **Logs:** never contain amounts, descriptions or tokens.
- **Backups** (`Platform/Backups`, D101, D106): daily `pg_dump` at 1:00 PM, plus a catch-up when the PC was off then. Encrypted with AES-256-GCM using `BACKUP_PASSPHRASE`, kept 30 days, in the repo's `backups/` folder for now (off-PC copy is an open question). A backup also runs automatically before every database migration and before every restore. Restore is the `restore-backup` command; it restores into a side database and swaps it in only on success. The integration tests make and restore a real backup; a restore in Docker is tested at M2 and after any change to the backup setup.
- **Migrations:** EF Core, forward-only.
- **Background work:** .NET `BackgroundService` (backups now; bank-sync polling later). No job framework until one is needed.
- **Availability:** the app works only while the PC is on. This is accepted.

## 9. Testing
- **Domain unit tests** are named after rules (e.g. `R07_TransfersExcludedFromIncome`).
- **Integration tests** run against real PostgreSQL (Testcontainers), including the database-level invariants.
- **The test ledger** (`ledger-rules.md` §4) is an end-to-end fixture: its income, expenses, savings rate, balances and net worth must match exactly.
- **An architecture test** enforces the module dependency rule.

---

## 10. Decisions and open questions

All decisions (technical D01–D17, plus product, design and working preferences) and all open questions live in **`docs/decisions.md`**. This keeps one place to check before asking.
