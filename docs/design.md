# Design

**Status:** v1.0 (2026-12-14). M1 complete: every core screen approved (desktop + phone) and the token values below chosen (D98). The approved screens are the "Final draft" page of the design canvas.
**Why this matters:** an app that is cluttered, generic or slow will not get used, and then the project has failed. Every design choice needs a reason.

---

## 1. Principles

Every screen and component is checked against these.

1. **The number first.** Each screen answers one question, and its key figure is the most visible element.
2. **One primary action per screen.** Everything else is secondary or tucked away (e.g. change history lives in a transaction's detail panel, not in the list).
3. **Keyboard-first on desktop, thumb-first on phone.** Each gets its own layout, not one layout shrunk to fit.
4. **Color carries meaning only.** Income, overspending, pending and warnings get color; everything else is neutral. No decorative gradients, illustrations or charts. Icons only where they help you recognise something quickly (categories, navigation).
5. **Calm density.** Tabular numerals, consistent money formatting, generous whitespace, aligned columns, and no cards nested inside cards.
6. **Speed is UX.** Optimistic updates, no spinners for local actions, and every frequent task reachable in one or two steps. When ease and looks conflict, ease wins: the main action reachable without scrolling, nothing moving under your thumb (D140).
7. **Accessible.** WCAG AA contrast, visible focus states, labelled controls, nothing conveyed by color alone.
8. **Phones are portrait only.** Turned sideways (landscape, under 500px tall, touch), the app hides behind "Turn your phone upright to use Finance"; iPhone Safari can't lock the screen's rotation itself (D171).
9. **Intentional, not template.** If an element exists only because the component library ships it, remove it.

---

## 2. Design guide (how screens are built)

### Layout and navigation

**Five places, plus two global actions.** Import and Quick add are actions you can take from anywhere, not pages.

| Place | What's there |
|---|---|
| **Home** (Dashboard) | For the selected month (D57): flexible spending (headline, D70) vs your usual, with fixed and total just below; income / left over / saved, a 6-month trend with a "usual" line (hover = preview card), and category tiles (vs usual; budget progress once budgets exist). No recent transactions (D58). The app opens here. |
| **Transactions** | Full history, search and filters. |
| **Inbox** | Imported transactions waiting for review. Shows a badge with the count. |
| **Accounts** | "After paying your card", then card and checking balances. The selected account shows Recent activity, Imports and Settings tabs; **Import CSV** lives in its header (desktop only, D90, D91). |
| **Settings** | Categories, Payees & auto-categorize (rules live here, D92), Data & backups, Sign-in & security, General, Keyboard shortcuts. |

- **Quick add:** the **+** button (phone) or the **N** key (desktop), available on every screen. It opens as a sheet over the current screen, so you never lose your place. Spent, Received or Transfer (between two of your accounts). On the phone, picking a payee (from the list or a Frequent payee) closes the keyboard so Save is in sight (D171). A transfer's From and To are one card of two rows with a round swap button on its right edge, on desktop and phone alike, as in the details panel and the phone edit screen (D170).
- **Import:** started from Accounts on a computer (or by dropping a CSV anywhere on desktop). It ends in the Inbox. Phones don't import CSVs (D91).

**Desktop:** a left sidebar with icon + label for each place (Home, Transactions, Inbox, Accounts, then Settings at the bottom), the same order as the phone tabs (D86), collapsible to icons only (D59). Search sits in the page header, and the **/** key jumps to it (D153). The content area has a max width for readability. Detail views open in a **right-hand drawer**, so the list keeps its context.

**Phone:** a bottom tab bar: **Home · Transactions · ( + ) · Inbox · Accounts**, with Settings as a ⚙ at the top right of every tab (D97). **+** is the centre action. Detail views open full-screen; Safari's own edge swipe goes back and forward, so the app adds no swipe of its own (D133).

### Patterns
- **Tables (desktop):** dense rows, amounts right-aligned, sticky header, keyboard navigation (↑/↓ to move, Enter to open, E to edit). A column that sorts has a `SortHeader`: each click moves to the next order and finally back to none, and its tooltip says the current order ("Amount: High to Low"). Transactions sits under day headers (`DAY_HEADER`), its rows 48px with a 32px category icon; sorted by amount, it drops the day headers and shows a Date column (D146). Cells change in place (`CellButton`, `CellInput`, `CellText` in `EditableCell`): plain text until hovered, then a box; a click opens a text box (2px `accent` border; Enter or leaving it saves, Esc cancels) or a list under the cell, and each change saves at once with an Undo toast (D156). Text sits 10px in from the cell edge in every state, so columns line up with their headers. A cell that can't change is `CellText`. The date has no column in the day view, so a row that can change shows a small `calendar` button after the payee on hover or focus; it opens the `DatePicker`, and a picked day saves at once, moves the row to the end of that day and offers Undo, which puts it back in its old place (D158).
- **Tooltips (desktop):** every tooltip is ours, never the browser's `title` attribute: put `data-tooltip="…"` on the element and `Tooltips` (mounted once) shows it in a small card under the element (above it near the foot of the window) once it has been hovered or focused from the keyboard for 250 ms (half the browser's wait; moving straight to the next one shows it at once), notes included; it goes on leaving, pressing or scrolling, and never shows for touch. A tooltip is not a label, so an icon-only control still has its `aria-label`. A row's note is the tooltip of the `note` icon after its payee; sidebar items have one only while the sidebar is collapsed (D167, D168, D169, D170). Nothing that already shows its text gets a tooltip repeating it, such as a category in a grid (D209).
- **Details panel (desktop):** a row that can change ends in a small secondary **Details** button (`panel` icon). It opens the panel beside the list (`details` wide, a card that stays in view as the page scrolls, never taller than `details-max`); the Account column hides and the buttons keep only their icon while it is open, and the open row is tinted `accent-tint`. The panel is a form like the phone's edit screen (D160): the payee over the big amount (`figure`), with no date above it since the Date field shows it, then labelled fields Date, Account (for a transfer, From and To in one card of two rows with the round swap button on its right edge, as on the phone, D169) and Notes, then History and **Delete transaction** (`danger`) under `divider` lines; **Cancel** and **Save** sit in a footer pinned to its foot, Save greyed until something changes. × and Esc cancel.
- **From your bank:** a transaction that came from an import shows a "From your bank" heading (`label`, semibold) over "NETFLIX.COM · imported Dec 17" in `text-muted`, between its fields and History: a section under a `divider` line in the details panel, a card like History on the phone edit screen. A transaction you entered by hand in an account you import into, with no bank record yet, shows "Waiting for your bank" as the heading with nothing under it. Other transactions show nothing.
- **History:** a "History" heading (`label`, semibold) over one entry per save, newest first: each change on its own line ("Category: Groceries → Restaurants", amounts with `Money`) and the time under it in `caption` `text-muted` ("Today, 3:42 PM"). The 3 newest show, then a quiet small "Show all 23 changes ›" opens the rest in place and turns into "Show recent only", which goes back to the 3 (D162, D164, D165). On the phone edit screen it is a card under the fields, followed by a full-width **Delete transaction**.
- **Lists (phone):** two-line rows (category icon, payee + category · account, amount, ›), grouped under day headers, each day its own card (`LIST_CARD`). A › means the row opens another screen. Sorted by amount, it is one card and the date leads each second line. A row that can be changed opens with a tap and ends in ›; one that can't (an opening balance) keeps the › space empty so amounts line up.
- **Moving rows (drag and drop):** in a list in day order a row can be dragged to a new place, even onto another day, which changes its date (D149, D157). On desktop it is picked up by its grip handle (`grip` icon, faint, shown on row hover or focus, in a 24px column before the payee); on phones by pressing and holding the row for 400 ms (moving sooner is a scroll, a quick tap still opens it), with the hint "Press and hold a row, then drag it to move it, even to another day" under the list. Nothing in the phone list can be selected or long-press called out, and nothing on the page is selected while a row is dragged (D169). The picked-up row follows the pointer, lifted (`surface`, `border-control` border, `shadow-lifted`), while a `DropSlot` (a quiet row of grey shapes in the shape of the rows around it) shows where it will land; it lands just before the row below the slot, or after the day's last row. The page scrolls near the top and bottom edges and Esc puts the row back. From the keyboard: Tab to the handle, Space or Enter lifts the row, ↑/↓ move it a place at a time (across days too; a screen reader hears where), Space or Enter drops it, Esc puts it back. Every move shows a toast with Undo ("Moved Bistro to Tue, Jan 12", or "Moved Bistro" within its day). Lists sorted by amount can't be dragged and show no handle or hint; opening balances, adjustments and rows in an archived account have no handle and don't lift.
- **Category icons:** every category has an icon shown in a round circle. Phone category pickers are grids of these circles with the name underneath; the selected one is solid green. Tapping one saves at once where the screen has no Save button (payees); in Quick add and the Inbox it only picks, and the pinned button saves (D202).
- **Swipe (phone):** swipe left on a row (`SwipeRow`) to **Confirm** it in the Inbox's Looks right (`accent`), **Archive** a category (`warning`) or **Delete** a payee (`danger`), both in Settings (D226): the row follows the finger up to 320px with the action (`on-accent` text) showing behind it, fading in as it moves, and letting go past 100px slides the row the rest of the way out, closes the gap (200ms each, `duration-base`) and then acts; a failure brings the row back; less springs back, and a swipe never also opens the row. Every swipe has a tap alternative.
- **Inbox (desktop):** the title with "N to review" under it and a secondary **Import CSV** (the Accounts dialog) at the right, a one-line note card (`info` icon, "Nothing here counts on Home or in your balances until you confirm it.") and up to three `LIST_CARD` sections, each under a 52px header with its `heading` title and count: **Needs you** (count in `warning`), **Possible duplicates** (count in `warning`, a `caption` "May be one you already have" at the right; merge rows first, then import duplicates, and the count adds both) and **Looks right** (count in `text-muted`, a primary **Confirm all** at the right). **Needs you** and **Possible duplicates** are split into groups (Choose category then Check category; Merge with yours then Duplicates), a group with no rows left out and every group after the first under a `border` line. A group heading has the day header's look (`DAY_HEADER`, its count in `text-muted`); Check category's is 46px and holds a small secondary **Confirm all** for that group's rows, as they are. Which group a Needs you row is in follows what the app suggested, so picking a category doesn't move it (D218). Rows sort by payee, then newest first. Every section's rows share the grid columns `inbox-needs` / `inbox-looks-right` (payee, "Jan 28 · Visa" in `label` `text-muted`, amount, actions), so dates and amounts line up from one section to the next. A row is 64px: a 32px `CategoryIcon` (a `warning` question mark, `kind="unknown"`, while it has no category), the payee in `font-medium` over the bank's description in `caption` `text-muted`, both 10px in like a cell. In Needs you the payee is the Transactions list's cell (`CellButton`, then its box with your payees as suggestions) and renaming only changes the row until it is confirmed; the category is a secondary button with its name and ▾ (a prefilled one also gets a primary **Confirm**) or, with none, the `attention` **Choose category** (dashed `warning` edge, `warning-tint`, `warning` text); the list opens under it, Income first for money in, and picking a category only changes the row: **Confirm** saves it (D202). The list starts with a **Transfer to** group (**Transfer from** for money in) of your other active accounts, each with the grey `transfer` icon; picking one makes the button read "To Robinhood" or "From Checking" with the `transfer` icon, and the row's icon turns into the grey transfer circle (D210). In Looks right the category is a `CellButton` (picking another only changes the row) over its reason in `caption` `text-muted` ("Usual for Netflix", "Groceries from your bank"; a transfer reads "From Savings" over "Usual for Savings") and a small secondary **Confirm** ends the row. A possible duplicate is two lines in the same columns: **New** (`micro` `warning`, a 2px `warning` bar) over **Imported** (`micro` `text-muted`, a 2px `border-control` bar; the label column is `w-16` so **You added** fits one line), each with its payee, description (a **You have** still waiting in the Inbox shows its suggested payee and "In Inbox" in place of a category, as in "Blue Bottle Coffee · In Inbox", so it never looks confirmed), "date · account" and amount, and a small secondary **Keep both** and small `danger` **Remove new** spanning both (it removes the **New** one, never yours). A merge row (D206) is the same two lines with **You added** (one of your own entries: "Blue Bottle Coffee · Restaurants", "Split" or "Transfer to Savings", with its own date, account and amount, no description) and a small secondary **Keep both** and a small primary **Merge** spanning both. With several of your entries the **New** line carries a secondary **Keep separate** and each **You added** line its own small primary **Merge**. Merging shows the toast "Merged into your Blue Bottle Coffee" ("Merged into your transfer" with no payee) and Keep both / Keep separate "Kept Blue Bottle Coffee separate", each with Undo. Empty: a `LIST_CARD` with the check in an `accent-tint` circle, "All caught up" (`heading`), "Last import Jan 29 · Visa and Checking" (left out before the first import) and a secondary **Import CSV**.
- **Inbox (phone):** the page title and ⚙ as on every tab, "N to review" in `caption` `text-muted`, the note card and a `LIST_CARD` per section under a `body` semibold heading with its count (Looks right has a small primary **Confirm all** at the right). Needs you and Possible duplicates have the desktop's groups, order and headings, each group its own `LIST_CARD` under its heading, with Check category's small secondary **Confirm all** (D218). A row is the Transactions list's row (icon, payee over "Groceries · Jan 28 · Visa" or "From Checking · Jan 28 · Visa", amount, ›), with the second line in `warning` when the payee is new or the category is missing ("New payee · …", "Choose a category · …"). Looks right rows swipe to confirm. A possible duplicate is a card: **New** and **You have** lines with their amounts and two full-width buttons, **Keep both** (secondary) and **Remove new** (`danger`); the lower line reads **Imported**. A merge card has **You added** in place of it and a secondary **Keep both** and a primary **Merge**; with several entries each is a button you tap to pick (picked: 2px `accent` border and `accent-tint` fill, `aria-pressed`, the block bleeding 10px each side so its text stays in line with **New**) over **Keep separate** and **Merge**, which is disabled until one is picked. Tapping a row opens a bottom sheet (`Dialog`, "Review transaction"): "Jan 28 · Visa" and "From your bank: …" in `text-muted` with the amount (`title`, bold) on the right, then laid out like Quick add (D202): the Payee field as in Quick add (label above, suggests your payees), the category grid where a suggested category is selected with "Filled from Netflix" / "Filled from your bank" as the hint, and tapping a category only picks it; a large primary **Confirm** is pinned to the sheet's bottom like Quick add's Save, disabled until a category is picked. Above the Payee field a `SegmentedControl` reads **Spent / Transfer** (**Received / Transfer** for money in); Transfer hides the Payee field and the grid and shows Quick add's From / To card with the bank's side fixed (no ›, "From your bank" under it) and the other side picked from your accounts, with no swap button; Confirm waits for an account (D210). No Import CSV on the phone.
- **Inbox badge:** the Inbox place shows the number waiting in an `accent` pill (`NAV_BADGE`: `on-accent` `micro` semibold) at the right of its sidebar label (at the icon's corner while the sidebar is collapsed) and at the top right of its tab icon on the phone; nothing at 0, and 99+ above 99. Its accessible name says "Inbox, 12 waiting".
- **Links to other screens:** small text with a › ("All categories ›").
- **Settings rows:** the label on the left in `text-muted` (a `caption` hint under it if needed), the control on the right: a `Checkbox`, a small button or, on desktop, a value that changes in place (`CellButton align="end"`) (`SETTINGS_ROW`). 64px on phone, 52px on desktop, `divider` lines between rows.
- **Settings (desktop):** "Settings" (`title`) over a 250px section list beside one section at a time (D93). The list is a sticky card of 56px buttons (icon in `accent`, `body` medium title over a `caption` `text-muted` hint); the open section gets `accent-tint`, and a click opens its section. The section is a card (20px padding): `heading` semibold title, a `label` `text-muted` description (General has none), then its `SETTINGS_ROW`s. Each has its own address, `/settings/<section>`; `/settings` opens Categories.
- **Settings (phone):** the page title and the section list in a `LIST_CARD`: 60px rows with the round `CategoryIcon`, title over hint, and ›. A row opens `/settings/<section>`: "‹ Settings", the section title (`title`), its rows in a `LIST_CARD`, and the description, if it has one, under it in `label` `text-muted` (D94). Sign-in & security: the description says where to change the password; This device **Sign out** and Every device **Sign out everywhere** (small `warning` buttons). General: Time zone (read-only, no hint) and Currency.
- **Settings › Categories (desktop):** a Spending table, then Income, each under a `caption` semibold header row (name, This year, Fixed cost). A 54px row: the round icon (a click opens a `Popover` of icon choices), the name as a `CellButton` that renames in place, "24 this year" or "None this year" in `label` `text-muted`, a `Checkbox` for fixed (spending only) and a ⋯ button opening Rename, Merge into…, Archive (`warning`). A quiet **+ Add spending category** opens a form in an `accent-tint` box: the chosen icon, the name, Cancel and Add, then the icon choices. Changes show a toast with Undo; adding and merging don't.
- **Settings › Categories (phone):** a `SegmentedControl` (Spending / Income) over 60px rows (icon, name over "24 this year · Fixed", ›) and **+ Add spending category**. A row opens a `FullScreen` (Cancel, "Category", Save): the icon and name, the icon choices in a card, a Fixed cost row, then **Merge into another category ›** and **Archive Groceries** (`warning`). Swiping a row left archives it.
- **Merging a category (both):** a `Dialog`: "Merge Groceries into…", "Pick the category to keep. Groceries moves into it." and the `CategoryGrid` of the same kind; the primary button reads "Merge into Restaurants…". It then asks "Merge Groceries into Restaurants?", saying what moves and that it can't be undone, with **Go back** and **Merge** (D94).
- **Settings › Payees & auto-categorize:** a `SearchField` ("Search payees or bank names") over the payees, leaving out the ones that stand for your accounts. Desktop: a table (Payee, Bank names it matches, Usual category); bank names are small `font-mono` `caption` chips on `surface-subtle`; the usual category is a `CellButton` opening a `Popover` list grouped Spending / Income. Phone: 60px rows (the category's round icon, or the `unknown` one, name over the category, ›) opening a full-height `Dialog` titled with the payee: the bank names, then the `CategoryGrid` with "Applies from now on"; a tap saves and closes. **Delete** (D226): on desktop a small `danger` button at the row's end, shown on hover or focus; on phone a left swipe, or **Delete payee** under the grid; toast "Deleted Uber" with Undo. A change shows "Uber → Transportation from now on" with Undo; past transactions stay as they are. Nothing matches: "No payees match."
- **Settings › Data & backups:** Export everything with small secondary **CSV** and **JSON** buttons that download at once; Last backup over "Today, 1:00 PM · 4.2 MB" (`label`) with a small secondary **Back up now** at the right ("Backing up…" while it runs). Over 2 days old, the value turns `warning` with "Over 2 days old" under the label; with backups off it reads "Backups are off" in `warning` and there is no button.
- **Settings › Keyboard shortcuts (desktop only):** one `SETTINGS_ROW` per key: what it does in `text-muted`, the key on the right as a `kbd` chip (`font-mono` `caption`, `surface-subtle`, `border-control` edge), "G then H" with "then" in `caption` `text-muted` (D225).
- **Archived categories:** under the lists, a quiet **Show archived (2)** lists them with a small secondary **Restore**; merged ones are gone for good and aren't listed.
- **Forms:** as few fields as possible, smart defaults, inline validation, Enter to save, Esc to cancel (an open list closes first; in a search box Esc clears it and leaves it). Entry forms start with the cursor in the amount (D131). Checkboxes are our own `Checkbox`; dates are picked with our own `DatePicker`, never the browser's date box (D132). A form with choices on top (Spent / Received / Transfer) never moves its top when the choice changes: such a phone sheet takes its full height (`Dialog fullHeight`) and a desktop dialog's top is fixed, so a shorter choice just ends sooner. Never reserve empty space between fields (D138, D140). Optional fields are always shown and marked "Optional" in the placeholder, never hidden behind a "+ Add" button. A long entry form pins its Save in a footer at the bottom of the sheet or dialog (a top divider, the surface color) so it is always in view while the fields scroll (D142).
- **Filters:** labelled dropdown chips (`FilterChip`) above the list on desktop, with a "Show" label before them (Month, Type, Account, Category, D144): "Month: All months" when nothing is chosen, green while one narrows the list, faded when it can't apply (Category while Type is Transfers). Each menu starts with its "All …" row and a thin line under it; grouped menus label each group (Spending grey, Income green). A quiet **Clear** follows whenever a filter is set. The list search is a `SearchField` in the page header. On phone: Month, Sort and Filter as three matching `FilterPill`s (40px, 44px tap area), Month and Sort opening picker sheets and Filter a bottom sheet whose choices are pills too and apply at once, with Clear beside × and a pinned "Show 12 transactions" (D147, D155). Search is a round button beside Settings that opens a box under the title, with Cancel. The active filters are always visible. Month includes "All months" (D96).
- **Import dialog (desktop):** a wide `Dialog` (`wide`) with its Back / Continue / Import N buttons in the `footer` pinned under the scrolling body (D185). Pick: a `DROP_ZONE` (dashed `border-control`, `surface-hover` fill, `accent` while a file is held over it) reading "Drop CSV files here" over a secondary **Choose files**. Columns, once per new bank layout: the file name, an Account row (always the quiet dropdown with the account icon, "Choose account" in `text-muted` until one is picked), then a table with one column per CSV column: a role dropdown on top (Date, Description, Amount, Category, Ignore; `accent-strong` when it means something), the header and three sample values in `font-mono caption`; a purchases-sign `SegmentedControl` ("positive" / "negative", in a `w-48` box) only while a column is Amount; "Remember these columns" checked by default; **Continue** greys until an account is chosen and the roles are complete. Check: one bordered, collapsible section per file (the file name in `text-muted`, "N to import", then the account as a `w-56` quiet dropdown, which moves the file to another account; open to begin with) of rows with date, description, tag and `Money`. Tags are for the unusual only: "Possible duplicate" (`TAG_WARNING`, `warning` on `warning-tint`) and "Already imported" (`TAG_DASHED`, dashed edge, no fill), whose amount is struck through and muted. A file that can't be read shows its reason in `warning`. Done: the title becomes "Imported N transactions" over a check in an `accent-tint` circle and a short list (each account's count, To review in Inbox, Merged with yours when above 0, Already imported in `text-muted`), with Close and Review in Inbox.
- **Imports tab (Accounts):** a list like Recent activity: file name over "Jan 12 · 14 transactions" in `caption`, a small `warning` **Undo import** at the end (none while the account is archived). Undoing shows the toast "Undid import of file.csv" with Undo. An empty tab reads "No imports yet". Settings has a **CSV format** row: "Saved" with a small secondary **Forget** (desktop only; toast "Forgot Visa columns" with Undo) or "Not set up yet".
- **Settings tab (Accounts):** on desktop, rows above Counts as saving: **Name**, **Last 4 digits**, **Bank**, **Starting balance** ("Starting amount owed" on a liability, shown and typed as a positive amount) and **Starting date**, each a `CellButton align="end"` that turns into a `CellInput` (Enter or leaving the box saves, Esc cancels; an empty optional value reads "Optional" in `text-muted`); Starting date opens the `DatePicker` and saves on pick. Toasts, each with Undo: "Renamed Checking to Everyday Checking", "Changed Checking last 4 to 4411" / "Removed Checking last 4", "Changed Checking bank to Chase" / "Removed Checking bank", "Changed Checking starting balance to $4,000.00" (or "starting amount owed"), "Changed Checking starting date to Jan 1". On the phone one row, **Account details ›** with "Starts Jan 29 at $5,520.00" in `caption`, opens a `FullScreen` (Cancel / "Account" / Save, Save greyed until something changes) with a `FORM_ROWS` card of quiet rows (Name, Last 4 digits, Bank, Starting balance, Starting date through the `DatePicker` sheet); Save sends only what changed and shows "Saved Checking" with Undo. When the account starts after its oldest confirmed transaction (R43), a row reads "Starts after your oldest transaction, Jan 2" in `warning` with a small secondary **Start Jan 1**; toast "Checking now starts Jan 1 at $4,200.00" with Undo. **Adjust balance** (R21) has a small secondary **Adjust**: on desktop the row turns into a box ("Balance today", "What you owe today" on a liability) with small Cancel (secondary) and Save (primary), and "Adjustment −$12.40, dated today" in `caption` under the label while the difference isn't 0; on the phone a `FullScreen` (Cancel / "Adjust balance" / Save) with the label over `AmountInput size="big"` and the same line under it. Save is disabled while the difference is 0; toast "Added a −$12.40 balance adjustment" with Undo. Accounts tracked by their balance show none of the starting rows, the fix row or Adjust; an archived account shows its values as plain text with no edits.
- **Empty states:** say what this screen is for, plus the single action that fills it.
- **Loading:** skeletons that match the final layout, built from `Skeleton` and `SkeletonRow` (grey shapes with a gentle pulse); no full-page spinners and no blank screens.
- **Errors:** inline, in plain language, with a way to fix or retry. Never lose the user's input. A change saved from a list that fails goes back and shows "Not saved: …" in `warning` above the list, with Try again (when the server couldn't be reached) and Dismiss; a full-screen form stays open with the reason under its fields. A section that fails to load shows `LoadError`: "Couldn't reach Finance." in `warning` with a small quiet **Try again** button (retry icon) that reloads just that section (D137).
- **Destructive actions:** undo via a toast instead of "Are you sure?" dialogs. The exceptions ask first: merging categories (D94) and anything irreversible (deleting an account with history).
- **Toasts:** dark bar with one short sentence and an Undo action, on every toast, adds included (D124); bottom centre on desktop, top on phone. An Undo that fails reads "Couldn't undo: " and the reason, and still offers Undo.

### Money
- Always use the `Money` component; never format amounts by hand.
- Tabular numerals; 2 decimals; thousands separators; currency symbol shown.
- Outflows show a minus sign in neutral text. Inflows show a plus sign in the income color. Color is never the only signal. Transfers, opening balances and adjustments are neither, so they are neutral (`transfer`); a transfer listed once between two of your accounts has no sign at all.
- Dashboard tiles may abbreviate ($12.4k); lists and details never abbreviate.

### Dates
- Lists group by day: "Today", "Yesterday", then "Mon, Jan 4". The year is added only when it isn't the current year ("Mon, Dec 28, 2026").
- Detail views show the full date. Pickers default to today (R28).

### Writing
- Short, plain and specific. "Import 42 transactions", not "Proceed".
- No summary lines that repeat what the screen shows and no reassurance lines ("Nothing changes until you import"); a report worth giving, as after an import, is a short list read at a glance (D181).
- No jargon on screens. Where a term matters, use the words from the glossary in `ledger-rules.md`.
- Sentence case everywhere.

---

## 3. Design system (what screens are built from)

### Tokens
Tokens live in code (`design/tokens.css`, mapped into the Tailwind theme), the single source of truth; these tables explain them. Screens use tokens only: no one-off colors or sizes. Light theme only for v1; dark values come later (D55).

**Color: neutrals**

| Token | Value | Use |
|---|---|---|
| `bg` | `#F5F6F4` | Page background behind cards |
| `surface` | `#FFFFFF` | Cards, sidebar, tab bar, sheets, dialogs |
| `surface-subtle` | `#F1F3F0` | Chips, code and bank-name tags, small fills |
| `surface-hover` | `#F7F8F6` | Row hover (desktop) |
| `segment-track` | `#EBEEEA` | Background of segmented controls |
| `border` | `#E6E8E4` | Card borders, sidebar and bar edges |
| `border-control` | `#DDE0DB` | Inputs, secondary buttons, chips |
| `divider` | `#EFF1EE` | Lines between rows inside a card |
| `text` | `#1B1F1C` | Body text and amounts |
| `text-secondary` | `#3A403C` | Nav labels, secondary values |
| `text-muted` | `#5F6661` | Labels, dates, hints (5.4:1 on `bg`) |
| `text-faint` | `#8A938D` | Placeholders, disabled, decoration only (3.2:1: never for information you need) |
| `chevron` | `#B4BAB6` | Decorative › arrows (always next to a text label) |

**Color: meaning** (principle 4: color only for meaning)

| Token | Value | Use |
|---|---|---|
| `accent` | `#1F7A55` | Primary buttons, selected state, links, income amounts (+). White text on it: 5.3:1 |
| `accent-strong` | `#165C40` | Text on `accent-tint` (7:1) |
| `accent-tint` | `#E8F3EC` | Active nav item, selected row, selected chip |
| `accent-chart` | `#2F8A63` | Selected chart bar, progress fills |
| `accent-soft` | `#CFE5D8` | Other chart bars; disabled primary button |
| `icon-circle` | `#EEF3EF` | Background of category icons (icon in `accent`) |
| `transfer` | `#EEF0ED` bg, `#5F6661` icon and amount | Transfers: neutral, never income or expense |
| `warning` | `#A4511B` | Archive, sign out, form errors, "more than usual". Archive and sign out are bordered buttons with this text color |
| `danger` | `#B42318` | Over budget; Delete buttons (red text, bordered). A true red, so a delete never looks like the orange of `warning` (6.6:1 on white) |
| `danger-tint` | `#FDECEB` | Hover on Delete buttons |
| `warning-tint` | `#FBF1E9` | Background of the "Possible duplicate" tag, with `warning` text |
| `chart-usual` | `#BFC6C1` dashed | "Usual month" line |
| `chart-today` | `#7A847E` solid 2px | "Usual by today" line |
| `toast` | `#1B1F1C` bg, `#FFFFFF` text, `#8FD3AE` action | Toasts with Undo |
| `overlay` | `rgba(20,30,25,0.32)` | Behind dialogs and sheets |
| `on-accent` | `#FFFFFF` | Text and icons on `accent` (primary buttons, selected icons) |

**Type:** Inter (400, 500, 600, 700), tabular numerals for every amount. Sentence case.

| Token | Desktop | Phone | Use |
|---|---|---|---|
| `hero` | 48 / 700, -0.02em | 40 / 700 | Home headline figure |
| `figure` | 32 / 700, -0.02em | 36 / 700 | Account balance, big totals |
| `title` | 22 / 600 | 24 / 600 | Page title (h1) |
| `heading` | 16 / 600 | 16 / 600 | Section and card titles (h2) |
| `body` | 14 / 400–500 | 15 / 400–500 | Rows, forms, buttons |
| `field` | 14 / 400 | 16 / 400 | Text typed into boxes: 16px on phone, or Safari zooms the page when a box is tapped |
| `label` | 13 / 500 | 13 / 500 | Filter chips, field labels (always medium weight, as `Field` draws them), small links |
| `caption` | 12 / 400 | 12 / 400 | Dates, hints, summaries |
| `micro` | 11 / 600 | 11 / 500 | Tab labels, badges, group labels |

**Spacing:** a fixed 4px scale (`--spacing: 4px`, so `p-1` is 4px on every screen, whatever the text size). Steps: 1 (hairline gaps between stacked lines), 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 24, 28, 36. Page padding 28 × 36 on desktop, 16 on phone; card padding 18–20; gap between cards 16–20.

**Radius:** `sm` 6 (menu items, tags) · `md` 8 (desktop buttons and inputs) · `lg` 12 (cards, phone inputs and buttons, toasts) · `xl` 16 (dialogs, hero cards) · `sheet` 20 (top corners of bottom sheets) · `full` (pills, circles, chips).

**Elevation:** `flat` (borders only, the default) · `popover` `0 8px 24px rgba(20,30,25,0.14)` · `dialog` `0 24px 64px rgba(20,30,25,0.24)` · `fab` `0 4px 12px rgba(31,122,85,0.35)` (the phone + button) · `segment` `0 1px 3px rgba(20,30,25,0.08)` (the chosen option of a segmented control) · `lifted` `0 10px 28px rgba(20,30,25,0.18)` (a row being dragged).

**Motion:** `fast` 120 ms, `base` 200 ms; respects reduced-motion settings. Motion explains change, never decoration.

**Sizes**

| Token | Value |
|---|---|
| Touch target (phone) | at least 44px; rows 52–68px |
| Desktop row | about 44px; controls 34–40px |
| Category icon circle | 38–40px in lists, 46px in phone pickers, 44px in the icon grid, 28px in desktop dropdown lists, 32px in desktop table rows |
| Filter chip | 34px pill (desktop) |
| Amount box (entry forms) | 64px with `title` text on phone, 56px on desktop: the biggest field, without overpowering the form |
| Checkbox | 18px box, `text-muted` border, solid `accent` with a white check when on, faded when disabled; the whole label is the tap target (D139) |
| Icons | outline, 1.8px stroke; 16–22px |
| Desktop sidebar | 232px (collapsible to icons) |
| Phone header / tab bar | 56px / 84px, + button 52px |
| Dialogs | 480px wide on desktop (`dialog`), 96px from the top; bottom sheets on phone. The import dialog is 760px (`dialog-wide`) |
| Calendar | days 44px on phone, 36px on desktop; the desktop panel is 304px wide |
| List pane | 340px (`list-pane`): the list beside a detail panel on desktop, as on Accounts |
| Details panel | 320px (`details`) beside the Transactions list, at most `details-max` (the window less the page header and filters) tall, its body scrolling between the header and the pinned footer |

### Components
- **Buttons:** `primary` (the one main action), `secondary` (bordered), `quiet` (text only, green), `warning` (archive, sign out) and `danger` (delete); the last two are bordered with colored text.
- **Buttons, attention:** `attention` is for a choice still missing that blocks the row's main action, such as **Choose category** in the Inbox: a dashed `warning` edge at 40% strength, `warning-tint` fill and `warning` text, the size of a secondary button.
- **Buttons, small:** `size="small"` is for actions inside a settings row or list row, such as Archive, Restore and Delete (36px on phone with a 44px tap area, 32px on desktop).
- **Buttons, large:** `size="large"` is the full-width main action at the bottom of a phone sheet or the sign-in card (56px on phone, 44px on desktop). Every button is a `Button`, never hand-built.
- **Base:** our own small components on the browser's built-in elements (Button, Input, SearchField, Checkbox, Dialog, phone Sheet, FullScreen, Popover, GroupedList, FilterChip, FilterPill, SortHeader, EditableCell, DropSlot, Tabs, Toast, Table, Skeleton, LoadError), styled with the tokens (D122). Dropdowns are our own `Picker` and dates our own `DatePicker`: a panel under the button on desktop, a bottom sheet on phones, never the browser's select or date box (D128, D132). Desktop panels use `Popover`, which sits on the browser's top layer so a scrolling dialog never cuts it off, and flips above its button when there's no room below; a list too tall for either side stays on the roomier one and scrolls. `GroupedList` is the desktop list in labelled groups (Spending grey, Income green) that `FilterChip` and the Category cell share. A `MenuOption` can be `disabled` (faded, can't be picked), such as the account already on the other side of a transfer.
- **Dialogs and sheets:** the title and × stay pinned at the top while only the content scrolls, with a divider once it has scrolled. Dialogs and sheets scroll up and down only, never sideways. A small action may sit beside × (`action`, such as Clear on the Filter sheet), and a footer pinned to the bottom uses `SHEET_FOOTER`. A dialog with several steps passes `footer` instead, which sits under the scrolling body with a `divider` line above it, and `wide` for 760px on desktop. A click outside closes it only when the press started outside too, so dragging a text selection past the edge never closes it (D208). On phone the sheet's header can be dragged down to close it (a short drag springs back), and the page behind never scrolls while one is open. In a `Dialog`, mark the field to start in with `data-autofocus`, because `autoFocus` runs before the dialog shows; without one the dialog itself takes the focus, so × is never focused when it opens (D164). The scrolling body sizes from its content (`flex-auto`, not `flex-1`), because Safari collapses a zero-basis body inside the sheet. A desktop dialog is at most `dialog-max` tall (96px from the top, 32px clear below) and scrolls inside. **FullScreen** (phone) covers the whole page for changing one thing, such as a transaction: a 56px header with Cancel on the left, the title in the middle and the action (Save) on the right; only the body scrolls, up and down. Nothing inside is focused when it opens, so the keyboard stays down until you tap what to change. A toast waits for the page underneath rather than covering its header. Its fields sit in a card of rows (`FORM_ROWS`, `FORM_ROW`, `FORM_ROW_LABEL`): the label on the left, the box filling the rest; text boxes there are `quiet` and dropdowns `DROPDOWN_BUTTON_QUIET`, both with no border until hovered (a text box also while focused); a dropdown stays borderless while its sheet is open (D166). Longer labels ("Starting amount owed") use `FORM_ROW_LABEL_WIDE`. A row can open a grid in place, as Category does (a chevron that turns over). The amount it is about sits above the card, big and centered (`AmountInput size="big"`, the `figure` size, underlined only, green for money in, grey for a transfer).
- **Choices inside a form** are labelled fields, never chips: a dropdown (`DROPDOWN_BUTTON` with `Picker` or `DatePicker`, an icon first where the choice has one, ▾ last), and two short ones may share a row, as Quick add's Account and Date do (D142). Chips are only for list filters. A suggested amount, such as Pay off, is an `accent-tint` pill inside the amount box.
- **Text boxes:** `Input` and `AmountInput` for everything typed, the password included; `aria-invalid` gives a box the `warning` border. A `quiet` Input has no border until hovered or focused, for the rows of an edit screen.
- **Domain components:**

| Component | Purpose |
|---|---|
| `Money` | The only way amounts are displayed (sign, color, format, abbreviation) |
| `TransactionRow` | Desktop table row (payee with icon and note, category, account, amount; a transfer reads From → To) and phone list row (payee over category · account) |
| `PayeePicker` | Autocomplete; selecting a payee fills in its default category |
| `CategoryPicker` | A grid of round icon buttons with the full name below: 4 to a row on desktop and phone, so names have room; a long name wraps to a second line, never cut off with … (D141). Received shows Income first (D85); with two groups, each has a regular-weight `caption` label, quieter than the medium-weight Category label above it (Income in `accent`, "Spending · Refunds and paybacks" in `text-muted`), followed by a `border` rule, 20px apart (D138) |
| `CategoryIcon` | A category's icon in a round circle (38–46px); income uses solid green, transfers grey, and `kind="unknown"` (no category yet) a `warning-tint` circle with a `warning` question mark |
| `AccountPicker` | Remembers the last-used account |
| `DateRangePicker` | Presets (this month, last month, this year, last year) + custom |
| `StatTile` | Key figure with label and comparison |
| `ChartCard` | Chart with title, legend and drill-down |
| `EmptyState` | Purpose text + one action |
| `StatusBadge` | Pending, provisional, cleared, reconciled |

### Living reference
The hidden `/design` route is the design system in code (D136). It shows, with a short note on when to use each: the principles; every token (color with its use, type, spacing, corners, elevation, motion, sizes, icons); every component in each state (default, disabled, error, loading, empty; hover and focus are live); and the patterns (settings rows, list rows, entry forms, links, loading, empty, failed to load, form errors, writing). Light theme only (dark comes later, D55); no extra dependencies. Anything a screen needs is added there, and here, before the screen uses it; patterns without a component of their own keep their classes in `design/patterns.ts`.

---

## 4. Process
1. **Spec:** the screen's job, key figure, primary action and empty state (`product.md` §4).
2. **Mockup:** desktop + phone, reviewed and approved before any code.
3. **Build** with tokens and components only. No one-off colors or sizes.
4. **Review** the built screen against the principles above, on a real phone and desktop.

## 5. References (study, don't copy)
- **Copilot Money:** polish, and the transaction review flow.
- **Monarch:** dashboard clarity.
- **Actual Budget:** keyboard-driven transaction table.
- **YNAB:** clear money states (cleared, reconciled, upcoming).
