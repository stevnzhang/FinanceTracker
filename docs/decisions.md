# Decisions, preferences and lessons

**The project's memory.** Everything the owner has already decided or answered goes here, so no session asks the same question twice.

## How to use this file
- **Before asking the owner a question, check here first.** If it's answered, follow the answer. If an answer seems wrong for the situation, point to the entry and ask whether to revisit it. Don't re-ask from scratch.
- **After the owner answers a product, design, business or technical question, add it here** in the same change: one line with the date, the decision and the reason.
- **Never edit or delete a past entry.** To change one, add a new entry and mark the old one `Superseded by Dxx`.
- Keep entries to one line. Detailed behavior belongs in `ledger-rules.md`, `product.md`, `design.md` or `architecture.md`; link to it.
- IDs are permanent: `D##` for decisions, `L##` for lessons.

---

## 1. Product and business decisions

| # | Date | Decision | Reason | Status |
|---|---|---|---|---|
| D18 | 2026-12-13 | The current goal is **budgeting only**. Net worth, credit cards, investments and bank sync are in the Future backlog | Ship something usable first; the architecture leaves room for the rest | Accepted |
| D19 | 2026-12-13 | The old Google Sheet is reference only; don't design around it or migrate its quirks | The app should be better, not a copy | Accepted |
| D20 | 2026-12-13 | Every feature idea the owner mentions is recorded in `product.md` (MoSCoW or Future backlog) | No idea is lost | Accepted |
| D21 | 2026-12-13 | Bank sync (Plaid or SimpleFIN) is the long-term main data source; until then, CSV import + manual entry | Automatic updates matter more than manual entry on the phone | Accepted |
| D22 | 2026-12-13 | Income = net pay (deposit amount) | Matches bank data; a gross breakdown can come later | Accepted (R10) |
| D23 | 2026-12-13 | Paybacks from friends reduce the original expense | Totals show my real share | Superseded by D77 |
| D24 | 2026-12-13 | Contributions to investment/retirement accounts are transfers and count as saved | Not spending | Accepted (R08) |
| D25 | 2026-12-13 | Cash: no Cash account; an ATM withdrawal = expense in *Cash spending* | I rarely use cash | Accepted (R11) |
| D26 | 2026-12-13 | Cashback and rewards → *Rewards* (Income) | Shows what cards earn me | Accepted (R24) |
| D27 | 2026-12-13 | Monthly category budgets are **Should** (right after v1), not Must | Set limits from a few months of real data | Accepted |
| D28 | 2026-12-13 | Recurring transactions and transfers are **Should** | Next after v1 | Accepted |
| D29 | 2026-12-13 | USD only for now; foreign purchases keep their original amount; FX later | I travel occasionally; not urgent | Accepted (R18) |
| D30 | 2026-12-13 | Hosted on my Windows PC; the app only works while the PC is on. No Raspberry Pi yet | Accepted limitation; zero extra cost | Accepted |
| D31 | 2026-12-13 | Project lives in `C:\Users\Steven\Documents\FinanceTracker` | Owner's choice | Accepted |
| D32 | 2026-12-13 | Keep a full edit history (change log) | Trust and debugging | Accepted (= D14) |
| D41 | 2026-12-13 | v1 tracks **one credit card** only; checking, savings and investments come later | Keep scope small while the model supports every account type | Superseded by D45 |
| D42 | 2026-12-13 | Success includes reviewing spending by category each month (and budgets once they exist) | Owner's definition of success | Accepted |
| D43 | 2026-12-13 | Starting categories: a common-practice default set, including the sheet's categories that still make sense; the owner trims it | Faster setup | Accepted |
| D44 | 2026-12-13 | Categories are a **flat list** (no groups); optional groups can be added later if the list grows | Owner had about 10 categories; groups added complexity without benefit. Supersedes the two-level design | Accepted (R05) |
| D45 | 2026-12-13 | v1 tracks **one credit card + one checking account**; savings and investments come later | Checking provides payroll income (so the dashboard shows income, net and savings rate), rent, and real transfers for card payments | Accepted |
| D46 | 2026-12-13 | *Entertainment* and *Recreation* are combined into one category, *Leisure* | Simpler list | Accepted |
| D47 | 2026-12-13 | The split screen (F-TXN-02) and statement reconciliation (F-REC-01) move from Must to **Should** | Smaller v1; the data model still supports both from day one | Accepted |
| D48 | 2026-12-13 | Should build order: budgets → recurring → comparisons → the rest | Budgets are the core of budgeting, and v1 will have produced real data to set limits from | Accepted |
| D49 | 2026-12-13 | Add **Could** features: shared expenses (F-SHR-01, what friends owe me) and IOUs (F-SHR-02, what I owe others) | Owner often splits meals and gets covered by friends | Accepted |
| D50 | 2026-12-13 | The dashboard headline is **total spending** for the period, not net cash flow | The owner's main goal is reviewing spending | Superseded by D70 |
| D51 | 2026-12-13 | `product.md` reviewed and marked v1.0; next is M1 design | Owner review complete | Accepted |

## 2. Design and UX decisions

| # | Date | Decision | Reason | Status |
|---|---|---|---|---|
| D33 | 2026-12-13 | UI/UX quality is critical: intentional, uncluttered, never generic or "AI-looking" | If it isn't pleasant, it won't be used and the project fails | Accepted |
| D34 | 2026-12-13 | Mockups (desktop + phone) are approved before a screen is coded | Catch design problems before they're built | Accepted |
| D35 | 2026-12-13 | One design system (tokens + components) defined in code; documented in `design.md` | Consistency | Accepted |
| D52 | 2026-12-13 | Visual direction is **"Calm cards"**: light grey page, white cards, one green accent, Inter, medium density. Avoid the dense "precise ledger" look | Best visual hierarchy; approachable for beginners | Accepted |
| D53 | 2026-12-13 | Power-user precision is welcome when it stays quiet: comparisons ("14% less than your usual month"), aligned digits in amounts, small keyboard hints (N, /) | Balance beginners and power users without clutter | Accepted |
| D54 | 2026-12-13 | Dashboard needs an easy month/year picker, and hovering a trend bar shows that month's breakdown (total + top categories) | Owner request | Accepted |
| D55 | 2026-12-13 | Light mode first; all colors come from tokens so dark mode is a later, cheap addition | Avoid doubling design work now | Accepted |
| D56 | 2026-12-13 | **Left over ≠ saved.** Savings rate = transfers into savings/investment accounts ÷ income (R10 updated; test ledger now 8.33 %). The owner may refine this rule later | Money sitting in checking isn't saved | Accepted (R10) |
| D57 | 2026-12-13 | The selected month drives the **whole** Home screen; hovering a bar only previews that month in a card | One period per screen is easier to understand than mixed periods | Accepted |
| D58 | 2026-12-13 | Recent transactions are not on Home; the Transactions tab covers them | Keeps Home focused on spending | Accepted |
| D59 | 2026-12-13 | Navigation: left sidebar with icons + labels, collapsible to icons only; search bar in the page header | Icons give quick recognition; owner preference | Accepted |
| D60 | 2026-12-13 | Home categories are tiles showing amount, vs usual, and budget progress once budgets exist (F-BUD-01) | Owner preference (from mockup A4) | Accepted |
| D61 | 2026-12-13 | Keyboard shortcuts are **not shown on screen**; they're listed in Settings › Keyboard shortcuts (and the `?` key opens that list) | Keeps the UI clean for beginners | Accepted |
| D62 | 2026-12-13 | Comparisons use a fair "usual": prior 6 complete months; the current month is compared up to the same day (R29) | A half-finished month always looks "under" a full one | Accepted (R29) |
| D63 | 2026-12-13 | Expense categories get a **fixed/flexible** flag; Home shows the split under total spending (headline unchanged, D50) | Rent swamps the total; flexible is what choices change | Accepted (R05) |
| D64 | 2026-12-13 | Home shows account balances (F-DSH-05) | Owner doesn't want to open the bank app to see where they stand | Accepted |
| D65 | 2026-12-13 | Home reserves a "Coming up" area for rent, subscriptions and bills; filled once recurring transactions exist (F-RCR-01) | Owner wants to see upcoming costs | Accepted |
| D66 | 2026-12-13 | No "unusual activity" card. Later idea: a dismissible callout when spending runs high (F-ALR-01, Could) | To be designed later | Accepted |
| D67 | 2026-12-13 | Home stays monthly. A year view (category × month grid, like the old sheet) belongs in a separate **Reports** tab (F-RPT-01) | A year doesn't fit Home's month-based layout | Accepted (Could) |
| D68 | 2026-12-13 | Drill-down (F-DSH-03): clicking a tile, bar or number opens a right-hand drawer listing the matching transactions | Matches the drawer pattern in design.md | Accepted |
| D69 | 2026-12-13 | Fixed dashboard layout; no customization | Single user; simpler code | Accepted |
| D70 | 2026-12-13 | The Home headline is **flexible spending** (total minus fixed categories, R05), with the total shown just below it. Supersedes D50 | Rent is ~90% of spending and hides the effect of day-to-day choices; the total stays visible for checking against statements | Accepted |
| D71 | 2026-12-13 | Home (desktop) design approved: mockup A5 on the design canvas. Phone Home (tap instead of hover) to be improved later | Owner review | Accepted |
| D72 | 2026-12-13 | Pay is semi-monthly (5th and 20th), so every month has two paychecks; no 3-paycheck months to handle. Fixed costs may vary (e.g. annual charges) as long as they appear in recurring tracking (F-RCR-01). Importing past months is deferred | Owner answers | Accepted |
| D73 | 2026-12-13 | Paybacks: Zelle arrives in Checking (categorized from the import); Venmo paybacks are entered by hand in a **manual-only Venmo account** (R31). v1 accounts: card + checking + manual-only Venmo (extends D45) | Owner gets paid back on both; manual entry is acceptable | Superseded by D76 |
| D74 | 2026-12-13 | Transactions can be dragged into any order within a day; the order is saved (R30). Moving to another day = editing the date | Owner wants spreadsheet-like control | Accepted (R30) |
| D75 | 2026-12-13 | `ledger-rules.md` reviewed and marked v1.0 | Owner review complete | Accepted |
| D76 | 2026-12-13 | Venmo is not tracked as its own account. Zelle paybacks come through Checking; Venmo, cash and other paybacks are entered by hand in one manual-only **Cash & Venmo** bucket account (R31), balance hidden from Home. Cash-outs to checking are transfers. v1 accounts: card + checking + that bucket. Supersedes D73 | Owner prefers to ignore Venmo; a manual entry still needs an account to live in | Superseded by D77 |
| D77 | 2026-12-13 | Paybacks from friends go into one general **Paybacks** category (Expense kind, reduces total spending), counted when the money reaches Checking: Zelle, Venmo cash-out or cash deposit alike. No Venmo or bucket account in v1; v1 accounts are card + checking (D45 stands). Supersedes D23 and D76 | One simple path for every payback; batch cash-outs need no matching. Trade-off: per-category totals (e.g. Restaurants) show the full bill | Accepted (R06) |
| D78 | 2026-12-13 | Transactions (desktop) design approved: mockup (c3) on the design canvas. Date column on the left; every main cell editable in the row; Details button opens notes, splits and history; labelled filters (Month / Account / Category); Account column hides while Details is open | Owner review | Accepted; date column superseded by D84 |
| D79 | 2026-12-13 | Quick add: the centered form (option a) on desktop and the same form as a bottom sheet on phone. The one-line command bar (option b) becomes a Could (F-ADD-02), to try alongside the form later | Form is clean and obvious; command bar is interesting but clunky for now | Accepted |
| D80 | 2026-12-13 | Typed amounts: cut off past cents (never round), complete decimals to cents on leaving the field, whole dollars allowed without cents (R27) | Owner preference | Accepted (R27) |
| D81 | 2026-12-13 | No "Again?" recent buttons. Instead, an empty Payee field suggests your most frequent payees (last 60 days), and picking one fills its usual category | Recents would often be random; frequent payees are predictable | Accepted |
| D82 | 2026-12-14 | Phone Home: tapping a bar switches the whole screen to that month (no preview card) | The preview repeated what the screen shows after switching | Accepted |
| D83 | 2026-12-14 | Category icons on transaction rows (e.g. shopping bag, utensils, grocery basket; banknote for transfers). Phone Transactions: dates as headers between rows, a chevron on each row, one Filter button, and a fully editable transaction screen with Save. Desktop layout: see D84 | Owner request; less space on phone; rows must look tappable | Accepted |
| D84 | 2026-12-14 | Transactions (desktop) layout is mockup (d): dates as header lines between rows in one table, category icons, more space before the Details button. Editing as in D78 | Day cards (e) left too much whitespace and felt busy; dates between rows match the phone | Accepted |
| D85 | 2026-12-14 | Quick add: the category list follows Spent/Received. Spent shows spending categories; Received shows Income categories first, then spending (refunds, paybacks). Picking an income category or a payee whose usual category is income switches to Received | Income needs manual entry too; keeps the common Spent list short | Accepted |
| D86 | 2026-12-14 | Navigation order everywhere: Home, Transactions, Inbox, Accounts (desktop sidebar matches the phone tabs) | Owner preference; one order on both devices | Accepted |
| D87 | 2026-12-14 | Inbox: unconfirmed imports count on Home right away (R32); changing a category during review saves a rule automatically (R33); a "Confirm all suggested" button. Three layouts prototyped: (A) two groups, (B) one at a time, (C) table | Owner decisions | Accepted; layout in D88 |
| D88 | 2026-12-14 | Inbox layout is (A), desktop and phone: "Needs you" (new payees, possible transfers) above "Looks right" with a Confirm all button. On phone, tapping a row opens a sheet with category buttons. No number-key shortcuts for now | Most items in a normal import are already right; attention goes to the few that need you | Accepted |
| D89 | 2026-12-14 | Category pickers on phone use round icon buttons (no boxes). Phone Inbox: swipe left confirms a suggested item; in the sheet, tapping a category saves at once (tapping the current one keeps it), so there is no separate Confirm button. Phone Transactions uses the same round buttons | Owner preference; fewer steps | Accepted |
| D90 | 2026-12-14 | Accounts layout is (B): net worth and the account list on the left, the selected account on the right. Import CSV sits in the account's header; below the balance, tabs for Recent activity (with an "All transactions" link), Imports and Settings. No last-import line under balances; the statement check waits for F-REC-01 (a Should) | Easier to read than the list version; fewer, better-placed buttons | Accepted |
| D91 | 2026-12-14 | Savings account is left out of v1 screens; it is the first feature after v1 (F-ACC-02). Until then, transfers from Checking to savings still count as Saved (R08), and Accounts shows "After paying your card" instead of net worth. CSV import is desktop-only; the phone shows balances, activity, imports (with undo) and settings | Keep the MVP small; phone imports not needed | Accepted |
| D92 | 2026-12-14 | Settings has no separate Rules screen. Rules are a payee's bank names plus its usual category, managed under "Payees & auto-categorize"; Inbox fixes (R33) update that list. Settings sections: Categories (add, rename, icon, fixed/flexible, archive, merge), Payees & auto-categorize, Data & backups, Sign-in & security, General, Keyboard shortcuts. Layout in D93. | Fewer screens; one place to answer "why did this get that category?". Amount/account conditions can be added to a payee later if needed. | Accepted |
| D93 | 2026-12-14 | Settings layout is (C): a section list on the left that stays in place, and every section on one scrolling page on the right. Clicking a section jumps to it; the list highlights the section you are reading. | Combines the overview of a section list with seeing everything in one scroll. | Accepted |
| D94 | 2026-12-14 | Phone Settings: reached from ⚙ on Accounts; a list of sections, tap one to open it (no keyboard shortcuts on phone). Editing a category opens its own screen with Cancel and Save. A payee's usual category is picked from circle buttons, Spending and Income in separate cards, and saves on tap. Payees show no "set by" history. Merging a category always asks for confirmation in a popup that says what moves (transactions, payees) before anything changes, desktop and phone. | Merging is a big change; everything else stays one tap. | Accepted |
| D95 | 2026-12-14 | Login is password only (single user), with "Keep me signed in on this device" on by default (90 days). 5 wrong tries pause sign-in for 15 minutes. Caps Lock warning, Show/Hide. No email reset: the password is reset with a command on the PC. | Rarely seen on trusted devices; safe without an email service. | Accepted |
| D96 | 2026-12-14 | Transactions has a working Month filter with an "All months" choice (desktop dropdown; phone ‹ › arrows plus a Month row in the Filter sheet). Day headers show the year when it is not the current year. Home's "All categories" link opens Settings › Categories. | Seeing all history in one list; the link goes where its label says. | Accepted |
| D97 | 2026-12-14 | Phone: Settings is a ⚙ at the top right of every tab (Home, Transactions, Inbox, Accounts), replacing "⚙ on Accounts" in D94. Phone Home gets the usual-month and usual-by-today lines on its chart (as on desktop) and an "All" link on Accounts. Phone Inbox drops the "Tap to pick" and "Swipe left" hints and its Import CSV button (import is desktop-only, D91). | Settings was hard to find; the same spot on every tab makes it findable. | Accepted |
| D98 | 2026-12-14 | M1 (Design) is complete. Every core screen is approved, desktop and phone (the "Final draft" page of the design canvas), and the design tokens are recorded in `design.md` §3: "Calm cards" colors, Inter type scale, 4px spacing, radius, elevation and sizes. Light theme only for v1 (D55). | Gives M2 one agreed look to build from; tokens move into code there. | Accepted |

## 3. Technical decisions

| # | Date | Decision | Reason | Status |
|---|---|---|---|---|
| D01 | 2026-12-13 | Modular monolith, no microservices | One user; simplicity | Accepted |
| D02 | 2026-12-13 | Feature folders (vertical slices), not 4-layer Clean Architecture | Changes stay in one folder; less boilerplate; easier targeted changes by AI | Accepted |
| D03 | 2026-12-13 | One ledger per account with linked transfers, not double-entry | Simpler, and enough for personal finance (same as Actual and YNAB) | Accepted |
| D04 | 2026-12-13 | Transactions have lines from day one | Splits without a later migration | Accepted |
| D05 | 2026-12-13 | Category kind drives reports; no transaction type field | Refunds net correctly; no contradictory data | Accepted |
| D06 | 2026-12-13 | Payees are first-class records | Fast entry, deterministic categorization, cleaner reports | Accepted |
| D07 | 2026-12-13 | Accounts have an Asset/Liability class; two balance modes | Net worth later without remodelling | Accepted |
| D08 | 2026-12-13 | A single ingestion pipeline with source adapters | Bank sync becomes an adapter, not a rewrite | Accepted |
| D09 | 2026-12-13 | Invariants enforced in the domain and in PostgreSQL | Financial data must never silently become inconsistent | Accepted |
| D10 | 2026-12-13 | Reports computed in SQL | Precision, speed, one implementation | Accepted |
| D11 | 2026-12-13 | Generated TypeScript API client | The frontend and backend can't drift apart | Accepted |
| D12 | 2026-12-13 | USD only, with original-currency fields | Travel purchases are recorded without an FX system | Accepted |
| D13 | 2026-12-13 | Tailscale-only access + a simple password login; **2FA required before any exposure beyond the tailnet** | Defense in depth without up-front complexity; 2FA judged a hassle for now | Accepted |
| D14 | 2026-12-13 | Append-only change log | Trust and debuggability of imports and sync | Accepted |
| D15 | 2026-12-13 | Online-only PWA for v1; offline entry deferred (X-OFF) | Bank sync will reduce manual entry; offline sync is the most complex part | Accepted |
| D16 | 2026-12-13 | No cloud AI; deterministic local automation | Privacy, predictability | Accepted |
| D17 | 2026-12-13 | Living design reference as a hidden `/design` route, not Storybook | No extra dependency | Accepted |
| D99 | 2026-12-14 | Versions: .NET 10 (LTS), Node 26 (LTS), PostgreSQL 18 | Current long-term support releases; already installed on the PC | Accepted |
| D100 | 2026-12-14 | One `app` container (ASP.NET serves the built frontend and the API) plus `db`; no separate web/reverse-proxy container. The app listens on 127.0.0.1 only; `tailscale serve` provides HTTPS on the tailnet | Fewer moving parts; one address keeps the login cookie simple; Tailscale already does HTTPS | Accepted |
| D101 | 2026-12-14 | Backups run daily at 1:00 PM, and at app start if the last one is over 24 hours old (the PC is often off at night). Encrypted, kept 30 days, in a local folder only for now; an off-PC copy is an open question | The PC is not on overnight; catch-up means a missed day still gets a backup | Accepted |
| D102 | 2026-12-14 | Backend dependencies: **Npgsql.EntityFrameworkCore.PostgreSQL** (EF Core for PostgreSQL); **Microsoft.EntityFrameworkCore.Design** and the **dotnet-ef** local tool (create migrations; build-time only); **Microsoft.AspNetCore.OpenApi** (the OpenAPI document the TS client is generated from, D11). Tests: **xUnit** (+ Microsoft.NET.Test.Sdk, xunit.runner.visualstudio), **Testcontainers.PostgreSql** (real PostgreSQL 18 in Docker), **Microsoft.AspNetCore.Mvc.Testing** (runs the app in tests). EF packages stay on the version Npgsql requires (10.0.15) so only one EF version is loaded. The architecture test scans source files instead of using a library. **Microsoft.Extensions.ApiDescription.Server** writes the OpenAPI document to `backend/openapi/` on every build (no running server needed) | Each replaces code we would otherwise write; all are Microsoft or the standard choice for their job | Accepted |
| D103 | 2026-12-14 | Frontend dependencies. Runs in the browser: **React**, **React Router** (addresses and back button), **TanStack Query** (server data and optimistic updates), **openapi-fetch** (typed API calls), **@fontsource-variable/inter** (Inter served by the app, not Google Fonts). Build-time only: **Vite**, **TypeScript 5.9** (not 7: the client generator needs 5.x), **Tailwind CSS 4** (tokens as classes; the default palette is removed so only tokens exist), **openapi-typescript** (generates `src/api/schema.ts`), **oxlint** (from the Vite template). **shadcn/ui is added with the first component that needs it** (dialog, popover, menu), not before. Icons are the mockups' own SVG paths, no icon library | Each replaces code we would otherwise write and maintain; self-hosting the font keeps every request on the tailnet | Accepted |
| D104 | 2026-12-14 | Sign-in as built (D95): one command, `reset-password`, sets the first password and resets it later (at least 8 characters, typed twice); it also clears a pause and signs out every device. "Sign out on every device" works by raising a session number stored in each cookie. Sign-in attempts are handled one at a time, so the 5-try limit can't be beaten with parallel guesses; that limit is the rate limit, with no separate limiter. "Keep me signed in" off = the cookie ends when the browser closes. After signing in the app goes straight to where you were going (no "Signed in" step). The password hasher is ASP.NET Identity's, which ships with ASP.NET Core (no package) | Matches the approved screens with the least code; one command to remember | Accepted |
| D105 | 2026-12-14 | The API reads and writes numbers only as JSON numbers (strict), never as strings | The generated TypeScript types stay exact (`number`, not `number \| string`), which matters for amounts | Accepted |
| D106 | 2026-12-14 | Backups as built (D101), in `Platform/Backups`: the app runs `pg_dump` (custom format) and encrypts it with AES-256-GCM, the key derived from `BACKUP_PASSPHRASE` in `.env` (PBKDF2-SHA256, built into .NET; no package). Files go to the repo's `backups/` folder (a bind mount, visible in Windows). Due rule: back up when there is no backup since the most recent 1:00 PM (in `TZ` from `.env`), checked every 5 minutes; this covers the daily run and the catch-up. Backups over 30 days old are deleted only after a new one succeeds. Before a migration of an existing database the app backs up, and doesn't start if that fails. Restore is a command, `restore-backup <file>`: it backs up the current data first, restores into a separate database, and swaps it in only when that succeeded. The app image installs `postgresql-client-18` from PostgreSQL's official apt repository (Ubuntu's own is older than the server). Developers need the PostgreSQL 18 command-line tools on Windows so the tests can make and restore real backups | Built-in encryption avoids an extra tool and its key files; restoring into a side database means a failed restore can't wipe current data; a real restore runs in every `dotnet test` | Accepted |

## 4. How the owner likes to work

| # | Date | Preference |
|---|---|---|
| D36 | 2026-12-13 | Changes are minimal, targeted and simple; maintainability and extensibility come first |
| D37 | 2026-12-13 | Explain unfamiliar concepts with concrete examples and trade-offs, then give a recommendation. Don't just list options |
| D38 | 2026-12-13 | Prefer fewer, consolidated documents over many small ones |
| D39 | 2026-12-13 | Never push to Git; commit only when asked (see `CLAUDE.md`) |
| D40 | 2026-12-13 | Follow established practice from existing budgeting apps (Actual, YNAB, Monarch, Copilot) when it helps |
| D107 | 2026-12-14 | `README.md` is my manual: every command and anything I need to know to set up, run, back up and restore the app. Update it in the same change whenever any of that changes, so I don't have to remember |
| D108 | 2026-12-14 | Code comments are concise: ideally one sentence (more only for a complex function), with no ending period or question mark. They never reference the docs (no decision, rule or milestone numbers, sections or file names). Test names may still carry a rule number (`CLAUDE.md` code rule 5) |

---

## 5. Open questions

Each one has the event that forces a decision. When it's answered, move it to a section above as a new `D##` entry.

| Question | Decide when |
|---|---|
| Plaid vs SimpleFIN for bank sync | Starting X-SYNC; compare terms and coverage of my banks first |
| Exchange-rate source | The first non-USD account or manual foreign entry |
| Dedupe and merge date window (±5 days) | After the first few real CSV imports |
| Off-PC copy of backups (OneDrive folder, external drive). Until then a disk failure loses data and backups together | Before the app becomes the only record of real money (M5, CSV import) |
| Adding 2FA (TOTP or passkey) | Before any exposure beyond the tailnet, or if a second person ever gets access |

---

## 6. Lessons learned

When the owner corrects a mistake that could happen again, add a one-line lesson: what to do, and why. If a lesson becomes a permanent rule, move it into `CLAUDE.md` and mark it here as `Moved to CLAUDE.md`.

| # | Date | Lesson |
|---|---|---|
| L01 | 2026-12-13 | Don't let the old Google Sheet shape the design; it's only a reference for what the owner used before (see D19) |
| L02 | 2026-12-13 | Don't propose many separate documents; consolidate (see D38) |
| L03 | 2026-12-14 | Before finishing a change, run `git ls-files --eol -co --exclude-standard` and fix anything that isn't CRLF (except the `.gitattributes` LF exceptions). Files written by tools, or edited without care, can end up LF |
