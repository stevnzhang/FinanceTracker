# Ledger Rules

**Status:** v1.0 (2026-12-13), reviewed with the owner. Changes after this follow the maintenance rule: rule + decision + test in the same change.
**Purpose:** This is the source of truth for how money behaves in this app. Code, tests and reports follow these rules. If code and this document disagree, one of them is a bug.

Rules have stable numbers. Don't renumber them. Mark a retired rule **Retired** and add new rules at the end. Tests reference rules by number (e.g. `R07_TransfersExcludedFromIncome`).

---

## 1. Glossary

| Term | Meaning |
|---|---|
| **Account** | A place money lives or is owed: checking, savings, credit card, Venmo, 401k. Its class is **Asset** or **Liability**. |
| **Transaction-tracked account** | An account whose balance is the sum of its transactions (checking, credit card). |
| **Balance-tracked account** | An account whose balance comes from periodic **balance snapshots** rather than transactions (401k, house, loan). *(Future: net worth module.)* |
| **Transaction** | One movement of money in one account on one date. It has one or more lines. |
| **Line** | A slice of a transaction: one category and one amount. A split transaction has several lines. |
| **Payee** | Who the money went to or came from, as a clean, reusable record ("Trader Joe's", "Employer", "Alex"). Many raw bank descriptions map to one payee. |
| **Category** | What the money was for, from one flat list. Each has a **kind**. (Optional groups may be added later if the list grows.) |
| **Kind** | How a category counts in reports: **Income**, **Expense**, **Transfer** or **Equity**. |
| **Fixed / flexible** | A flag on Expense categories. Fixed = costs your day-to-day choices don't change (rent, subscriptions). Everything else is flexible (R05). |
| **Counts as saving** | A flag on accounts (savings, brokerage, retirement). Money moved into them is *saved* (R10). |
| **Usual** | What you normally spend: the average of the previous 6 complete months, compared fairly mid-month (R29). |
| **Transfer** | Money moving between two of your own accounts. It is recorded as two linked transactions that cancel out. |
| **Equity** | Bookkeeping-only entries (opening balances, balance adjustments). They are never income or spending. |
| **Source data** | What an import or sync delivered, exactly as received. It is never modified. |
| **Provisional** | A manually entered transaction still waiting for a matching imported record. |
| **Pending / Posted** | Bank status: pending can still change; posted is final. |
| **Cleared / Reconciled** | Your status: cleared = confirmed against the bank; reconciled = locked after matching a statement. |
| **Import batch** | All records brought in by one CSV import or sync run, so they can be reviewed or undone together. |
| **Rule (categorization)** | An ordered, deterministic "if description matches X, then payee/category Y" instruction. |

---

## 2. Rules

### Structure
- **R01 — One ledger per account, with linked transfers.** Each account has its own list of transactions. This is not double-entry bookkeeping. The same approach is used by Actual Budget and YNAB.
- **R02 — Transactions have lines.** A transaction belongs to exactly one account and has at least one line. The lines must sum exactly to the transaction amount.
- **R03 — Signs are from the account's point of view.** Positive means money came in or debt went down. Negative means money went out or debt went up. Every source (CSV, bank sync, manual) is converted to this convention on import.
- **R04 — Payees are records.** A raw description maps to a payee, and a payee can carry a default category.

### Classification
- **R05 — Categories are a flat list with a kind.** Each category (e.g. *Groceries*) has a kind: Income, Expense, Transfer or Equity. **Reports use only the kind**, never the sign of the amount, and transactions have no separate "type" field. An Expense category can be marked **fixed** (rent, subscriptions: costs that don't change with day-to-day choices); every other Expense category is **flexible**. The flag only splits reports (fixed vs. flexible spending); it never changes totals.
- **R06 — Spending nets.** Spending in a category = −(sum of its lines). Refunds and returns go into the original category and reduce its spending. **Paybacks from friends** (Zelle, a Venmo cash-out, a cash deposit) go into the expense's own category, so they lower it the same way. A payback is counted when the money reaches a tracked account (R11). A category can net positive in a period; it is shown as-is.
- **R07 — Transfers.** A transfer is two transactions, one in each account. They share a `TransferGroupId`, are equal and opposite, and are excluded from income and expense. **A credit card payment is a transfer.**
- **R08 — Contributions are saving.** Money sent to a balance-tracked or untracked account (401k, IRA, brokerage) is a transfer, not an expense. It counts as saved.
- **R09 — Payment apps are not categories.** Venmo and Zelle are accounts (if they hold a balance) or just the channel money moved through. Their money is categorized by what it was for.
- **R10 — Income, left over and savings rate.** Income means net pay, i.e. what was deposited. **Left over** = income − expenses (net cash flow). **Saved** = net transfers into accounts marked *counts as saving* (savings, brokerage, retirement; see R08) in the period, computed as in R34. **Savings rate** = saved / income. Left over and saved are different numbers: money left in checking is not saved. If income is 0, the savings rate is shown as "—". *(D56: this definition may be refined later.)*
- **R11 — Cash.** With a Cash account, an ATM withdrawal is a transfer to it (R07) and what you pay in cash is spending from it. Its balance may go below zero, since you may spend cash you had before the account existed. Without one, an ATM withdrawal is an expense in *Cash spending*, and cash you receive is recorded only when you deposit it. *(D220)*

### Time and state
- **R12 — Transaction date.** The date is when the transaction happened, stored as a calendar date with no time or time zone (`DateOnly` / `date`). Months are assigned by this date.
- **R13 — Pending.** Pending charges from a connected bank show in Transactions and count nowhere; see R47.
- **R14 — Cleared → Reconciled** (not built; F-REC-01)**.** Matching a statement balance reconciles the transactions it covers. Reconciled transactions are locked; editing one requires an explicit unlock.

### Data integrity
- **R15 — Source data is immutable.** The original description, amount, date and raw record are kept exactly as received. Your edits are stored in separate fields.
- **R16 — Category priority.** A rule of yours (R61–R64) > what you taught the payee (its usual category, R33, R40) > the bank's category (R55). A choice made by hand stands until a rule is saved that matches that charge (R63); a later sync never changes it (R64). Payee bank names are not rules: the longest one that matches wins (R40).
- **R17 — Archive, don't delete.** Categories and payees are archived or merged, never deleted. Merging moves all their lines to the surviving record. Using an archived payee's name again brings that payee back, with its usual category unless another is given. An archived category isn't suggested, but stays its payees' usual one, so restoring it puts everything back. *(D226, D229)*
- **R18 — Currency.** Every account has a currency (USD for now). A transaction's amount is always in its account's currency. Two optional fields, `OriginalAmount` and `OriginalCurrency`, record a foreign purchase. An exchange-rate table is added only when a non-USD account or manual foreign entry needs it.
- **R19 — Record conventions.** Every record has a client-generated UUID, `CreatedAt`, `UpdatedAt` and a soft delete (`DeletedAt`). Imported records also carry their import batch ID. Every change is written to the change log in the same database transaction (see architecture).
- **R20 — Opening balance.** Each transaction-tracked account starts with one *Opening balance* transaction (Equity kind). Equity is excluded from income, expenses and savings rate.
- **R21 — Balance adjustment.** If a statement still doesn't match after review, an explicit *Balance adjustment* transaction (Equity kind) closes the gap. Balances are never silently edited. You type the real balance (on a liability, what you owe, stored negative, R03); the adjustment is the typed balance minus the balance as of today (later-dated transactions excluded), dated today in the app's time zone. A difference of 0 is refused, as is an account tracked by its balance or archived. Example: Checking shows 5,520.00 today and you type 5,507.60 → a −12.40 adjustment dated today. *(D216)*
- **R22 — Provisional entries merge.** A manual entry is provisional until an imported record matches it: same account, same amount, date within ±5 days. The match **merges** them into one transaction. It keeps your payee, category and notes, plus the imported source data, date and amount: where the amounts differ (a tip added later), the bank's amount wins. Merging teaches your payee the record's bank name, as confirming does (R33). It never creates a duplicate. If more than one record could match, the app asks you. **Every manual entry in an account you import into is provisional** (manual-only accounts excepted, R31; so are opening balances and balance adjustments, which no bank sends: after a missing purchase is imported, delete the adjustment made for it, D228), the sides of transfers included: a card payment you entered merges with the card file's payment and stays a transfer. An imported record from the same payee within ±5 days but with a different amount (a tip added later) is not merged on its own: the Inbox's Possible duplicates offers *Merge* or *Keep both*. An entry that is never matched stays as it is and counts as usual. *(D176)*
- **R23 — Transfer matching.** An import becomes a transfer only when you confirm it as one: in the Inbox you pick one of your accounts instead of a category, or its payee's bank name already points to one (R42). Money out goes to that account, money in comes from it. For an account tracked by transactions, the transfer links to a waiting import there with the equal and opposite amount and a date within ±5 days; with none, that account's side is created on the same date as a provisional entry (R22), which its own import later merges into. An account tracked by its balance has only this side (R34). Nothing is linked without your confirm, except a card payment between connected accounts (R56). Example: Visa `PAYMENT THANK YOU` +200.00 confirmed as a transfer from Checking creates Checking −200.00 waiting for its bank; Checking's `CHASE CREDIT CRD AUTOPAY` −200.00 then merges into it. *(D210)*
- **R24 — Card items.** Interest and fees → *Fees & interest* (Expense). Interest earned → *Interest* (Income). Cashback and rewards → *Rewards* (Income).
- **R25 — Transfer or categorized, never both.** A transaction is either a transfer or a categorized transaction. A transfer is never split with category lines.
- **R26 — Closing an account.** An account can be archived only when its balance is zero. Its history stays in reports. Imports still waiting for review in it are removed, and come back if the account is restored. While it is archived nothing in it changes: undoing an import or a confirm that would touch it is refused. *(D227)*
- **R27 — Precision.** Amounts are stored as `numeric(19,4)` in PostgreSQL and `decimal` in C#. They are never floating point and are rounded only for display. Entered and imported amounts must fit the currency's minor units (2 decimal places for USD). **Typing an amount:** digits past the cents are cut off, never rounded (6.555 → 6.55); a decimal is completed to cents when you leave the field (6.5 → 6.50); a whole-dollar amount can be typed without cents (6 is saved as 6.00). Amounts are always *displayed* with cents ($6.00).
- **R28 — "Today".** Manual entries use your configured time zone to decide today's date.
- **R29 — "Usual" (fair comparisons).** *Usual* for a month or category = the average of the **previous 6 complete months** (fewer if less history exists; none → no comparison is shown). For the **current, unfinished month**, compare against the usual spending **up to the same day of the month** (day clamped to the month's length), never against full months. A month is complete only if the ledger starts on or before its 1st day (the earliest date in any account): with a first transaction on Oct 12, October is left out and November counts. A month with no spending in a category counts as 0 in that category's average. On Home, the six months shown together share one usual, that of the newest of them, so the dashed line, the percent and the category bars agree whichever month is chosen. No percent is shown when usual is zero or less. A **fixed** category is always compared with whole months, even in the current one, since it posts once a month on a day that can shift. Nothing dated after today counts in the current month. Example: on Jan 28, January's spending so far is compared with the average of what was spent from the 1st to the 28th in each of the previous 6 months.
- **R30 — Order within a day.** Transactions are ordered by date. Within the same date, you can drag them into any order (like rows in a spreadsheet); new ones go to the end of their day. The order is saved and decides the running balance within that day. Dragging a transaction onto another day changes its date and puts it exactly where it was dropped; changing its date by editing puts it at the end of the new day. A transfer dragged to another day, or given another date, moves as one: both sides take the new date and stay next to each other, and a transaction dropped next to either side goes before or after both. Two banks can post one transfer on different days (R23), and each side then **keeps its own date**: editing anything but the date leaves both dates alone, dragging one side within its day leaves the other where it is, dropping one side next to the other joins it on that day, and Undo or restoring a deleted transfer puts each side back on its own day. Example: Checking −300 on Mar 10 and Visa +300 on Mar 12; adding a note changes neither date; dragging it to Mar 20 moves both, and Undo brings back Mar 10 and Mar 12. Opening balances, balance adjustments and transactions in an archived account can't be dragged to another day. Display sorting (by amount, payee…) never changes the saved order. **There is one order per day across all accounts** (D114), so every screen shows the same order and each account's running balance follows it. Dragging in a list filtered to one account puts the transaction just before (or after) the one it is dropped next to; the hidden rows keep their places. Example: T1 Visa, T2 Checking, T3 Checking, T4 Visa; filtered to Visa, dropping T4 above T1 gives T4, T1, T2, T3 in the all-accounts list.
- **R31 — Manual-only accounts.** An account can be marked *manual only* (no imports). Entries in it are final, never provisional (R22 doesn't apply). Money moved between it and a tracked account is a normal transfer (R07). v1 has no such account (D77); the flag exists for later (e.g. tracking cash).
- **R32 — Imports count once confirmed.** An imported transaction waiting in the Inbox from a file counts in no total (Home, reports, account balances) and is left out of the Transactions list until you confirm it; possible duplicates (R39) count once you keep them. Right after an import, an account's balance can differ from the bank's until you confirm. A record that merges with your own entry (R22) does not wait: the entry was already yours and keeps counting. A transaction needs a category to be confirmed. A connected bank's charges count without waiting (R51). **Only imports can be uncategorized** (D117), and only until you review them: a transaction you enter or edit yourself always has a category on every line; the form fills in the payee's usual category, or *Misc* when there is none. Example: a Visa import of Spotify −11.99 and Amazon −24.10 leaves Home's spending unchanged; Confirm all adds 36.09. *(D182, D184)*
- **R33 — Learning from fixes.** If you change a category while reviewing in the Inbox, the app saves a rule: this payee → that category. The rule applies to future imports and to other unconfirmed transactions from the same payee. It never changes confirmed transactions or a manual choice (R16). The transaction itself is then saved like any other. In practice the rule is the payee's **usual category**: confirming an Inbox item sets it to the confirmed category, and saves the record's bank name on the payee. A row you **left out** of its payee's link is an exception, so confirming it teaches nothing: its payee's other imports keep waiting for their own category. Undoing the confirmation puts both back. A **note** typed while reviewing is saved on that row only, never on the rows linked to it; a transfer's note goes on both sides, a side with its own note keeping it. Undoing keeps it on the waiting row *(D257)*.
- **R34 — Transfers record the other account.** Every transfer transaction records the account on the other side. When both accounts are transaction-tracked, the transfer is two linked transactions (R07). When the other account isn't (a balance-tracked account such as a 401k, or a savings account not tracked yet), only the tracked side exists. **Saved** (R10) = money moved from accounts that don't count as saving into accounts that do, minus money moved back out: −(sum of transfer transactions in non-saving accounts whose other account counts as saving). Moves between two saving accounts don't count. Example: Checking → Savings −500.00 is 500.00 saved, whether or not Savings has its own transactions.
- **R35 — Net worth adds up every account.** Net worth on a date = the sum of every account's balance at the end of that date, archived ones included. Liabilities count as negative, as their signs already say (R03). A transaction-tracked account's balance is the sum of its transactions, opening balance included; while a bank is connected it is the bank's number instead (R52). A balance-tracked account's balance is its latest balance snapshot on or before that date; until it has one (snapshots come with net worth tracking, X-NW), it adds nothing. Example: Checking 5,520.00 + Savings 5,500.00 + Visa −151.90 = 10,868.10.
- **R36 — Balance, owed and after paying your card.** The Accounts summary shows three totals on a date, each built from R35's account balances. **Balance** = the sum of every asset account's balance; an overdrawn checking account lowers it. **Owed** = what liability accounts owe, shown as a positive amount: −(sum of liability balances). **After paying your card** = Balance − Owed, which is net worth (R35). Money owed lowers After paying your card but leaves Balance alone. Example: Checking 5,520.00 + Savings 5,500.00 = Balance 11,020.00; Visa −151.90 = Owed 151.90; After paying your card 10,868.10.
- **R37 — Totals of a filtered list.** The Transactions list shows a count, Spent and Income for whatever its filters and search show. **The count** includes every transaction shown, with a transfer pair counted once. **Spent** is the sum of the spending lines shown, with refunds and paybacks lowering it (R06). **Income** is the sum of the income lines shown. Transfers and opening balances are counted but add nothing to either total. With a category filter, only lines in that category count; with a type filter (Spending, Income, Transfers), only lines of that type. The Ignored type shows spending ignored from everything, which adds nothing to Spent. Example (January 2027, all accounts): 12 transactions · Spent 1,981.90 · Income 6,000.00; Visa only: 6 · Spent 201.90 · Income 0.00.
- **R38 — Undoing a delete.** Undo after a delete restores the same transaction: the same ID, the lines it had when it was deleted (lines removed by an earlier edit stay removed) and, for a transfer, every side deleted with it. It goes back to its old place in its day: just before the transaction that came after it. It counts again in every balance and total right away. A restore is refused while the account is archived (R26) or tracked by its balance, and an opening balance is never restored as a transaction (it belongs to the account, R20). Restoring something that isn't deleted changes nothing. Example: Bistro −42.10 between two other Jan 10 entries is deleted, then undone: it is back between them and the Visa balance drops by 42.10 again.
- **R39 — Duplicate imports.** An imported record with the same account, date and amount as one already imported (and not undone) is a duplicate. It is **skipped** when its description cleans to the same text (R40); otherwise, even with the same payee, it is a **possible duplicate**: it is imported, tagged in the check step, and waits in the Inbox's Possible duplicates section beside the transaction it may repeat, where **Keep both** keeps it and **Remove** deletes it. Nothing is skipped without being shown. Identical records are counted, not collapsed: two identical coffees in one file both come in, and a file holding one that was already imported adds only the other. Imports run one at a time, so a file sent twice at once comes in once. Matching a manual entry is not a duplicate; it merges (R22). Example: `TRADER JOE S #552 SF` −45.20 on Jan 28 already imported → skipped; `TRADER JOE S #118 SF` −45.20 on Jan 28 → skipped (store numbers are dropped); `TRADER JOES 552` −45.20 on Jan 28 → possible duplicate (the text differs); `FARMERS MKT` −45.20 on Jan 28 → possible duplicate. *(D174, D183)*
- **R40 — Payees from bank descriptions.** Characters the bank garbled are repaired first: web codes are read (`D&amp;PCAFE` → `D&PCAFE`), a `?` between two letters was an apostrophe (`L?INDUSTRIE` → `L'INDUSTRIE`) and a `?` on its own is dropped; the row as received is kept. The description is then **cleaned**: upper case, checkout prefixes (`SQ *`, `TST*`, `SP `) and reference tails (`WEB ID: …`, `PPD ID: …`, `transaction#: …`) removed, store numbers and extra spaces dropped. The bank name also leaves out how the card was used (`Sig Pur`, `Pin Purchase`, `PURCHASE-SIG`). The last 4 digits of an account stay (`SAV ...5139`, `ending in 5500`), in the bank name too, so transfers with two accounts are two payees, each learning its own account. So does a phone number a payment went to or came from (`Zelle payment to 5550100123`). A payment that names nobody (`ZELLE PAYMENT TO`) teaches no bank name, since it would match every such payment. If the cleaned text contains a **bank name** saved on a payee, that payee is used, the longest bank name winning; this is a **sure** match. The bank name saved is the cleaned text up to its first `*`, without words that hold a digit (`AMZN MKTP US*7Q1` → `AMZN MKTP US`), and it must appear on word boundaries (`UBER` doesn't match `UBEREATS`). Otherwise the payee is a guess: one whose name, in letters and digits only, starts the cleaned text, or a new payee named from the cleaned text in title case. An import goes to the Inbox's *Looks right* only with a sure payee that has a usual category (or a transfer, R42); anything else goes to *Needs you*, where the payee can be renamed and a category picked. Confirming or fixing it saves the bank name on the payee (R33), so the next one is sure. Category priority stays as in R16. Example: `SQ *BLUE BOTTLE COFFEE 0423` cleans to `BLUE BOTTLE COFFEE`; with no payee it becomes a new payee *Blue Bottle Coffee* in Needs you. *(D175)*
- **R41 — Undoing an import.** Undoing an import batch removes every transaction it added, including any edits made to them since. An entry it merged into goes back to being your own provisional entry (your payee, category, notes and date). A transfer linked from one of its records is unlinked; the other side goes back to the Inbox. Undone records no longer count as already imported (R39), so the file can be imported again. Example: undoing a Visa import of 6 records where one merged with your Blue Bottle entry removes 5 transactions and leaves Blue Bottle −6.50 as you entered it. *(D177)*
- **R42 — Transfers from bank names.** A payee's bank name can point to a transfer to or from another of your accounts instead of a category: one tracked by its balance (an investment account, savings not tracked yet) or one tracked by transactions (the card a checking payment pays off, R23). A payee has a usual category or a usual account, never both. An imported record matching it becomes that transfer (R34), never spending or income. The first time, you choose it in the Inbox. Example: `ROBINHOOD DEBITS` −1,000.00 in Checking → transfer to Robinhood: 1,000.00 saved if Robinhood counts as saving; `Online Transfer from SAV` +920.00 → transfer from Savings: −920.00 saved. *(D178)*
- **R43 — Starting before your history.** When an account tracked by transactions starts after its oldest confirmed transaction (waiting and deleted ones don't count; transfers do), one tap moves its opening balance to the day before that oldest transaction and lowers it by the sum of the confirmed transactions dated before the old start. Today's balance stays what you entered when you created the account. It is refused when nothing confirmed lies before the start, or the account is tracked by its balance or archived. Tapping again after more old history is confirmed repeats it correctly, since only what lies before the current start is subtracted. Example: E11. *(D217)*
- **R44 — Starting to track an account by its transactions.** When an account switches from balance to transaction tracking, every confirmed, undeleted transfer with it (R34), whatever its date and even from an archived account, gets this account's side: same date, opposite amount, same note, right after the other side in its day, as a provisional entry (R22) its bank's record later merges into. An import still waiting gets it when confirmed (R23). The starting balance entered is the account's balance at the end of the starting date, so the opening balance is that less the added sides dated up to then, and when any is dated earlier the start moves to the day before the oldest, as in R43. Saved, income, spending and savings rate don't change. A transfer deleted before the switch gets its side when restored (R38). Undoing an earlier confirm or import removes an added side, or returns it to the Inbox if a bank record has merged into it. Transactions imported later and dated after the start add to that balance, so the starting date must come before the first one that will be imported. The switch can't be reversed once the account has transactions. Example: Savings entered as 1,000.00 on Apr 1 with transfers in of 500.00 on Mar 5 and 25.00 on Apr 9 → starts Mar 4 at 500.00; 1,000.00 on Apr 1 and 1,025.00 on Apr 9. *(D261, D262)*
- **R45 — Monthly limits.** An Expense category, fixed or flexible, can have one monthly limit above zero, in whole cents. A limit applies from the month it is set until it is changed or removed; earlier months keep the limit they had, so a change never rewrites the past, and changes always take effect from the current month (R28). **Spent** is that category's net spending in the month (R06), counted as reports count it (transfers, equity and waiting imports excluded; on the current month, up to today). **Left** = limit − spent; below zero it is **over**. Nothing carries into the next month. A merged category's limit is ignored and the survivor keeps its own (R17); an archived category's limit shows only in months with spending. Example: a Restaurants limit of 200.00 set in January with 212.50 spent is 12.50 over; February starts at 200.00 again; raising it to 250.00 in February leaves January at 200.00.
- **R47 — Pending charges.** A connected bank's pending charge is listed at the top of Transactions, read-only, and counts nowhere: not on Home, in reports, balances or the list's totals. When it posts, the posted charge replaces it and counts (R51). Only a bank account matched with one of yours syncs. *(D292)*
- **R48 — The bank changes a posted charge.** Its new date and amount win; payee, category and notes stay; a transfer keeps its date. A new amount for a split or transfer can't be applied by itself, so it is listed in the Inbox under "Changed by your bank" with Keep and Delete. A charge the bank removes goes by itself, reviewed or not, even when it had merged with an entry of yours; the side the app made for its transfer goes with it, and a side that has its own bank record goes back to the Inbox. In an archived account it stays. *(D292)*
- **R49 — Synced rows.** Amounts are taken to the cent. The date is the purchase date when Plaid gives it, else the posting date (R12). Plaid's positive amount is money out, so it is negated (R03). A synced row is added once by the bank's own id, so two identical coffees both count; against rows imported from a file, R39 applies.
- **R50 — Accounts from a bank.** A connected bank's checking, savings or card account is matched with your open, transaction-tracked account that has the same last 4 digits (owed like a card or not), when exactly one does; otherwise one is created. Investments and loans are left out. A new account's starting balance is the bank's balance (negated for a card) less every posted synced row, dated the day before the oldest, so it equals the bank once they all count; after that the bank's number is shown as it is (R52). A matched account that already has transactions takes only rows dated after its newest. You can change a match, or set it to Not synced, and the app won't choose again.
- **R51 — Synced charges count at once.** A posted charge gets its payee and category (R55) and counts as soon as it syncs. Spending with no category counts as Uncategorized and is also in the Inbox until you pick one. Three kinds wait in the Inbox uncounted: what may be one of your own entries or a repeat (R22, R39), a transfer that isn't clearly between your own accounts, until you name it once (R42, R57), and money in with no category. A row whose bank text matches none of your payees uses the bank's merchant name, when it sends one, to find or name the payee. Example: a $6.50 coffee and a $9.00 charge without a category make January's spending 15.50 at once; a $50.00 card payment counts but is not spending. *(D289)*
- **R52 — The bank's balance is the balance.** While a bank is connected, its account shows the number the bank gave at the last sync (negated for a card) everywhere a balance shows, whatever its transactions add up to. For a past date it is that number less every counted transaction dated after it. It can't be adjusted by hand. Disconnected, the balance is the sum of its transactions again. Example: bank 90.00, transactions 100.00: the account shows 90.00; yesterday, before a 6.50 coffee today, it was 96.50. *(D288)*
- **R53 — Disconnecting a bank.** The app's access is ended at Plaid first; if Plaid refuses, the bank stays connected. Your accounts, transactions and imports waiting in the Inbox stay; its pending charges go, and its balance is the sum of its transactions again (R52). Connecting it again matches the same accounts and takes only newer rows (R50).
- **R54 — The bank's amount and date are locked.** The amount and date of a connected bank's charge can't be changed, by editing, dragging to another day or as a transfer's side. Payee, category, notes and splits stay yours, and dragging within its day works. Your own entries and file imports stay editable. *(D291)*
- **R55 — Category of a synced charge.** What you taught the payee wins: its usual category, or its usual transfer account (R42). Otherwise the category Plaid sends is matched to one of yours by name (`PlaidCategories`); a renamed or archived one finds nothing. Otherwise it is Uncategorized (R51). A category or payee you change on a bank's charge in Transactions is remembered for its next ones, as in the Inbox (R33); a category taken from Plaid teaches nothing. Undoing to Uncategorized takes the category back off the payee. Example: Plaid says a Starbucks is Restaurants; you change it to Gifts; the next one is Gifts. *(D293)*
- **R56 — Card payments match by themselves.** Money out of a connected account that the bank calls a transfer or card payment, and the same amount arriving on one of your cards within ±5 days, become a transfer (R07) without asking, also across two banks. Until both sides have posted, the first is filed as one side only (R57), or waits in the Inbox if it is unclear. If either side could belong to another payment, already has a category or a usual account (R55), or may be an entry of yours (R22), nothing is matched this way. The match teaches the payee no usual account. Example: checking −50.00 on Jan 5 and Visa +50.00 on Jan 7 are one payment; two −50.00 payments and one +50.00 are not matched. *(D295)*
- **R57 — Transfers without a known other side.** Two categories, **Credit card payment** and **Internal transfer**, are neither spending nor income and don't say which account the other side is in. A synced charge gets one by itself when the bank clearly labels it: a card payment or "other" loan payment (some card autopays arrive as that), or a transfer between accounts, to or from savings, or to or from investments. Zelle, QuickPay, Venmo, Cash App, PayPal, Apple Cash, wires, deposits and "other" transfers wait in the Inbox (R51), as they may be real spending or income. What you taught the payee still wins (R55), and you can pick another category. It adds nothing to Saved, which needs both accounts. A payment to a card you haven't connected is not spending unless you give it a spending category. Example: "ONLINE MOVE" −50.00 labeled as an account transfer is filed as Internal transfer: spending 0.00; "ZELLE PAYMENT TO ALEX" −50.00 waits. *(D297)*
- **R58 — Review status.** Every transaction is Unreviewed, Reviewed or Skipped (left for later). It changes no total, balance or report. What a bank sync files by itself starts Unreviewed; your own entries, and imports you confirm, are Reviewed. Changing a payee or category marks it Reviewed; going back to Uncategorized, or to the Inbox, marks it Unreviewed. A transfer's two sides always share one status, and a side you already looked at settles the one that arrives later. Example: a coffee the bank posts is Unreviewed; you change it to Gifts and it is Reviewed; spending is the same before and after marking. *(D299)*
- **R59 — Noteworthy charges.** The review cards start with the unreviewed transactions of the last 14 days, today included, that stand out, newest first: no category; a payday (an income category with the Paycheck icon); Zelle in the payee or bank text; spending of $100 or more at a payee you had not spent at before; or spending of $100 or more that is over twice what you usually spend there, the median of the earlier charges. Transfers between your accounts, opening balances and adjustments never stand out. It changes no total. Example: a shop where you spent 60.00, 80.00 and 140.00 has a usual of 80.00, so 160.01 stands out and 160.00 does not; rent of 900.00 every month does not. *(D290, D300)*
- **R60 — Ignored charges.** A transaction can be ignored from the **budget** (left out of budgets and limits, still spending or income everywhere else) or from **everything** (also left out of income, spending, category totals, the trend, usual, and the Transactions list's Spent and Income). It always stays in the list, in its count and in every balance. The whole transaction is ignored, never one split line. A transfer can't be ignored, and an ignored charge that becomes a transfer stops being ignored. Example: groceries of 10.00, 20.00 ignored from the budget and 40.00 ignored from everything make 10.00 against the limit, 30.00 of spending, and lower the balance by 70.00. *(D303)*
- **R61 — Rule matching.** All of a rule's conditions must hold, and it needs a name or an amount. The **name** contains the keyword or exactly matches it, ignoring case, in the bank's text or the payee's name; `%` and `_` are plain characters. The **amount**, without sign and in whole cents, equals a value, is less or greater than it, or is between two values, both included. Optional: the **direction** (spent or received); the **account**; the date is **after** a given day (that day not included). Transfers, opening balances and adjustments never match, nor does anything in an archived account. Example: charges of 60.00 and 125.00 are both between 60.00 and 125.00; neither is less than 60.00.
- **R62 — Rule effect.** A rule sets at least one of category, payee name and ignore level (R60). The category part skips split transactions; the other parts still apply. A merged category or payee is followed by the rule; an archived category makes the rule need attention and set no category.
- **R63 — Past charges.** Saving a new or edited rule changes **every** past match at once, reviewed ones included. The count of transactions that would change is shown first, and a new rule needs at least one match. Deleting a rule leaves charges as they are. A rule does not change review status and teaches the payee nothing.
- **R64 — Arriving charges.** A rule runs once, when a charge arrives from the bank or a file; later changes by hand stay. When two rules set the same thing, the newest wins. A charge that looks like a transfer (R42, R56, R57) is settled as a transfer and no rule applies to it. A rule-filed charge teaches the payee nothing.
- **R65 — Spending report.** **Bills** are the net spending in Fixed cost categories, **spending** is the rest, and **saved** is R10's figure, so income and bills plus spending match Home. A category's share is of what the shown categories with net spending add up to, so shares add up to 100% and including bills or not changes them; a category that nets to zero or less has no share and doesn't change the others'. Example: groceries 60.00, travel 40.00 and 30.00 back in shopping are 60% and 40%, while the total is 70.00. The period is a calendar week from Sunday to Saturday, a month or a year, the one still running ending today, or two picked dates. A change compares with the period just before: a finished one with the whole period before it, the current one with the period before up to the same day. Picked dates have no change. No percent when the earlier amount is zero or less. The total shown compares the same way, with or without bills like the total itself. Example: restaurants of 60.00 from Feb 1 to today, Feb 10, against 40.00 from Jan 1 to Jan 10 is 50% more; this year up to Feb 10 compares with last year up to Feb 10. Each small bar pair is a period's income and all its spending, bills included, whatever the Include bills switch says, so it matches Income and Total spend under it.
- **R66 — Largest purchases.** The three largest single spending transactions of the period. Refunds, transfers and anything ignored from everything don't count, bills follow the Include bills switch, and a split counts its spending lines together.
- **R70 — Detecting recurring charges.** Charges are grouped by payee, account and direction; a linked transfer by its two accounts. A group is recurring once 3 charges in a row are evenly spaced: weekly (±1 day), every 2 weeks (±2), monthly (same day ±4) or quarterly (±7); yearly takes 2 (±10). In a flexible category their amounts must also be within 20% of their median, so weekly groceries don't count. Uncounted charges and those ignored from everything are left out. Example: rent on Jan 2, Feb 2 and Mar 2 is monthly. *(D309)*
- **R71 — What comes next.** The next date is one period after the last payment, on the usual day of the month (the 31st becomes a shorter month's last day); the next amount is the last one. Both can be edited: an amount stays until changed, a date until the next payment. Example: Jan 31, Feb 28 expect Mar 31. *(D340)*
- **R72 — Paid and inactive.** A later charge on the schedule, skipped periods included, pays the item; an item whose expected date is a whole period past is inactive until one does, or until you mark it active, which expects it on its next usual day from today. Any other charge of the group is ignored, but in a flexible category it (or an amount more than 20% off) ends the pattern until 3 are even again. Example: Jan 15, Feb 15, Mar 15, nothing in April: inactive from May 16, active again with a charge on May 15 or 16. *(D341)*
- **R73 — Recurring counts nothing twice.** It changes no total, balance or report. Card payments, transfers and income are listed under their own types and left out of the bill counts and totals; a linked transfer is listed once, from its paying side. An item's own screen lists every charge of its group, on the schedule or not, marks those ignored (R60), and adds them up by month, without those ignored from everything. Example: rent 1800.00 and a 200.00 card payment due this week make "1 bill · $1,800.00". *(R07)*
- **R74 — Frequent spend.** Payees with three or more purchases in the period, most often first, then the larger total. A purchase counts as in R66: refunds, transfers and anything ignored from everything don't count, bills follow the Include bills switch, and a split is one purchase. The total adds up those purchases and the average divides it by how many there were, rounded to the cent, so a refund lowers neither. What has no payee is left out. Example: 4.00, 5.00, 6.00 and 6.00 at one café is 4×, 5.25 on average, 21.00 in total.

---

## 3. Worked examples

Notation: amounts follow R03, so `−` means money left the account or debt went up. Each example lists every transaction it creates.

**Starting accounts:** Checking (Asset), Savings (Asset, counts as saving), Visa card (Liability).

### E01 — Opening balances (R20)
| Date | Account | Payee | Line: category (kind) | Amount |
|---|---|---|---|---|
| 2026-12-31 | Checking | — | Opening balance (Equity) | +2,000.00 |
| 2026-12-31 | Savings | — | Opening balance (Equity) | +5,000.00 |
| 2026-12-31 | Visa | — | Opening balance (Equity) | −150.00 |

Opening net worth = 2,000 + 5,000 − 150 = **6,850.00**. Not counted as income.

### E02 — Paycheck (R10)
| Date | Account | Payee | Line | Amount |
|---|---|---|---|---|
| 2027-01-05 | Checking | Employer | Paycheck (Income) | +3,000.00 |
| 2027-01-20 | Checking | Employer | Paycheck (Income) | +3,000.00 |

### E03 — Rent, a recurring payment
| Date | Account | Payee | Line | Amount |
|---|---|---|---|---|
| 2027-01-02 | Checking | Landlord | Rent (Expense) | −1,800.00 |

*(Once recurring schedules exist, F-RCR in the product doc: "Rent, monthly on the 1st, −1,800, Checking" shows up as upcoming. This posting matches it because it's within the date window.)*

### E04 — Dinner, paid back by a friend (R06, R09)
You paid the whole bill; Alex paid you back half.
| Date | Account | Payee | Line | Amount |
|---|---|---|---|---|
| 2027-01-10 | Visa | Bistro | Restaurants | −120.00 |
| 2027-01-11 | Checking | Alex | Restaurants | +60.00 |

Restaurants shows **60.00**: the bill less Alex's half, which is your real share. Income is unaffected. Alex paid by Zelle; a Venmo payback would be counted the same way when cashed out to Checking.

### E05 — Purchase with a partial refund (R06)
| Date | Account | Payee | Line | Amount |
|---|---|---|---|---|
| 2027-01-12 | Visa | Clothing Store | Shopping | −80.00 |
| 2027-01-20 | Visa | Clothing Store | Shopping | +30.00 |

Shopping spending = **50.00**. The refund is not income.

### E06 — Provisional manual entry merged with an import (R22)
1. 2027-01-05: you quick-add on your phone: Visa, payee *Blue Bottle Coffee*, *Restaurants*, −6.50. Status: **provisional**.
2. 2027-01-07: CSV import brings `SQ *BLUE BOTTLE COFFEE 0423`, dated 2027-01-05, −6.50, on Visa.
3. Same account and amount, dates within ±5 days → **merged** into one transaction. It keeps your payee and category, and attaches the import's source data and batch ID.

Result: **one** transaction of 6.50 in Restaurants.

### E07 — Savings transfer (R07)
| Date | Account | Line | Amount | TransferGroupId |
|---|---|---|---|---|
| 2027-01-16 | Checking | Transfer | −500.00 | T1 |
| 2027-01-16 | Savings | Transfer | +500.00 | T1 |

The two legs sum to 0. Not income or spending.

### E08 — ATM withdrawal with no Cash account (R11)
| Date | Account | Payee | Line | Amount |
|---|---|---|---|---|
| 2027-01-18 | Checking | ATM | Cash spending (Expense) | −40.00 |

### E09 — Foreign card purchase (R18)
| Date | Account | Payee | Line | Amount | OriginalAmount |
|---|---|---|---|---|---|
| 2027-01-22 | Visa | Tokyo Ramen | Travel (Expense) | −25.40 | −3,700 JPY |

Reports use −25.40 USD, what the card charged. The yen amount is kept for reference only.

### E10 — Credit card payment (R07)
| Date | Account | Line | Amount | TransferGroupId |
|---|---|---|---|---|
| 2027-01-25 | Checking | Transfer | −200.00 | T2 |
| 2027-01-25 | Visa | Transfer | +200.00 | T2 |

The purchases were already counted when they hit the card. The payment only moves money between accounts, so nothing is double-counted.

### E11 — Starting before your history (R43)
Checking was created starting 2027-01-29 at +5,520.00. Later, +1,320.00 of net history dated 2027-01-02 to 2027-01-28 is confirmed, so Checking shows 6,840.00, counting that history twice. One tap moves the opening balance:

| Date | Account | Line: category (kind) | Amount |
|---|---|---|---|
| 2027-01-01 | Checking | Opening balance (Equity) | +4,200.00 (5,520.00 − 1,320.00) |

Checking shows 5,520.00 again. This example stands apart from the test ledger in §4.

---

## 4. Expected results for the test ledger (January 2027, examples E01–E10)

These numbers are the first automated test fixture. They were hand-checked.

**Income:** 3,000.00 + 3,000.00 = **6,000.00**

**Expenses by category**
| Category | Calculation | Spending |
|---|---|---|
| Rent | 1,800.00 | 1,800.00 |
| Restaurants | 120.00 + 6.50 − 60.00 | 66.50 |
| Shopping | 80.00 − 30.00 | 50.00 |
| Cash spending | 40.00 | 40.00 |
| Travel | 25.40 | 25.40 |
| **Total** | | **1,981.90** |

**Left over (net cash flow):** 6,000.00 − 1,981.90 = **4,018.10**
**Saved:** transfer T1 into Savings (counts as saving) = **500.00**
**Savings rate:** 500.00 / 6,000.00 = **8.33 %** (0.083333…)
**Excluded from income and expenses:** transfers T1 (500.00) and T2 (200.00), and the opening balances.

**Balances on 2027-01-31**
| Account | Calculation | Balance |
|---|---|---|
| Checking | 2,000 − 1,800 + 3,000 + 60 − 500 − 40 − 200 + 3,000 | 5,520.00 |
| Savings | 5,000 + 500 | 5,500.00 |
| Visa | −150 − 120 − 80 + 30 − 25.40 − 6.50 + 200 | −151.90 |

**Net worth:** 5,520.00 + 5,500.00 − 151.90 = **10,868.10**
**Balance (R36):** 5,520.00 + 5,500.00 = **11,020.00**; **owed:** **151.90**
**Cross-check:** opening net worth 6,850.00 + net cash flow 4,018.10 = 10,868.10 ✓ (transfers don't change net worth).
