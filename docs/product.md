# Product

**Status:** v1.0 (2026-12-13), reviewed with the owner. Living document: update as decisions are made.

## 1. Goal

**Now:** a budgeting app I actually use every day, instead of my Google Sheet. It must be faster to keep up to date, accurate enough to trust, and pleasant enough that I want to open it.

**Later:** a personal finance platform covering bank sync, net worth, credit cards and investments. The architecture leaves room for these, but they are **not** part of the current goal.

**Constraints**
- One user. Self-hosted on my Windows PC with Docker. Reachable only over Tailscale; available only while the PC is on.
- No cloud AI services. Automation is deterministic and runs locally.
- My data is portable: full export at any time.
- Small, understandable codebase. Changes stay minimal and targeted.

**What success looks like**
- I stop updating the sheet.
- Logging a purchase takes under 10 seconds.
- Month-end totals match my statements.
- I can easily review my spending by category each month (and my budgets, once F-BUD-01 exists).

**v1 account scope:** **one credit card and one checking account**, both tracked by their transactions. Checking brings in payroll income, rent and card payments. Savings and investment accounts are added later. The data model supports all of them from day one (Asset/Liability classes, R01–R08), so adding them is setup, not a redesign.

---

## 2. Feature list (MoSCoW)

MoSCoW applies to the **budgeting release**. Every feature has a stable ID; tests, commits and the decision log refer to it. Don't renumber IDs. To retire a feature, strike it through.

### Must (budgeting v1)
| ID | Feature |
|---|---|
| F-ACC-01 | Accounts: name, type (checking/savings/credit card/cash/Venmo…), Asset/Liability class, institution, currency, "counts as saving" flag (R10), "manual only" flag (R31), archive at zero balance, delete while it has no transactions besides its opening balance; name, last 4, bank, starting balance and date editable (D215); two may share a name when their last 4 digits differ (D248); dragged into any order (D249) |
| F-CAT-01 | Categories, managed in Settings: add, rename, pick an icon, kind (Income/Expense/Transfer/Equity), fixed/flexible flag on Expense categories (R05), archive the ones you don't use (hidden from pickers, history kept), merge (R17) |
| F-PAY-01 | Payees: create, rename, merge, default category |
| F-RUL-01 | Categorization rules made from a transaction (R61–R64): name, amount, direction, account and date conditions; set category, payee name, tags or ignore; change every past match and each arriving charge. Payee bank names and usual category still learn from fixes (D92, R40) |
| F-TXN-06 | Ignore a transaction from the budget or from everything (R60), with an Ignored filter |
| F-TXN-01 | Transactions: create, edit, delete (soft); drag to reorder, even onto another day (R30) |
| F-TXN-03 | Transfers between accounts (linked pairs) |
| F-TXN-04 | Search by payee/description; filter by date, account, category, kind, status; sort by date and amount; efficient loading of long histories. *Desktop is always newest first, and its only sort is by amount from the column header; the phone's Sort sheet also offers Oldest first (D146). No status filter: Transactions only holds confirmed transactions (D184).* |
| F-TXN-05 | Transaction detail panel, including change history |
| F-ADD-01 | Quick add: keyboard-first, today's date by default, last-used account remembered, payee autocomplete fills the category |
| F-IMP-01 | CSV import: upload, preview, column mapping saved per account, sign conversion |
| F-IMP-02 | Duplicate detection with review; uncertain matches are never discarded automatically |
| F-IMP-03 | Undo an import batch |
| F-IMP-04 | Merge provisional manual entries with imported records (R22) |
| F-IMP-05 | Transfer-match suggestions (R23) |
| F-INB-01 | Review inbox: newly imported transactions to confirm or fix |
| F-DSH-01 | Dashboard: income, expenses, left over, saved and savings rate (R10) for a selected month (D233) |
| F-DSH-02 | Dashboard: spending by category, and flexible spending over the last 6 months (income vs. expenses over time: F-RPT-01) |
| F-DSH-03 | Drill-down: click a spending or income number or a category to see its transactions (D235) |
| F-DSH-04 | Dashboard: comparisons with your "usual", fair mid-month (R29); fixed vs. flexible split (R05) |
| F-DSH-06 | Spending screen: income and spending by week, month, year or any range, a donut and the categories with share and change, bills switch, frequent spend, largest purchases, what isn't counted (R65, R66, R74) |
| F-DSH-05 | Dashboard: account balances (checking, card owed), so you don't need the bank app to see where you stand |
| F-PLT-01 | Login (single user) |
| F-PLT-02 | HTTPS over Tailscale; installable on the iPhone home screen (PWA, online-only) |
| F-PLT-03 | Encrypted daily backups, with a tested restore |
| F-PLT-04 | Export all data to CSV and JSON |
| F-PLT-05 | Change log of every edit (what, when, source) |
| F-PLT-06 | Responsive layouts: desktop and phone |
| F-PLT-07 | An edit on one device shows on the other's open page (D258) |

### Should (budgeting v1.x, right after v1)
**Build order:** F-ACC-02 savings account first (D91), then F-BUD-01 budgets → F-RCR-01/02 recurring → F-CMP-01 comparisons → the rest (D48).

| ID | Feature |
|---|---|
| F-ACC-02 | Savings account on Accounts: its own balance, CSV import, "counts as saving" on by default; one tracked by its balance starts with **Track transactions** (R44, D260). **First thing after v1** (D91) |
| F-RCR-01 | Recurring charges and transfers: Upcoming, All and Calendar; type, category, frequency, next amount and date editable (R71, R72). Built. Not built: adding by hand, alerts |
| F-RCR-02 | Recurring and subscription detection from history (R70): listed at once, Not recurring removes one. Built |
| F-BUD-01 | Monthly budgets: a limit per category, shown on Home (R45, D265), and a Budget screen with income, bills, Everything Else, left to spend and left for savings (R67–R69, D306) |
| F-CMP-01 | Spending compared with your own average/median, not just last month |
| F-TAG-01 | Tags across categories (e.g. "Japan trip 2027"), on a charge or a part of a split: filter, rule action, ticked rows, Spending by tag, Settings (R76, R77, D359–D365) |
| F-TXN-02 | Split: divide one transaction across several categories, in the details panel and the phone edit screen (not in Quick add or the Inbox) |
| F-REC-01 | Reconciliation: cleared/reconciled status, statement matching, balance adjustment (Adjust balance built early, D216) |

### Could (budgeting, nice to have)
| ID | Feature |
|---|---|
| F-RPT-01 | Reports tab: year view (category × month grid) for monitoring trends, income vs. expenses over time, year-in-review |
| F-ATT-01 | Receipt attachments |
| F-NTF-01 | Bill reminders and notifications |
| F-ADD-02 | Type-a-sentence Quick add (`12 uber yesterday`, `+60 alex checking`): fixed local rules, no AI; switchable with the form in Settings; groundwork for voice entry (X-VOICE) |
| F-ALR-01 | Spending alerts: a dismissible callout at the top of Home when spending runs high (rules to be worked out later) |
| F-GOL-01 | Savings goals |
| F-SHR-01 | Shared expenses: mark a bill as shared, enter my share, and track what each friend owes me until they pay me back |
| F-SHR-02 | What I owe: track who covered something for me (a meal, a gift) until I pay them back |

### Won't (for now)
- Multi-user or sharing
- Cloud AI services
- Native iOS app
- Public internet exposure
- Raspberry Pi hosting
- Tax preparation
- Moving money or paying bills

### Future backlog (outside the current goal; kept so no idea is lost)
| ID | Idea | Notes |
|---|---|---|
| X-SYNC | Bank sync (Plaid, Chase first; in progress, D277) | Becomes one more ingestion adapter feeding the Review inbox. Compare providers' terms against my banks first. |
| X-NW | Net worth tracking | Accounts already have Asset/Liability classes; adds balance snapshots and a report. Net worth already adds up every account (R35); snapshots let balance-tracked accounts (401k, savings before it's tracked) count, entered by hand or from bank sync. |
| X-ASSET | Assets such as a house or a car | Owned things with a value, with appreciation or depreciation over time. Part of net worth. |
| X-CC | Credit card tracking | Statement balance, due date, utilization. |
| X-INV | Investment and retirement accounts | Holdings, lots, prices, performance. A separate module. |
| X-VOICE | Voice entry: transcription + language parsing | "Spent 12 at Chipotle" → a draft transaction. Must run locally (on-device dictation or a local speech model + a deterministic parser). |
| X-BAK | Copy backups off the PC | OneDrive folder or an external drive. Until then a disk failure loses data and backups together (D179). |
| X-OFF | Offline quick-add | Outbox of entries made while the PC is unreachable. |
| X-FX | Multi-currency with exchange rates | Original-currency fields already exist (R18). |
| X-PI | Raspberry Pi hosting | Same Docker setup on a low-power server. |
| X-SANKEY | Sankey chart | Money flowing from income into spending categories and savings, for a chosen period. A maybe, not promised. |

---

## 3. Milestones

Each milestone ends with something usable or verifiable.

| # | Milestone | Done when |
|---|---|---|
| M0 | Foundation docs | `product.md` and `ledger-rules.md` reviewed and marked v1.0 |
| M1 | Design (**done 2026-12-14**, D98) | Design tokens chosen; mockups of every core screen (desktop + phone) approved |
| M2 | Scaffolding + platform (**done 2026-12-14**, D109) | Repo layout, Docker Compose, API + frontend skeletons, login, HTTPS via Tailscale works on the iPhone, backup + restore tested |
| M3 | Ledger core (**done 2026-12-14**, D118) | Accounts, categories, payees, transactions (split-ready lines), transfers, change log; the test ledger (ledger-rules §4) passes |
| M4 | Transaction UI (**done 2026-12-17**, D172) | Quick add (spending, income and transfers), transaction list, search/filter, detail panel, Accounts screen without import (D119); adding a transaction takes under 10 seconds |
| M5 | Import | CSV mapping profiles, dedupe review, Review inbox, provisional merge, transfer matching, batch undo |
| M6 | Settings | Every Settings section from the approved mockups, desktop and phone: Categories, Payees & auto-categorize, Data & backups (newest backup's time, warning when over 2 days old, D214), Sign-in & security, General, Keyboard shortcuts (D92–D94, D97, D119) |
| M7 | Dashboard | All F-DSH features; one month's totals match my real statements (checked by eye) |
| M8 | Review (**done 2026-12-24**) | Audit the entire application against our docs to ensure that it matches, list anything that doesn't match for review |
| M9 | v1 in daily use | Installed on the iPhone, export works, used daily for 2 weeks, sheet retired |

---

## 4. Screen specs

Each screen has one job, a key figure and one primary action. Mockups are approved before any screen is coded (see `design.md`).

| Screen | Job | Key figure | Primary action | Empty state |
|---|---|---|---|---|
| **Review inbox** | Confirm or fix newly imported transactions | Count waiting for review | Confirm (Confirm all for a group) | "All caught up" + date of last import; before the first one, "Nothing to review yet" |
| **Quick add** | Log a transaction in seconds | — | Save (Enter) | Today's date, last account, cursor in the amount |
| **Transactions** | Find, inspect and edit any transaction | Total of the filtered list | Add transaction | "No transactions yet" + Add account, then Add transaction |
| **Dashboard** | See how this period is going | **Flexible spending** for the period (total shown just below, D70) | Change period | "Nothing to show yet" + Add account, then Import CSV |
| **Spending** | See where a period's money went | Each category's amount and share | Change period | "Nothing to show yet", as on Home |
| **Budget** | See what is left to spend this month | Left to spend, and per day | Open a budget; change an amount; add one | Estimates, or **Set** where there is no full month |
| **Accounts** | See each account's balance and open its transactions | Balance per account | Import a statement (CSV) | "No accounts yet" + Add account |
| **Recurring** | See what repeats and what is coming | Bills due in the next 7 days | Open an item | "Nothing recurring found yet" |
| **Import** | Bring in a CSV safely | Rows to import / duplicates found | Import confirmed rows | Drop zone + supported formats |
| **Settings** | Manage categories, payees, rules, export, backups | — | Context-dependent | Sensible default categories pre-loaded |
| **Login** | Get in quickly on trusted devices | — | Sign in | — |

---

## 5. Starting categories (draft, owner to trim)

A flat list: no groups (D44). Categories can be added, renamed, archived or merged at any time (R17).

| Kind | Categories |
|---|---|
| **Expense** | Rent · Groceries · Restaurants · Shopping · Leisure · Travel · Gifts · Transportation · Subscriptions · Health · Fees & interest · Cash spending · Misc · Paybacks · Utilities · Home · Donations (archived: Personal care · Education · Taxes, D298) |
| **Income** | Paycheck · Rewards · Interest · Other income |
| **Transfer** | Transfer (both accounts known) · Credit card payment · Internal transfer (other account not known, R57) |
| **Equity** *(hidden, app use only)* | Opening balance · Balance adjustment |

Notes:
- *Investments* from the old sheet is not an expense. It becomes a transfer once investment accounts are tracked (R08).
- *Leisure* combines the sheet's *Entertainment* and *Recreation* (D46).
- Money friends send back goes into the expense's own category (R06); *Paybacks* stays in the list for past entries.
- **Fixed** by default: Rent, Subscriptions, Utilities. Every other Expense category starts as flexible (R05); you can change it in Settings.
