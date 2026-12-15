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
6. **Speed is UX.** Optimistic updates, no spinners for local actions, and every frequent task reachable in one or two steps.
7. **Accessible.** WCAG AA contrast, visible focus states, labelled controls, nothing conveyed by color alone.
8. **Intentional, not template.** If an element exists only because the component library ships it, remove it.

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

- **Quick add:** the **+** button (phone) or the **N** key (desktop), available on every screen. It opens as a sheet over the current screen, so you never lose your place.
- **Import:** started from Accounts on a computer (or by dropping a CSV anywhere on desktop). It ends in the Inbox. Phones don't import CSVs (D91).

**Desktop:** a left sidebar with icon + label for each place (Home, Transactions, Inbox, Accounts, then Settings at the bottom), the same order as the phone tabs (D86), collapsible to icons only (D59). Search sits in the page header. The content area has a max width for readability. Detail views open in a **right-hand drawer**, so the list keeps its context.

**Phone:** a bottom tab bar: **Home · Transactions · ( + ) · Inbox · Accounts**, with Settings as a ⚙ at the top right of every tab (D97). **+** is the centre action. Detail views open full-screen and close with a swipe.

### Patterns
- **Tables (desktop):** dense rows, amounts right-aligned, sticky header, keyboard navigation (↑/↓ to move, Enter to open, E to edit).
- **Lists (phone):** two-line rows (category icon, payee + category · account, amount, ›), grouped under day headers. A › means the row opens another screen.
- **Category icons:** every category has an icon shown in a round circle. Phone category pickers are grids of these circles with the name underneath; the selected one is solid green. Tapping one saves at once where the screen has no Save button (Inbox, payees).
- **Swipe (phone):** swipe left on a suggested Inbox item to confirm it. Every swipe has a tap alternative.
- **Links to other screens:** small text with a › ("All categories ›").
- **Forms:** as few fields as possible, smart defaults, inline validation, Enter to save, Esc to cancel.
- **Filters:** labelled dropdown chips above the list on desktop (Month, Account, Category); one Filter button with a count on phone, opening a bottom sheet. The active filters are always visible. Month includes "All months" (D96).
- **Empty states:** say what this screen is for, plus the single action that fills it.
- **Loading:** skeletons that match the final layout; no full-page spinners.
- **Errors:** inline, in plain language, with a way to fix or retry. Never lose the user's input.
- **Destructive actions:** undo via a toast instead of "Are you sure?" dialogs. The exceptions ask first: merging categories (D94) and anything irreversible (deleting an account with history).
- **Toasts:** dark bar with one short sentence and an Undo action, on every toast, adds included (D124); bottom centre on desktop, top on phone.

### Money
- Always use the `Money` component; never format amounts by hand.
- Tabular numerals; 2 decimals; thousands separators; currency symbol shown.
- Outflows show a minus sign in neutral text. Inflows show a plus sign in the income color. Color is never the only signal.
- Dashboard tiles may abbreviate ($12.4k); lists and details never abbreviate.

### Dates
- Lists group by day: "Today", "Yesterday", then "Mon, Jan 4". The year is added only when it isn't the current year ("Mon, Dec 28, 2026").
- Detail views show the full date. Pickers default to today (R28).

### Writing
- Short, plain and specific. "Import 42 transactions", not "Proceed".
- No jargon on screens. Where a term matters, use the words from the glossary in `ledger-rules.md`.
- Sentence case everywhere.

---

## 3. Design system (what screens are built from)

### Tokens
The values below were chosen in M1 from the approved mockups ("Calm cards"). In M2 they go **into code** (CSS variables mapped into the Tailwind theme), which then becomes the single source of truth; this section explains them. Screens use tokens only: no one-off colors or sizes. Light theme only for v1 (D55); dark values are added later.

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
| `warning` | `#A4511B` | Archive, sign out, form errors, "more than usual" |
| `danger` | `#C2410C` | Over budget |
| `chart-usual` | `#BFC6C1` dashed | "Usual month" line |
| `chart-today` | `#7A847E` solid 2px | "Usual by today" line |
| `toast` | `#1B1F1C` bg, `#FFFFFF` text, `#8FD3AE` action | Toasts with Undo |
| `overlay` | `rgba(20,30,25,0.32)` | Behind dialogs and sheets |

**Type:** Inter (400, 500, 600, 700), tabular numerals for every amount. Sentence case.

| Token | Desktop | Phone | Use |
|---|---|---|---|
| `hero` | 48 / 700, -0.02em | 40 / 700 | Home headline figure |
| `figure` | 32 / 700, -0.02em | 36 / 700 | Account balance, big totals |
| `title` | 22 / 600 | 24 / 600 | Page title (h1) |
| `heading` | 16 / 600 | 16 / 600 | Section and card titles (h2) |
| `body` | 14 / 400–500 | 15 / 400–500 | Rows, forms, buttons |
| `label` | 13 / 500 | 13 / 500 | Filter chips, field labels, small links |
| `caption` | 12 / 400 | 12 / 400 | Dates, hints, summaries |
| `micro` | 11 / 600 | 11 / 500 | Tab labels, badges, group labels |

**Spacing:** 4px base. Steps: 2, 4, 6, 8, 10, 12, 14, 16, 20, 24, 28, 36. Page padding 28 × 36 on desktop, 16 on phone; card padding 18–20; gap between cards 16–20.

**Radius:** `sm` 6 (menu items, tags) · `md` 8 (desktop buttons and inputs) · `lg` 12 (cards, phone inputs and buttons, toasts) · `xl` 16 (dialogs, hero cards) · `sheet` 20 (top corners of bottom sheets) · `full` (pills, circles, chips).

**Elevation:** `flat` (borders only, the default) · `popover` `0 8px 24px rgba(20,30,25,0.14)` · `dialog` `0 24px 64px rgba(20,30,25,0.24)` · `fab` `0 4px 12px rgba(31,122,85,0.35)` (the phone + button) · `segment` `0 1px 3px rgba(20,30,25,0.08)` (the chosen option of a segmented control).

**Motion:** `fast` 120 ms, `base` 200 ms; respects reduced-motion settings. Motion explains change, never decoration.

**Sizes**

| Token | Value |
|---|---|
| Touch target (phone) | at least 44px; rows 52–68px |
| Desktop row | about 44px; controls 34–40px |
| Category icon circle | 38–40px in lists, 46px in phone pickers, 44px in the icon grid |
| Icons | outline, 1.8px stroke; 16–22px |
| Desktop sidebar | 232px (collapsible to icons) |
| Phone header / tab bar | 56px / 84px, + button 52px |
| Dialogs | 480px wide on desktop (`dialog`), 96px from the top; bottom sheets on phone |
| List pane | 340px (`list-pane`): the list beside a detail panel on desktop, as on Accounts |

### Components
- **Base:** our own small components on the browser's built-in elements (Button, Input, Select, Dialog, phone Sheet, Popover, Tabs, Toast, Table), styled with the tokens (D122).
- **Domain components:**

| Component | Purpose |
|---|---|
| `Money` | The only way amounts are displayed (sign, color, format, abbreviation) |
| `TransactionRow` | Desktop table row and phone list row |
| `PayeePicker` | Autocomplete; selecting a payee fills in its default category |
| `CategoryPicker` | Desktop: menu grouped Spending / Income with keyboard search. Phone: grid of round icon buttons. Received shows Income first (D85) |
| `CategoryIcon` | A category's icon in a round circle (38–46px); income uses solid green, transfers grey |
| `AccountPicker` | Remembers the last-used account |
| `DateRangePicker` | Presets (this month, last month, this year, last year) + custom |
| `StatTile` | Key figure with label and comparison |
| `ChartCard` | Chart with title, legend and drill-down |
| `EmptyState` | Purpose text + one action |
| `StatusBadge` | Pending, provisional, cleared, reconciled |

### Living reference
A hidden `/design` route shows every component in every state (default, hover, focus, disabled, loading, empty, error), in the light theme (dark comes later, D55). It adds no extra dependencies. Every new component appears there.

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
