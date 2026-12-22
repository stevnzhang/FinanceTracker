# Decisions

Everything the owner has decided, so no session asks twice. **Search it (Grep for a screen, feature ID, D##, R## or keyword); don't read it whole.** Working preferences and lessons learned are in `CLAUDE.md`.

## How to keep this file
- Before asking the owner a question, search here. If it's answered, follow it; if it seems wrong for the situation, cite the entry and ask whether to revisit it.
- After the owner answers a product, design, business or technical question, add one line in the same change: `- **D###** decision. *Reason.*` Next ID: **D227**. IDs are permanent and in date order (git has the dates).
- One line per entry, only the decision and its reason. Detailed behavior goes in `ledger-rules.md`, `product.md`, `design.md` or `architecture.md`, with a pointer here.
- When a new decision replaces an old one, delete the old entry and add its ID to **Retired IDs**; when it replaces part of one, remove that part and point to the new entry.

**Retired IDs** (replaced, entry removed): D23 → D77 · D41 → D45 · D50 → D70 · D73, D76 → D77 · D25 → D220. Working preferences D36–D40, D107, D108, D121, D129, D130, D140, D181 and lessons L01–L05 moved to `CLAUDE.md`.

---

## 1. Product and business

- **D18** The current goal is **budgeting only**; net worth, credit cards, investments and bank sync are Future backlog. *Ship something usable first; the architecture leaves room.*
- **D19** The old Google Sheet is reference only; don't design around it or copy its quirks. *The app should be better, not a copy.*
- **D20** Every feature idea the owner mentions is recorded in `product.md` (MoSCoW or Future backlog). *No idea is lost.*
- **D21** Bank sync (Plaid or SimpleFIN) is the long-term main data source; until then, CSV import + manual entry. *Automatic updates matter more than manual entry on the phone.*
- **D22** Income = net pay, the deposit amount (R10). *Matches bank data; a gross breakdown can come later.*
- **D24** Contributions to investment/retirement accounts are transfers and count as saved (R08). *Not spending.*
- **D26** Cashback and rewards → *Rewards* (Income) (R24). *Shows what cards earn.*
- **D27** Monthly category budgets are **Should**, not Must. *Set limits from a few months of real data.*
- **D28** Recurring transactions and transfers are **Should**.
- **D29** USD only for now; foreign purchases keep their original amount; FX later (R18). *Occasional travel; not urgent.*
- **D30** Hosted on the owner's Windows PC; the app works only while it's on. No Raspberry Pi yet. *Zero extra cost.*
- **D31** The project lives in `C:\Users\Steven\Documents\FinanceTracker`.
- **D32** Keep a full edit history (= D14). *Trust and debugging.*
- **D42** Success includes reviewing spending by category each month (and budgets once they exist).
- **D43** Starting categories: a common default set plus the sheet's categories that still make sense; the owner trims it. *Faster setup.*
- **D44** Categories are a **flat list**, no groups (R05); optional groups can come later if the list grows. *About 10 categories; groups added complexity without benefit.*
- **D45** v1 tracks **one credit card + one checking account**; savings and investments come later. *Checking brings payroll income (income, net, savings rate), rent and real card-payment transfers.*
- **D46** *Entertainment* and *Recreation* combine into *Leisure*.
- **D47** The split screen (F-TXN-02) and reconciliation (F-REC-01) are **Should**. *Smaller v1; the data model supports both from day one.*
- **D48** Should build order: budgets → recurring → comparisons → the rest. *Budgets are the core, and v1 gives real data to set limits from.*
- **D49** **Could:** shared expenses (F-SHR-01, what friends owe me) and IOUs (F-SHR-02, what I owe others). *The owner often splits meals and gets covered.*
- **D51** `product.md` reviewed and marked v1.0.

## 2. Design and UX

### Direction and Home
- **D33** UI/UX quality is critical: intentional, uncluttered, never generic or "AI-looking". *If it isn't pleasant it won't be used, and the project fails.*
- **D34** Desktop + phone mockups are approved before a screen is coded.
- **D35** One design system (tokens + components) in code, documented in `design.md`.
- **D52** Visual direction **"Calm cards"**: light grey page, white cards, one green accent, Inter, medium density; not the dense "precise ledger" look. *Best hierarchy; approachable.*
- **D53** Power-user precision is welcome when it stays quiet: comparisons ("14% less than your usual month") and aligned digits (shortcuts stay off screen, D61). *Serves beginners and power users without clutter.*
- **D54** Home has an easy month/year picker; hovering a trend bar shows that month's total + top categories.
- **D55** Light mode first; every color is a token, so dark mode is a cheap later addition.
- **D56** **Left over ≠ saved.** Savings rate = transfers into saving accounts ÷ income (R10); may be refined later. *Money sitting in checking isn't saved.*
- **D57** The selected month drives the **whole** Home screen; hovering a bar only previews that month in a card. *One period per screen.*
- **D58** No recent transactions on Home; the Transactions tab covers them.
- **D59** Navigation: left sidebar with icons + labels, collapsible to icons; search in the page header.
- **D60** Home categories are tiles: amount, vs usual, and budget progress once budgets exist (F-BUD-01).
- **D61** Keyboard shortcuts are **not shown on screen**; they're listed in Settings › Keyboard shortcuts (`?` opens it). *Clean UI for beginners.*
- **D62** "Usual" = the prior 6 complete months; the current month is compared up to the same day (R29). *A half month always looks "under" a full one.*
- **D63** Expense categories have a **fixed/flexible** flag (R05); Home shows the split under its headline (D70). *Rent swamps the total; flexible is what choices change.*
- **D64** Home shows account balances (F-DSH-05). *No need to open the bank app.*
- **D65** Home reserves a "Coming up" area for rent, subscriptions and bills, filled once recurring exists (F-RCR-01).
- **D66** No "unusual activity" card. Later idea: a dismissible callout when spending runs high (F-ALR-01, Could).
- **D67** Home stays monthly; a year view (category × month grid) belongs in a **Reports** tab (F-RPT-01, Could).
- **D68** Drill-down (F-DSH-03): clicking a tile, bar or number opens a right-hand drawer of the matching transactions.
- **D69** Fixed dashboard layout; no customization. *Single user; simpler.*
- **D70** The Home headline is **flexible spending** (total minus fixed categories, R05), with the total just below. *Rent is ~90% of spending and hides day-to-day choices; the total stays visible for checking statements.*
- **D71** Home (desktop) approved: mockup A5 on the design canvas. Phone Home: D82.
- **D72** Pay is semi-monthly (5th and 20th): two paychecks every month. Fixed costs may vary (annual charges) as long as recurring tracking shows them (F-RCR-01). Importing past months is deferred.
- **D75** `ledger-rules.md` reviewed and marked v1.0.
- **D77** Paybacks from friends go into one **Paybacks** category (Expense kind, reduces total spending), counted when the money reaches Checking (Zelle, Venmo cash-out or cash deposit alike) (R06). No Venmo or bucket account; v1 accounts stay card + checking. *One path for every payback. Trade-off: per-category totals (Restaurants) show the full bill.*
- **D82** Phone Home: tapping a bar switches the whole screen to that month (no preview card). *The preview repeated the screen.*
- **D86** Navigation order everywhere: Home, Transactions, Inbox, Accounts.
- **D98** M1 (Design) complete: every core screen approved, desktop and phone (the canvas's "Final draft" page); tokens in `design.md` §3; light theme only for v1 (D55).

### Transactions
- **D74** Transactions can be dragged into any order; the order is saved (R30); dragging to another day: D149. *Spreadsheet-like control.*
- **D78** Transactions (desktop) approved: every main cell editable in the row; Details opens notes, splits and history; labelled filters; the Account column hides while Details is open. Layout: D84.
- **D83** Category icons on rows. Phone Transactions: day headers between rows, a › on each row, one Filter button, a fully editable transaction screen with Save. *Rows must look tappable.*
- **D84** Transactions (desktop) is mockup (d): day header lines in one table, category icons, room before Details. *Day cards were busy; matches the phone.*
- **D96** Transactions has a Month filter with "All months" (phone: D147). Day headers show the year when it isn't the current one. Home's "All categories" link opens Settings › Categories.
- **D115** Dragging in a filtered list: a row dropped between two visible rows goes **just before the row below**, so hidden rows between them stay above it; dropped at the bottom, just after the last row. Example: Visa filter showing T1, T4, T5 (T2, T3 hidden) → drop T5 between T1 and T4 → T1, T2, T3, T5, T4. *It lands on top of the row below.*
- **D144** Desktop filters: chips **Month** (default "All months"), **Type**, **Account**, **Category**, then **Clear** (shown when any filter is set, a month included; resets all four, never search or sort). Each menu starts with its "All …" row and a line. Category groups Spending (grey) and Income (green), with round icons. The filtered totals sit right of the chips, from the server (R37). Filters, search and sort live in the address (`?account=` from Accounts). *Matches the approved mockup.*
- **D145** **Type** (Spending, Income, Transfers) is computed from category kind by one helper (`TransactionTypes`), never stored as categories. No category counts as Spending. Type narrows the Category menu; Transfers disables it; a type the chosen category doesn't fit clears it. *"High-level concepts calculated with helper functions."*
- **D146** Order: newest day first, each day in its saved order (R30). Desktop: the Amount header cycles High to Low → Low to High → newest first; sorted by amount the list is flat with a Date column and can't be dragged. **Desktop has no date sort.** Phone Sort sheet: Newest first, Oldest first, Amount High to Low, Low to High (button labels Newest, Oldest, Largest, Smallest). *Owner's default order; the desktop Date header was removed on purpose.*
- **D147** Phone Transactions: one row of three matching pills, **Month** (a dropdown opening a Month sheet), **Sort**, **Filter**; totals one line below. The Filter sheet has Type, Account and Category (round icons, 4 per row: All, Spending, Income in green). *A multi-line summary was rejected; styles must match.*
- **D148** Transfers can be edited in their row: From and To with a swap button (desktop account cell, phone edit screen); the amount too. *Wrong accounts must be fixable.*
- **D149** A row can be **dragged to another day**, which changes its date (R30). The row follows the pointer while a skeleton row shows where it lands; desktop uses a handle, the phone press-and-hold 400 ms; drops follow D115.
- **D150** Opening balances are listed but read-only. A note shows as a small icon with the note on hover. No hint line on desktop (D61). Empty: "No transactions match these filters." or, with none at all, "No transactions yet: import a CSV or add one". The list loads 100 at a time.
- **D151** New design pieces for lists: `FilterChip`, `SearchField`, `SortHeader`, `DAY_HEADER`, 32px category icons in desktop rows. A dropdown too tall for the window stays on the roomier side and scrolls. Opening balances and adjustments are neutral like transfers (neither spending nor income).
- **D153** On desktop **/** focuses the Transactions search (selecting its text) unless you're typing or a dialog or menu is open; not shown on screen, listed in Settings › Keyboard shortcuts.
- **D154** **Every feature is built and tested on desktop and phone together.** *One layout at a time meant stopgaps and drift.*
- **D155** Phone Transactions as built: a round Search button beside Settings opens a box under the title with Cancel (it stays open while it holds a search). The Filter sheet applies each choice at once, counts them on its pill ("Filter · 2"), has Clear beside × and a pinned "Show 12 transactions". Each day is its own card. Search boxes hide the browser's clear button; Cancel and Esc clear.
- **D156** **Editing in the list:** desktop cells change in place and save at once (Payee suggests your payees; a new name becomes a payee with no usual category; Amount takes + or −, no sign keeps it). An edit changes only the field touched, except that picking an existing payee also sets its usual category (toast says both, Undo restores both). Spent/Received never changes the category. Phone: › opens a full-screen edit screen (Cancel/Save, big amount, a card of quiet rows, nothing focused on open); Save sends only what changed. Every save shows the change at once with an Undo toast; a failed save reverts and shows "Not saved: …" with Try again and Dismiss. Opening balances, adjustments, archived accounts, and a split's category and amount can't be edited in the list. Layout: `design.md` Tables, Dialogs and sheets. *Owner: match the mockup, reuse existing boxes, nothing autofocused, editing changes no other field except the payee's category.*
- **D157** **Drag across days as built** (R30): a drop on another day changes the date and lands exactly where dropped (D115). A transfer moves as one. The move endpoint takes the row to go before or after (any day) or a day to go to the end of, and answers with the move that undoes it, so Undo restores the exact place and date. Opening balances, adjustments and archived accounts are refused; no drag when sorted by amount. Interaction: `design.md` Moving rows.
- **D158** **Quick date change (desktop):** a calendar button after the payee on hover or focus, in every desktop list; a picked day saves at once as a move to the end of that day (a transfer moves as one), toast "Moved Bistro to Tue, Jan 12" with Undo. Any row whose date changes moves to its new day straight away. *Changing a date was too slow on desktop.*
- **D160** **The details panel (desktop) is a form** like the phone edit screen: Date, Account (From/To for a transfer), Notes, History, Delete transaction, with Cancel and Save pinned at its foot; leaving or opening another row drops unsaved changes; Save sends only what changed with one Undo toast. Payee, category and amount stay editable in the row. Only rows that can change show Details. Layout: `design.md` Details panel. *Desktop and phone must behave alike.*
- **D161** **"Delete transaction"** (red, bordered) at the bottom of the panel or screen on both devices; the toast's Undo restores it (R38).
- **D162** **History** lists one entry per save, newest first, in words ("Category: Groceries → Restaurants", "Notes added", "Deleted", "Restored", ending with "Added") with when ("Today, 3:42 PM"), using today's names. Reorders within a day are left out (a move to another day shows as a date change). A transfer's history covers both sides. Shows the newest few (D165) then "Show all 23 changes ›" in place. *Many changes must not clutter.*
- **D163** Undoing a delete restores the same record in its old place (R38) through `POST /api/transactions/{id}/restore` and `POST /api/transfers/{id}/restore`; a transfer's sides are deleted with one time stamp so they restore together.
- **D164** Expanded History has **"Show recent only"**. The details panel has no date above the payee. **A dialog never focuses × when it opens**: it focuses the field marked to start in, or the dialog itself.
- **D165** History shows the **3 newest** before "Show all". *5 cluttered the screen.*
- **D166** A borderless picker (phone edit screen) stays borderless while its sheet is open.
- **D167** A desktop row's note shows in **our own hover card**, not the browser tooltip. *More responsive.*
- **D168** **Every tooltip** uses that hover card through `data-tooltip`; no native `title`. Sidebar items have one only while collapsed.
- **D169** Tooltips wait **250 ms** (half the browser's wait). The details panel shows a transfer's From and To as **one card of two rows** with the swap button on its right edge. On the phone nothing in the list can be selected, and nothing on the page is selected while dragging. *Too much space between From and To; text got highlighted on long drags.*
- **D170** A row's note waits 250 ms like every tooltip. Desktop Quick add's transfer uses the same From/To card, so every transfer form looks alike.
- **D171** On the phone, **picking a payee closes the keyboard** so Save is in sight. **Phones are portrait only**: in landscape the app hides behind "Turn your phone upright to use Finance" (iPhone Safari can't lock rotation).
- **D184** **Transactions leaves out imports waiting in the Inbox** (R32): the list matches its total and Home; the Inbox badge shows what waits; search doesn't find them until confirmed. No status filter (F-TXN-04). *Rejected: listing them greyed out, which needed a caveat on the total.*

### Quick add, forms and components
- **D79** Quick add: a centered form on desktop, the same form as a bottom sheet on phone. The one-line command bar is a Could (F-ADD-02). *The form is clean and obvious.*
- **D80** Typed amounts: digits past cents are cut off (never rounded), decimals completed to cents on leaving the field, whole dollars allowed (R27).
- **D81** No "Again?" recents: an empty Payee field suggests your most frequent payees (last 60 days), and picking one fills its usual category. *Frequent payees are predictable.*
- **D85** Quick add's categories follow Spent/Received: Spent shows spending; Received shows Income first, then spending (refunds, paybacks). Picking an income category, or a payee whose usual category is income, switches to Received. *Keeps the common Spent list short.*
- **D124** **Every toast has Undo**, adds included. Undoing "Added Visa" deletes the account (soft), allowed only while it has nothing but its opening balance. *One safety net everywhere.*
- **D126** Quick add: a payee typed for the first time is saved with the picked category as its usual one; an existing payee keeps its own. Undo removes the transaction; the new payee stays (R17).
- **D127** Desktop Quick add picks categories from round icons with the name below, grouped Spending and Income, like the phone (4 per row, D141). *One way to pick on every screen.*
- **D128** **No native dropdowns.** Every picker is our own menu styled like the Transactions filters: a popover list on desktop, a bottom sheet with 64px rows on phone, built on `popover` and `<dialog>`. *Native pickers look out of place.*
- **D131** Entry forms open with the cursor in the **amount**. *The amount is what you have in hand.*
- **D132** **Our own checkbox and date picker** everywhere; buttons and text boxes always reuse `Button` and `Input`; a large size covers the full-width Save.
- **D133** No in-app swipe for back and forward on phone. *Safari's edge swipe already does it.*
- **D136** The `/design` page is the design system in code: every token, component (each state) and pattern, with a note on when to use it; anything new goes there before a screen uses it, and the mockups stay in step. *It drives the whole app's design.*
- **D137** A section that fails to load says "Couldn't reach Finance." with a small **Try again** (retry icon) that reloads just that section; automatic retries stay. *Covers blips after the app has loaded.*
- **D138** Switching Quick add between Spent, Received and Transfer never moves the form's top (phone sheet full height; desktop dialog top fixed); a shorter tab just ends sooner with Save right after its fields, never empty space between. Swap works only once From and To are both chosen. Received's two category groups each get a label and rule, Income in green. *"I shouldn't need to scroll to save."*
- **D139** The checkbox is 18px on both devices.
- **D141** Icon pickers have **4 per row on desktop too**; names wrap instead of being cut off. Field labels are medium weight; group labels inside a picker are regular, so the field label leads.
- **D142** Quick add's Account, Date and Note are labelled fields like Add account's (Account and Date side by side; Date alone on Transfer; Note always shown, marked Optional), not chips. Save is pinned in a footer. Desktop dialogs keep 32px clear below and scroll inside. *One field style; Save always in view.*
- **D143** Double-tap zoom is off on every element (Safari tap lag); the desktop-width check reuses one media query.
- **D208** A dialog closes on an outside click only if the press started outside, so selecting text past its edge keeps it open.
- **D209** **No tooltip repeats text already on screen** (no tooltips on category grid items).

### Accounts, Settings, sign-in
- **D90** Accounts layout (B): summary and account list on the left, the selected account on the right with **Import CSV** in its header and tabs Recent activity (with an "All transactions" link), Imports and Settings. No last-import line under balances. *Easier to read; fewer, better-placed buttons.*
- **D91** The savings account is left out of v1 screens and is the first feature after v1 (F-ACC-02); transfers to savings still count as saved (R08), and Accounts shows "After paying your card" instead of net worth. **CSV import is desktop-only**; the phone shows balances, activity, imports (with undo) and settings. *Small MVP.*
- **D92** No separate Rules screen: a rule is a payee's bank names plus its usual category, managed in Settings › **Payees & auto-categorize**; Inbox fixes (R33) update it. Settings sections: Categories (add, rename, icon, fixed/flexible, archive, merge), Payees & auto-categorize, Data & backups, Sign-in & security, General, Keyboard shortcuts. *One place to answer "why this category?"; amount/account conditions can come later.*
- **D93** Settings layout (C): a section list on the left that stays in place, one section at a time beside it, each with its own address; the list highlights the open one. *Changed 2026-12-21 from every section on one scrolling page: the owner wanted the sections separate, as on the phone.*
- **D94** Phone Settings: a list of sections, tap to open (no keyboard shortcuts). Editing a category opens its own screen with Cancel and Save. A payee's usual category is picked from circle buttons (Spending and Income cards) and saves on tap. Payees show no "set by" history. **Merging a category always confirms** in a popup saying what moves, on both devices. *Merging is big; everything else is one tap.*
- **D95** Login is password only, "Keep me signed in" on by default (90 days); 5 wrong tries pause sign-in 15 minutes; Caps Lock warning; Show/Hide. No email reset: a command on the PC resets it.
- **D97** Phone Settings is a ⚙ at the top right of every tab. Phone Home gets the usual-month and usual-by-today chart lines and an "All" link on Accounts. Phone Inbox has no hint lines and no Import CSV. *Settings was hard to find.*
- **D123** **Add account form** (approved mockups on the canvas's Accounts page): type picked from round icons (Checking, Credit card, Savings, Cash, Payment app, Brokerage, Retirement, Other; the type decides asset or liability, only Other asks). Fields: name, optional **last 4 digits** (shown next to the name), bank. Accounts tracked by transactions take a starting balance and date (today by default; a card's typed as the amount owed, no minus). Savings, Brokerage and Retirement are tracked by balance in v1, take no starting balance and the form says why; "counts as saving" is on by default for them. Hints are one short line; currency and "manual only" aren't shown.
- **D125** The Accounts summary shows **After paying your card** (net worth), **Balance** (asset accounts; an overdrawn one lowers it) and **Owed on cards** (R36), all from the server.
- **D134** An overpaid card shows a negative "You owe" (−$4.75), no special wording. *Rare: the statement is paid in full.*
- **D135** Placeholder screens keep their "built in M#" note until built.
- **D215** **Editing account details** (approved mockups AcctEditDesk / AcctEditPhone): desktop Settings tab gets Name, Last 4 digits, Bank, Starting balance ("Starting amount owed" on a liability) and Starting date as cells that change in place like Transactions (D156), each save a toast with Undo; phone gets one **Account details ›** row ("Starts Jan 29 at $5,520.00") opening the usual edit screen, saved as one PUT with one Undo toast. Accounts tracked by their balance hide the starting rows, the start fix and Adjust; an archived account shows every value as plain text. A phone row per field, each opening its own form, was rejected. *Consistency with each device's existing patterns, fewer taps, no form per field.*
- **D216** **Adjust balance pulled forward from F-REC-01** (R21): type the real balance, a live line shows the adjustment, Save adds a *Balance adjustment* dated today in the app's time zone. Desktop: the row opens into a box; phone: its own edit screen. Full reconciliation stays a Should. *The real accounts need a way to match the bank now.*
- **D217** **One-tap start fix** (R43): a `warning` row "Starts after your oldest transaction, Jan 2" with **Start Jan 1** moves the opening balance before the oldest confirmed transaction and lowers it by what lies before the old start. Confirmed transactions only, so it appears once older history is confirmed. *Imported history before the start date counted twice in the balance.*
- **D218** **The Inbox groups similar rows**: Needs you splits into **Choose category** and **Check category** (category prefilled, its own **Confirm all**, up to D213's 5,000); Possible duplicates into **Merge with yours**, then **Duplicates**. Rows sort by the suggested payee, then newest first, worked out on the server. A row's group follows the suggestion, not your unsaved pick. *Like rows together can be checked in one pass.*
- **D219** **Deletes stay soft** (R19): a removed record keeps its row with `DeletedAt` set. *Undo and the history keep working.*
- **D220** **A Cash account** (R11): an ATM withdrawal is a transfer into it, and its balance may go below zero. *Cash from before was never recorded.*
- **D221** **M6 Settings is built in 5 steps** (frame with Sign-in & security and General; Categories; Payees; Data & backups with Export everything and Back up now; Keyboard shortcuts), checking in after each. Where the mockup shows what isn't built, Settings shows what is: the password changes with the reset command (D104), there's no device list, and the time zone is read-only from `TZ`. *No screen promises a feature that isn't there.*
- **D222** **Settings › Categories** (R05, R17): each shows how many confirmed transactions used it this calendar year. Merging can't be undone (it moves every line), so it asks first and has no toast; adding has no toast either, since the new row is the answer. Undoing an archive restores the category, but payees that suggested it keep no usual category. A dialog or edit screen shows its own errors, so none hides behind it. Fixed is a checkbox, not a switch, as on every other settings row. *Counts show what's safe to archive or merge.*
- **D223** **Export everything** (F-PLT-04), built in M6: **CSV** is a zip with one file per table, **JSON** one file with each table's rows under its name; every row is included, deleted ones too, except the sign-in table. The tables are read as stored, so a new table is exported without code changes. *My data is portable at any time, in the shapes spreadsheets and scripts read.*
- **D224** **Back up now** in Settings › Data & backups (beside D214's newest backup, in `warning` when over 2 days old): one backup runs at a time, so it waits for a daily backup already running. No time-of-day or restore rows: the time is set in `compose.yaml` and restoring stays a command (README). *A quick way to make a backup before a big change.*
- **D225** **Keyboard shortcuts** (D61, D153), desktop only: **N** opens Quick add, **?** opens Settings › Keyboard shortcuts, **G** then **H**, **T**, **I**, **A** or **S** (within 1.5 s) goes to Home, Transactions, Inbox, Accounts or Settings. Like **/**, they do nothing while you type, while a dialog or menu is open, or with Ctrl, Cmd or Alt held. The list shows only keys that work: Enter saves and Esc closes because forms and dialogs already do; no ↑↓ row movement. *Fast entry from the keyboard without cluttering the screen.*
- **D226** **Quick archive and delete in Settings:** on phone, swiping left archives a category or deletes a payee, each with Undo; on desktop a payee row has Delete. A deleted payee is archived (R17): it leaves the list and the pickers and stops matching imports, and past transactions keep its name. Using its name again (Inbox, Quick add, an edit) brings the same payee back, bank names included, instead of being refused; a merged payee's name still is. *Deleting must not block the next import from that merchant.* No device list for now: it needs a table of sign-ins and a check on every request.
- **D159** The line under an account's name shows type, institution and "archived", not "counts as saving" (that stays in its details).

### Import and Inbox (M5)
- **D87** Changing a category during Inbox review saves a rule automatically (R33); there's a Confirm all button. Layout: D88; counting: D182.
- **D88** Inbox layout (A) on both devices: **Needs you** above **Looks right** with Confirm all; on phone tapping a row opens a sheet. No number-key shortcuts. *Most items are already right; attention goes to the few that need you.*
- **D89** Phone category pickers are round icon buttons (Inbox and Transactions). Phone Inbox: swipe left confirms a suggested item (the review sheet: D202).
- **D173** M5 (Import) is built in steps, desktop and phone together, checking in after each: 1 import pipeline + Import dialog + Imports tab; 2 Inbox and auto-categorize; 3 provisional merge; 4 transfers from imports (D210); 5 a check with the owner's real bank files. Screens without an approved mockup are mocked up first (D34).
- **D174** **Duplicates** (R39): a record with the same account, date and amount as an earlier import is skipped when its description cleans to the same text or payee; otherwise it is a **possible duplicate**, decided in the Inbox (D183). Nothing is skipped without being shown (F-IMP-02). *Bank descriptions rarely match exactly; same date and amount is very likely a duplicate.*
- **D175** **Payees from bank descriptions** (R40): a payee's saved bank names give a sure match → **Looks right**; anything less (guessed, look-alike, new payee) → **Needs you**, where the payee can be renamed and categorized. Confirming or fixing saves the bank name, so the next is sure. *"Anything not 100% gets a separate review."*
- **D176** **Provisional entries** (R22): everything entered by hand in an account you import into is provisional until a bank record matches it, transfer sides included. One match merges on its own; several, the app asks. Same payee within ±5 days with a different amount (a tip) is offered as Merge / Keep both (D206). An entry never matched stays and counts; the details panel shows "Waiting for your bank".
- **D177** **Undoing an import** (R41) removes every transaction it added, with any edits; entries it merged into go back to your own provisional entries; transfers linked from its records are unlinked.
- **D178** **Transfers to accounts not tracked by transactions** (R42): a payee's bank name can point to a transfer to or from such an account instead of a category (ROBINHOOD → Robinhood, "Online Transfer from SAV" → Savings), so it counts as saved (R08, R34). Savings and Robinhood are added as balance-tracked accounts when first needed; tracking them by transactions comes later (F-ACC-02, X-INV). *The owner's checking file has both.*
- **D180** **The owner's Chase files:** card: Transaction Date, Post Date, Description, Category, Type, Amount, Memo (uses Transaction Date, R12); checking: Details, Posting Date, Description, Amount, Type, Balance, Check or Slip # (uses Posting Date). Both sign amounts from the account's side (R03), write dates M/D/YYYY without leading zeros and amounts without trailing zeros (−185.1); some rows have one field more or fewer than the header, which the reader accepts. Descriptions lose ID tails (`WEB ID:`, `PPD ID:`, `transaction#:`), extra spaces and checkout prefixes (`SP `, `SQ *`); "Zelle payment from Alex K" → payee Alex K (R09). Bank category: D192.
- **D182** **Nothing in the Inbox counts until you confirm it** (R32): Home, reports and balances leave out every waiting import, possible duplicates included; a note at the top of the Inbox says so. A balance can differ from the bank's right after an import. A record merging with your own entry keeps counting. *Makes more sense to a user; totals not matching right after import is fine.*
- **D183** **Possible duplicates are decided in the Inbox** (R39, option C2): imported, tagged in the check step, and waiting in a **Possible duplicates** section between Needs you and Looks right, each showing **New** over the transaction it may repeat. Actions: **Keep both** (secondary) and **Remove new** (red-bordered), so neither competes with Confirm all. Every Looks right row keeps its own **Confirm**. Toasts stay short ("Confirmed Spotify"). Layout: `design.md` Inbox. *"Isn't the Inbox supposed to be the review step?"*
- **D185** **Import CSV takes one or more files.** Each goes to the account whose saved columns it matches; an unknown layout gets the column step once. The check step has one section per file; rows are tagged only when unusual (**Added by you**, **Possible duplicate**, **Already imported**). Each file is its own import, undone on its own; transfers match across files. Done is a short list. No "Change columns": a mismatched file gets the column step anyway. Layout: `design.md` Import dialog.
- **D186** A saved CSV format can be **forgotten** from the account's Settings tab (desktop, small secondary Forget, no confirmation, toast with Undo); the next file goes through the column step.
- **D187** **One saved CSV format per account**, recognised by the header row; saving a new one replaces it. A header matching formats on several accounts gets the column step to pick the account. Uploads aren't kept between steps: preview and import each receive the files (at most 10 files of 5 MB). *Simplest model for one card + one checking.*
- **D188** Undoing an import can itself be undone from the toast; refused if the same rows were imported again since.
- **D189** Imported rows go at the **end of their day, oldest first** (a bank file's newest-first order is reversed within each day). *Your own day order stays untouched.*
- **D191** Files imported together count against each other for duplicates (R39), as if imported one after another; rows within one file never do.
- **D192** The bank's own **Category** column is kept as a hint: the column step has a Category role (guessed for a header named Category) and each row keeps it; see D199.
- **D193** The column step's roles are Date, Description, Amount, Category and Ignore (Money out / Money in dropped; a Debit/Credit header guesses Ignore). The reader keeps support for split amounts. *The owner's files use one Amount column.*
- **D194** **Card payments from checking must come out as transfers**, never counted twice. Built as D210.
- **D195** The column step starts with **no account chosen** ("Choose account", Continue waits), unless the file's saved columns already name one. *A card file defaulted to Cash.*
- **D196** Inbox suggestions are **worked out when the Inbox loads**, not stored at import, so a fix (R33) updates every other waiting item from that payee at once.
- **D197** **New payees are created when you confirm**, not at import, so the payee list never holds unchecked names and undoing an import leaves no payees behind.
- **D198** Renaming a payee in Needs you to an existing payee's name uses that payee, which learns the bank name ("Amzn Mktp" → Amazon learns AMZN MKTP).
- **D199** The bank's category is used only when its name matches one of your categories (ignoring case); it fills the category but the item stays in Needs you. Learning other pairings can come later.
- **D200** The details panel's "From your bank" line comes from the Ingestion module's own endpoint, so the Ledger never knows about imports.
- **D201** How the Inbox learns (R33, R40): the bank name is the cleaned description up to its first `*`, without words holding a digit, matched on word boundaries; a guessed payee is one whose name (letters and digits) starts the cleaned text. Confirming sets the payee's usual category. Renaming to an archived payee's name brings it back (D226).
- **D202** **Inbox review: pick, then Confirm** (both devices). The phone review sheet is laid out like Quick add: Payee field, category grid with the suggestion preselected ("Filled from …"), pinned **Confirm**; tapping a category only picks it. On desktop, picking from a row's list changes the row and Confirm (or Confirm all) saves. A swiped row slides fully out and its gap closes before it confirms. *Tapping an already-active category to confirm was unintuitive.*
- **D213** **Confirm all and its undo take up to 5,000 transactions** in one request (was 500, which refused a big first import's whole Looks right group). *One step, one database transaction, so a first import of a year of history still confirms in one tap.*
- **D203** A possible duplicate of an import still in the Inbox shows the suggested payee and "In Inbox" in place of a category ("Blue Bottle Coffee · In Inbox"), so it never looks confirmed.
- **D204** **A merge takes the bank's date and amount** (R22) and keeps your payee, category and notes. *The bank takes precedence (a tip added later ends up right).*
- **D205** **Merging teaches the payee** the record's bank name (R22, R33).
- **D206** **Merges are asked in Possible duplicates, not Needs you**: caption "May be one you already have"; the lower line reads **You added** (your entry) or **Imported** (an earlier import); actions **Keep both** and **Merge** or **Remove new**. With several of your entries, each gets **Merge** on desktop with **Keep separate** for the import; on phone you tap one, then Merge. *Needs you stays about payees and categories.*
- **D207** **Provisional merge as built** (R22, R41): any hand-entered transaction (not an opening balance) with no bank record can merge. Only entries in the rows' account between their earliest and latest dates ±5 days are looked at. A row with exactly one match, claimed by no other row, merges during the import; the rest are worked out when the Inbox loads. A split or a transfer merges only on an exact amount, and a transfer keeps its date. Once one bank row merges an entry, others stop offering it. Keep both stops asking. Undoing the import restores your date and amount (learned bank names stay); redoing merges again if still unmatched.
- **D210** **Transfers from imports, kept small** (R23, R42): a waiting import is confirmed as a transfer by picking an account instead of a category (desktop: a **Transfer to** / **Transfer from** group at the top of the category list; phone: **Spent / Transfer** or **Received / Transfer** in the review sheet). The other side links to a waiting import with the opposite amount within ±5 days, or is created as a provisional entry for that account's import to merge into. No transfer section, no pair screen, no guessing. The payee learns the account like a usual category. Undo puts the other side back (created side removed; a bank side returns to the Inbox). *Owner: only as much complexity as reliable imports need.*

## 3. Technical

### Architecture
- **D01** Modular monolith, no microservices. *One user; simplicity.*
- **D02** Feature folders (vertical slices), not 4-layer Clean Architecture. *Changes stay in one folder; easier targeted AI changes.*
- **D03** One ledger per account with linked transfers, not double-entry. *Enough for personal finance (Actual, YNAB do the same).*
- **D04** Transactions have lines from day one. *Splits without a migration.*
- **D05** Category kind drives reports; no transaction type field. *Refunds net correctly; no contradictory data.*
- **D06** Payees are first-class records. *Fast entry, deterministic categorization.*
- **D07** Accounts have an Asset/Liability class and two balance modes. *Net worth later without remodelling.*
- **D08** One ingestion pipeline with source adapters. *Bank sync becomes an adapter, not a rewrite.*
- **D09** Invariants enforced in the domain and in PostgreSQL. *Financial data must never silently become inconsistent.*
- **D10** Reports computed in SQL. *Precision, speed, one implementation.*
- **D11** Generated TypeScript API client. *Frontend and backend can't drift.*
- **D12** USD only, with original-currency fields. *Travel purchases without an FX system.*
- **D13** Tailscale-only access + a simple password; **2FA required before any exposure beyond the tailnet.**
- **D14** Append-only change log. *Trust and debuggability.*
- **D15** Online-only PWA for v1; offline entry deferred (X-OFF). *Offline sync is the most complex part.*
- **D16** No cloud AI; deterministic local automation. *Privacy, predictability.*
- **D17** Living design reference as a hidden `/design` route, not Storybook. *No extra dependency.*
- **D99** Versions: .NET 10 (LTS), Node 26 (LTS), PostgreSQL 18.
- **D100** One `app` container (ASP.NET serves the built frontend and the API) plus `db`; no reverse proxy. The app listens on 127.0.0.1 only; `tailscale serve` provides HTTPS. *Fewer moving parts; one address keeps the cookie simple.*
- **D105** The API reads and writes numbers only as JSON numbers (strict), never strings. *Generated types stay `number`, which matters for amounts.*
- **D211** Agent tooling: the superpowers and frontend-design plugins are off for this project (`.claude/settings.json`); their working habits (fresh evidence, failing test first, one-hypothesis debugging) live in CLAUDE.md instead. A Stop/SubagentStop hook (`.claude/hooks/fix-line-endings.js`) sets each file to the eol `.gitattributes` asks for, so agents no longer check line endings. *They ran heavy processes that clashed with CLAUDE.md (per-task commits, worktrees, plan files, PR offers) and pushed a new visual identity against the design system.*
- **D212** `scripts/ui-check.mjs` screenshots pages for agents: a throwaway database in testdb filled with the test ledger and a made-up Inbox CSV, password `secret123` (the minimum is 8), iPhone 16 Pro Max (440×956 @3x) and desktop 2560×1440, driving the installed Chrome over the DevTools protocol with no new package. *Agents rebuilt this by hand for every UI check.*

### Dependencies
- **D102** Backend: **Npgsql.EntityFrameworkCore.PostgreSQL**; **Microsoft.EntityFrameworkCore.Design** + the **dotnet-ef** local tool (build-time); **Microsoft.AspNetCore.OpenApi**; **Microsoft.Extensions.ApiDescription.Server** (writes the OpenAPI document to `backend/openapi/` on build). Tests: **xUnit** (+ Microsoft.NET.Test.Sdk, xunit.runner.visualstudio), **Testcontainers.PostgreSql**, **Microsoft.AspNetCore.Mvc.Testing**. EF packages stay on the version Npgsql requires (10.0.15). The architecture test scans source files, no library. *Each replaces code we'd write; all standard.*
- **D103** Frontend runtime: **React**, **React Router**, **TanStack Query**, **openapi-fetch**, **@fontsource-variable/inter** (self-hosted font). Build-time: **Vite**, **TypeScript 5.9** (the generator needs 5.x), **Tailwind CSS 4** (default palette removed so only tokens exist), **openapi-typescript**, **oxlint**. Icons are the mockups' own SVG paths. *Each replaces code we'd maintain; every request stays on the tailnet.*
- **D120** No frontend libraries for drag, sheets or tests: drag (mouse, press-and-hold, keyboard) and phone sheets are our own small code, not @dnd-kit or vaul; no Vitest for now. *Logic is covered by backend tests; money logic stays on the server.*
- **D122** Base UI components (dialog, sheet, popover menus, toast) are our own on the browser's `<dialog>` and `popover`; no shadcn/ui or Radix (pickers: D128). *Zero packages; can switch later if they fall short.*

### Platform as built
- **D101** Backups daily at 1:00 PM, and at app start if the last is over 24 hours old; encrypted, kept 30 days, local folder only (off-PC copy: open question). *The PC is often off at night.*
- **D214** **Backup health is shown, not just logged** (M6, Settings › Data & backups): the newest backup's time, with a warning when it is over 2 days old. *A failed backup job only writes a log line, which nobody reads.*
- **D104** Sign-in as built (D95): one command, `reset-password`, sets or resets the password (8+ characters, typed twice), clears a pause and signs out every device (a session number in each cookie). Attempts are handled one at a time so the 5-try limit can't be beaten in parallel; that is the rate limit. "Keep me signed in" off = cookie ends with the browser. After sign-in, straight to where you were going. ASP.NET Identity's hasher, no package.
- **D106** Backups as built (D101), in `Platform/Backups`: `pg_dump` (custom format) encrypted with AES-256-GCM, key from `BACKUP_PASSPHRASE` via PBKDF2-SHA256 (no package). Files in the repo's `backups/` (bind mount). Due when there's no backup since the latest 1:00 PM in `TZ`, checked every 5 minutes. Old backups are deleted only after a new one succeeds. A migration of an existing database backs up first and the app won't start if that fails. `restore-backup <file>` backs up first, restores into a side database, swaps it in only on success. The image installs `postgresql-client-18` from PostgreSQL's apt repo; developers need the PostgreSQL 18 tools on Windows for the tests. *A failed restore can't wipe current data; every `dotnet test` runs a real restore.*
- **D113** A separate **test database** (`testdb`, `--profile test`, own volume) for `dotnet run` and `npm run dev`; `scripts/copy-to-test-db.ps1` refreshes it from the app's database inside Docker. It listens on 127.0.0.1:5433 only; the dev connection string is in user-secrets. Automated tests use throwaway databases. *Experiment on realistic data safely; new migrations run there first.*
- **D109** M2 (Scaffolding + platform) complete: Docker Compose app + database, API and frontend skeletons, password sign-in, HTTPS over Tailscale on the iPhone, encrypted daily backups with a restore tested in Docker.
- **D179** The off-PC copy of backups waits for a later milestone.

### Ledger as built
- **D110** M3 is backend only (domain, database, API, test ledger), built in steps with owner check-ins. *A robust backend first.*
- **D111** Transfers record the other account (R34). A transfer to an account not tracked by transactions (savings in v1, a 401k) has only the tracked side; the other account is a light "counts as saving" record. *The savings rate is right before savings is tracked.*
- **D112** Ledger setup (M3): you add only Income and Expense categories; *Transfer*, *Opening balance* and *Balance adjustment* are built in and can't be renamed, archived or merged. A category's kind can switch between Income and Expense. Names are unique per list ignoring case, archived names stay taken. Merging needs the same kind. Archiving a category clears it as any payee's usual category; merging moves those payees to the survivor, and a merged payee's usual category passes to the survivor if it has none. The change log records every field of every record, written by the database context itself. *Built-ins stay stable; no look-alike categories.*
- **D114** Transactions and transfers (M3): the **opening balance** (R20) belongs to the account, sent and changed only with it (required when tracked by transactions, refused otherwise), never edited or deleted as a transaction; an account can switch to balance tracking only while it holds nothing else, which removes it. **Transfers** (R07, R34) have their own endpoints (from, to, date, amount > 0), a leg per tracked account; changing an account can add or remove a leg; a leg can't be edited or deleted as an ordinary transaction. **Order** (R30) is one order per day across all accounts; a new or re-dated transaction goes to the end of its day; changing only its account keeps its place; a transfer's legs sit together. New picks must be active, non-built-in categories and payees (archived ones already on a transaction may stay). Archived accounts (R26, only at zero balance) take no changes until restored. The database checks at commit that lines add up, transfers have at most two legs that cancel, each account has one opening balance, and only transaction-tracked accounts have transactions. *Every rule enforced in the domain and again in PostgreSQL.*
- **D116** Reports (M3, Reporting module): **Summary** for any from–to dates: income, spending, fixed and flexible, left over, saved, savings rate (an unrounded fraction, empty when income is 0) and totals by category; uncategorized spending is its own line and counts as flexible. **Balances** at the end of a date for every account, plus **net worth** = the sum of every account (R35); balance-tracked accounts add nothing until snapshots exist (X-NW). Every report reads the Ledger's `ReportLines` view, so excluded rows are left out in one place. *All money totals in SQL; every report counts the same rows.*
- **D117** **Every transaction ends up with a category.** Only imports waiting in the Inbox can be uncategorized (R32); the API refuses a manual entry or edit without a category on every line, and the form fills the payee's usual category or *Misc*. Uncategorized, like Misc, counts as flexible. *Unknown imports stand out instead of hiding in Misc.*
- **D118** M3 (Ledger core) complete: every rule enforced in the domain and PostgreSQL; the test ledger matches exactly.
- **D119** M4 scope: Quick add, Transactions (desktop + phone), details panel and phone edit screen, plus the **Accounts screen** (without import) and **Transfer** in Quick add. Settings becomes its own milestone, M6. *Accounts must exist before anything can be entered.*
- **D152** **Transaction search API:** `GET /api/transactions/search` (`from`, `to`, `accountId`, `categoryId`, `type`, `q`; `sort` Newest, Oldest, AmountHighToLow, AmountLowToHigh; `offset` and `limit` ≤ 500, returns the page and next offset) and `GET /api/transactions/search/totals` (R37). With no account chosen a transfer between two tracked accounts is listed once, as its outgoing side; with one chosen, that account's side. `q` matches part of the payee or notes (any case) or an exact amount ("42.10" finds ±42.10). *One endpoint for both devices.*
- **D172** M4 (Transaction UI) complete; checked by the owner on the iPhone and desktop.
- **D190** Imports from M5 step 1 waited without payees; the Inbox (step 2) matched them once from their kept bank lines.

---

## 4. Open questions

Each has the event that forces a decision. When answered, add a `D###` entry and remove it here.

| Question | Decide when |
|---|---|
| Plaid vs SimpleFIN for bank sync | Starting X-SYNC; compare terms and coverage of my banks first |
| Exchange-rate source | The first non-USD account or manual foreign entry |
| Dedupe and merge date window (±5 days) | After the first few real CSV imports |
| Off-PC copy of backups (OneDrive folder, external drive). Until then a disk failure loses data and backups together | A later milestone (D179) |
| Adding 2FA (TOTP or passkey) | Before any exposure beyond the tailnet, or if a second person ever gets access |
