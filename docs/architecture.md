# Architecture

**Status:** kept in step with the code. Decisions and open questions are in `docs/decisions.md`.

---

## 1. Overview

A **modular monolith**: one backend application split into modules with strict boundaries. No microservices.

| Layer | Technology |
|---|---|
| Frontend | React + TypeScript, Vite, Tailwind CSS, TanStack Query; charts are our own components; base UI components on browser-native elements (D122) |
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
| Recurring | Detected recurring charges and what you changed about them | v1.x, built |
| Budgets | Category limits, the month's budget | v1.x, built |
| Net worth, Investments | Balance snapshots, holdings | Future |

**Dependency rule:** modules depend on **Ledger**, never the reverse. A module calls another module only through that module's public interface (`Modules/<Name>/Public`), never its internals. An architecture test enforces this. Adding a module means adding code, not editing the Ledger.

---

## 3. Code map

Code is grouped by **what the user does**, not by layer: one feature = one folder. Backend paths are under `backend/src/FinanceTracker.Api/`, tests under `backend/tests/FinanceTracker.Tests/` (a folder per module), frontend under `frontend/src/`. Each module has `Domain/` (rules, no web or database code), `Persistence/` (EF table mapping) and `Features/<Feature>/` (endpoints); the Ledger also has `Public/` (what other modules may call). A frontend feature folder holds its components (display) and hooks (screen logic, data fetching).

| Area | Backend | Frontend | Tests |
|---|---|---|---|
| Accounts | `Modules/Ledger/Features/ManageAccounts`; balances in `Modules/Reporting/Features/AccountBalances` | `features/accounts` (`AccountsPage`, `AccountDetail`, `AddAccountDialog`) | `Ledger/AccountTests`, `Ingestion/SavingsTrackingTests`, `Reporting/ReportTests` |
| Categories, payees, bank names | `Modules/Ledger/Features/ManageCategories`, `ManagePayees`; `Domain/Category.cs`, `Payee.cs`, `PayeeBankName.cs` | `features/settings` (`SettingsPage` frame, one file per section) | `Ledger/CategoryTests`, `PayeeTests` |
| Rules and Ignore (R60–R64) | `Modules/Ledger/Features/ManageRules`; `Domain/CategorizationRule.cs`; `Public/LedgerRules.cs`, applied by `Ingestion` (`Matching.WithRules`, `BankSync`, `InboxEndpoints`) | `features/rules` (`RuleDialog`, `IgnorePicker`), `features/settings/RulesSection` | `Ledger/RuleTests`, `R63_`/`R64_` tests in `Ingestion` |
| Tags (R76, R77) | `Modules/Ledger/Features/ManageTags`, `ManageTransactions` (many at once); `Domain/Tag.cs`; `TagIds` on `TransactionLine` and `CategorizationRule`; the `SpendingReport` list | `features/tags` (`TagPicker`, `useTags`), `features/settings/TagsSection`, `features/spending` | `Ledger/TagTests`, `Ingestion/TagImportTests`, `BankTagTests` |
| Transactions: add, edit, delete, restore, move | `Modules/Ledger/Features/ManageTransactions`; `Domain/Transaction.cs` and its `Transaction.*.cs` parts, `Money.cs` | `features/transactions` (`EditCells`, `EditTransaction` phone screen, `DetailsPanel`, `SplitEditor` with its sums in `split.ts`, `useTransactionEdits`, `useRowDrag`) | `Ledger/TransactionTests`, `RestoreTests`, `LedgerDatabaseTests` |
| Transfers | `Modules/Ledger/Features/ManageTransfers`; `Domain/Transfer.cs` | `features/quick-add/TransferFields`, `features/transactions` | `Ledger/TransferTests` |
| Transactions list: search, filters, sort, totals | `Modules/Ledger/Features/SearchTransactions`; `Domain/TransactionType.cs` | `features/transactions` (`TransactionsPage`, `TransactionSearch`, `FilterBar`, `TransactionListParts`, `TransactionRow`, `PhoneFilters`, `useTransactions`, `useFilterChoices`) | `Ledger/SearchTransactionsTests` |
| Review cards: noteworthy, continue reviewing | `Modules/Ledger/Features/SearchTransactions/NoteworthyEndpoint.cs`; `Domain/Noteworthy.cs` | `features/review` (`ReviewPage`, `SwipeCard`, `ReviewLink` on Home) | `Ingestion/BankConnectionTests` (R59) |
| History | `Modules/Ledger/Features/TransactionHistory`; `Platform/ChangeLog` | `features/transactions/TransactionHistory` | `Ledger/TransactionHistoryTests`, `Platform/ChangeLogTests` |
| Quick add | the Ledger endpoints above | `features/quick-add` (`QuickAddForm`, `CategoryGrid`, `PayeeField`) | — |
| CSV import, saved formats, undo | `Modules/Ingestion/Features/ImportFiles` (`ImportPlanner`), `ImportFormats`, `ManageImports`; `Domain/CsvReader.cs`, `ColumnGuess.cs`, `Descriptions.cs`; Ledger side `Public/LedgerImports.cs` | `features/import` (`ImportDialog` and its steps) | `Ingestion/ImportTests`, `CsvReaderTests`, `ImportParsingTests`; `Ledger/LedgerImportsTests` |
| Inbox: suggestions, confirm, duplicates, merges, transfers | `Modules/Ingestion/Features/Inbox` (`MergeFinder`, `WaitingAgain`, `InboxEndpoints.*.cs` parts); `Domain/Matching.cs`, `MergeMatching.cs`; Ledger side `Public/LedgerInbox.cs` and its `LedgerInbox.*.cs` parts, `LedgerMerges.cs` | `features/inbox` (`InboxDesktop`, `InboxPhone`, `ReviewSheet`, `SwipeRow`, `inboxRows`) | `Ingestion/InboxTests`, `MatchingTests`, `MergeTests`, `TransferImportTests`; `Ledger/LedgerInboxTests`, `TransactionMergeTests`, `TransferConfirmDomainTests` |
| Reports: summary, balances, net worth, usual | `Modules/Reporting/Features/PeriodSummary`, `AccountBalances`, `MonthTrend`; usual in `Modules/Reporting/Public`; the view in `Modules/Ledger/Public/LedgerReportLines.cs` | `features/home` (`HomePage`, `SpendingChart`, `CategorySpending`, `DrillDown`) | `Reporting/ReportTests`, `MonthTrendTests`, `TestLedgerTests` (the test ledger) |
| Spending screen (R65, R66, R74) | `Modules/Reporting/Features/SpendingReport`; weeks, months, years and what they compare with in `Domain/Periods.cs` | `features/spending` (`SpendingPage`, `PeriodStrip`, `NeedsCategory`, `FrequentSpend`, `useSpending`); drawer from `features/home/DrillDown` | `Reporting/SpendingReportTests` |
| Monthly limits (R45) | `Modules/Budgets/Features/CategoryLimits`; `Domain/CategoryLimit.cs`; Ledger side `Public/LedgerCategories.cs` | `features/budgets/useLimits`; shown in `features/home/CategorySpending`, set in `features/settings` | `Budgets/BudgetTests` |
| Budget screens (R67–R69, R75) | `Modules/Budgets/Features/MonthBudget`, `BudgetDetail`, `MonthlyAmounts.cs`; `Domain/BudgetAmount.cs`, `MonthlyBudget.cs`; usual from `Modules/Reporting/Public` | `features/budgets` (`BudgetPage`, `BudgetPhone`, `BudgetDetail`, `BudgetSummary`, `BudgetStatus`, `SpendingHistory`, `AmountDialog`, `useBudget`); cards in `features/home/HomePage` and `features/spending/SpendingPage` | `Budgets/MonthBudgetTests` |
| Recurring (R70–R73) | `Modules/Recurring` (`Domain/RecurringSchedule`, `Features/Items`); Ledger side `Public/LedgerNames.cs` | `features/recurring`; `design/DayStrip`, `DueCard`, `WeekStrip`, `MonthBars`, `MonthGrid` | `Recurring/` |
| Sign-in | `Platform/Auth` | `features/auth` | `Platform/SignInTests` |
| Backups, restore | `Platform/Backups` | `features/settings/DataSection` | `Platform/BackupTests` |
| Export | `Platform/Export` | `features/settings/DataSection` | `Platform/ExportTests` |
| Bank sync (Plaid, Sandbox only so far) | `Modules/Ingestion/Features/BankConnections` (`BankSync`, `PlaidClient`); `PlaidCategories` in `Ingestion/Domain` | `features/settings/BanksSection`, `features/inbox/BankInbox` (review status: `ReviewStatus` in `Ledger/Domain`, `ReviewBar`) | `Ingestion/BankConnectionTests` |
| Live updates between devices | `Platform/Live` | `app/useLiveUpdates` | `Platform/LiveUpdateTests` |
| Database, migrations | `Platform/Database` (`AppDbContext`, `Migrations/`), `Modules/*/Persistence` | — | — |
| Module boundaries | — | — | `Architecture/ModuleBoundaryTests` |
| App shell, routes, API client | `Program.cs`, `Platform/Frontend` | `main.tsx` (routes), `app/` (`AppShell`, `places` for the navigation, `MorePage`, `apiClient`) | — |
| Shared data hooks | — | `features/ledger` (accounts, categories, payees, today) | — |
| Design system | — | `design/` (components, `tokens.css`, `patterns.ts`); the `/design` page is `DesignPage` with one file per section in `design/reference/` | — |
| Generated API contract | `backend/openapi/FinanceTracker.Api.json` (written on build) | `api/schema.ts` (`npm run api`; never edit) | — |

A new feature gets its own folder and a row here, in the same change.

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
- **Tables:** `ImportFormats` holds the saved column layout per account. `ImportBatches` holds one row per file, with `UndoneAt` set when it is undone. `ImportRecords` keeps every row as received, with its outcome (Added, Merged, PossibleDuplicate or AlreadyImported) and the transaction made from it.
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
- **Added by you, no bank match yet:** `/api/transactions/{id}/bank-record` answers FromBank, Waiting (provisional, in an account with imports) or 404.

**What exists now (transfers, step 4):**
- **Confirming as a transfer:** a confirm line carries a category or a transfer account. `LedgerInbox` turns the import into a transfer leg and, for an account tracked by transactions, links a waiting import there with the opposite amount within ±5 days or creates that side as a provisional entry, which the other account's import merges into through step 3.
- **Learning:** a payee keeps a usual category or a usual transfer account, and `Matching` suggests either.
- **Undo:** undoing the confirm, or the import, puts the other side back: a created side is removed and one from the bank goes back to waiting, its record back to Added.

---

## 5. Data conventions
- **Money:** `numeric(19,4)` / `decimal`; never floating point (R27). Each account has a currency (R18).
- **Dates:** a transaction's date is `date` / `DateOnly` (R12). Timestamps are UTC `timestamptz`.
- **IDs:** UUIDs, generated by the client (R19), so create calls can be safely retried.
- **Soft deletes:** a `DeletedAt` column. Queries exclude deleted rows by default.
- **API conventions:** a create sent again with the same id returns the record already made (safe to retry). A broken rule answers 400 with the input at fault (`{"errors": {"name": ["..."]}}`), so a screen can show it next to that field. Enums travel as their names.
- **Change log:** an append-only `ChangeLog` table (entity, id, field, old value, new value, timestamp, source = Manual or Import:batch). It is written in the same database transaction as the change.
- **Invariants are enforced twice:** in domain code, and in PostgreSQL. The database has foreign keys, CHECK constraints, and a deferred constraint trigger requiring the lines to sum to the transaction amount (R02) and transfer pairs to sum to zero (R07). A bug cannot write bad data.

## 6. Reporting
Totals are computed **in SQL** over `numeric`, using category kind (R05). They are never computed by loading rows and summing in C# or JavaScript. Usual (R29) averages those monthly SQL totals in the Reporting module's `Public`. Equity and Inbox-waiting (R32) rows are excluded by shared query helpers, so every report applies the same rules. The shared helper is the `ReportLines` database view, owned by the Ledger and named in `Modules/Ledger/Public`: one row per line that isn't deleted and isn't an import waiting in the Inbox (R32), with its payee, its category kind, where it is ignored (R60), its tags that aren't deleted (R76) and the accounts' saving flags. Ignored lines stay in the view, since balances count them: every total filters with `LedgerReportLines.Counted`, every budget with `Budgeted`. Reporting reads only that view, never the Ledger's tables.

## 7. API and frontend contract
- REST + OpenAPI. The TypeScript client and types are **generated** from the OpenAPI document. The frontend never hand-writes request or response types.
- The flow: building the backend writes `backend/openapi/FinanceTracker.Api.json` (committed, so contract changes show in diffs); `npm run api` turns it into `frontend/src/api/schema.ts`; `frontend/src/app/apiClient.ts` is the one typed client.
- The server is the source of truth. TanStack Query caches it, with optimistic updates for edits. There is no global state library.
- **Live updates** (`Platform/Live`, D258): middleware announces each successful non-GET API call to every other open page over `GET /api/live` (server-sent events), and `app/useLiveUpdates.ts` reloads the queries on screen. `X-Page` names the page that saved, so it isn't told about its own save. A save made outside a request (a background job) must call `LiveUpdates.Announce` itself.

## 8. Operations and security
- **Network:** reachable only over Tailscale, with device approval on. ACLs allow only my devices to reach port 443 on the PC. **Tailscale Funnel is never enabled.** PostgreSQL is never exposed outside Docker.
- **Login:** single user (`Platform/Auth`). The password hash uses ASP.NET Core Identity's hasher. 5 wrong passwords pause sign-in for 15 minutes; attempts are handled one at a time (D104). Cookies are HttpOnly + Secure + SameSite=Strict, 90 days with "Keep me signed in". Every endpoint requires sign-in unless it is marked `AllowAnonymous`. The cookie keys persist (`DataProtection:KeysPath`) so restarts don't sign you out.
- **Secrets:** `.env` in production (gitignored) and user-secrets in development. Future bank-sync tokens are encrypted with ASP.NET Data Protection.
- **Logs:** never contain amounts, descriptions or tokens.
- **Backups** (`Platform/Backups`, D101, D106): daily `pg_dump` at 1:00 PM, plus a catch-up when the PC was off then. Encrypted with AES-256-GCM using `BACKUP_PASSPHRASE`, kept 30 days, in the repo's `backups/` folder on this PC (off-PC copy: X-BAK). A backup also runs automatically before every database migration and before every restore. Restore is the `restore-backup` command; it restores into a side database and swaps it in, all or nothing, only on success, and runs before migrations so it works when one fails (D230). The integration tests make and restore a real backup; a restore in Docker is tested at M2 and after any change to the backup setup.
- **Migrations:** EF Core, forward-only.
- **Background work:** .NET `BackgroundService` (backups now; bank-sync polling later). No job framework until one is needed.
- **Availability:** the app works only while the PC is on. This is accepted.

## 9. Testing
- **Domain unit tests** are named after rules (e.g. `R07_TransfersExcludedFromIncome`).
- **Integration tests** run against real PostgreSQL (Testcontainers), including the database-level invariants. Each class takes `IClassFixture<ApiFixture>` and gets its own copy of one migrated database, so classes run in parallel; tests in one class run one at a time, so split a class that sets the total time (D357). A test that needs totals no other test touches calls `CreateIsolatedAppAsync`, which hands it a running app on a new database (`ReusedApp`); one that stops the app, listens to it or needs its own settings calls `CreateOwnAppAsync` (D369).
- **The test ledger** (`ledger-rules.md` §4) is an end-to-end fixture: its income, expenses, savings rate, balances and net worth must match exactly.
- **An architecture test** enforces the module dependency rule.
- **Frontend tests** (`frontend/tests`, D232) run the app's hooks and helpers against a made-up server, for logic a backend test can't see, such as retries and overlapping saves. What needs a real page (typing, menus, layout) is checked with `scripts/ui-check.mjs`.
