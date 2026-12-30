# Rocket Money: how it works

What Rocket Money does, screen by screen and rule by rule, so this app can copy it (D288). Researched 2026-12-27 from its help center, website and App Store page, reviews, the owner's own phone, and an earlier clickable recreation. Anything only the phone app shows comes from the owner; its website was looked at later (below).

## How to use this file
- Building something Rocket Money has: read its section, then its row in [Where we differ](#where-we-differ).
- A new difference: add a row marked **Open** and ask the owner before building.
- After a decision: put it in `decisions.md` and link the D## in the row.
- **How sure each fact is:** **[owner]** seen on the owner's phone · **[HC 123]** Rocket Money's help article `help.rocketmoney.com/en/articles/123` · **[site]** its website or App Store page · **[review]** a third party · **[mock]** only in our [recreation](https://claude.ai/artifact/DabPdanFQgJZYLyNjSWdmp), so check it on the phone before copying.

## Principles
- It shows what Plaid sends from the bank, nearly one to one, in a nicer view [owner].
- Balances are the bank's own number. The owner's match their bank exactly [owner].
- Charges are categorized automatically. Review is optional fixing, not approval: no source mentions a charge held back until reviewed.
- Transfers and card payments are left out, so totals show "only your real spending" [site].

## Screens (phone)
Bottom tabs: **Dashboard · Recurring · Spending · More** [mock; More also HC 13778435]. More holds Transactions, Net Worth, Budget, Savings, Credit Score and Learning.

**Dashboard, top to bottom** [mock, except where marked]
1. Date, search, settings gear
2. **Review transactions**, "3 noteworthy items to review" [owner]
3. Current spend this month, with what is left in the budget
4. Safe to spend: current cash less bills due
5. Net worth and its change over the last month
6. Accounts: Checking, Card Balance, Net Cash, Savings, Investments
7. Upcoming bills, then recent transactions, then the budget

Premium can rearrange the Dashboard [HC 2677184]. A Watchlist of categories, merchants or tags can sit on it [HC 13704685].

**Transactions:** grouped by day, with search [HC 10770688]. One **Filter & Sort** screen with two tabs, **Apply** and **Clear Filters** pinned at the bottom [owner]:
- **Filter by:** Financial Accounts, Categories, Tags, Dates, Transaction Type, Amount, Review Status, each a row showing its current choice ("All") and opening its own list. **Show only** checkboxes: Ignored, Tax Deductible.
- **Sort:** Date (New to Old, the default), Date (Old to New), Amount (High to Low), Amount (Low to High).

**One transaction** [owner; layout mock]: name, amount, date, the bank's own description, category, rename, "Is recurring?", ignore, tags, note, create rule, split, a **Reviewed** check, account, and the history of the same merchant.

**Spending** [the owner, 2026-12-28]: tabs Week, Month, Year; a strip of small buttons, each two bars (income, spend) without figures, scrolling sideways to earlier periods; Income opens its transactions; Total spend opens to bills & utilities and spending, each opening its transactions; a donut by category or tag with Include bills; Needs categorization; Non-spending (tax deductible, reimbursements, ignored, transfers). [mock] also has Quarter; income, total spend and net income; budget; breakdown by category or tag with an "include bills" switch; Non-spending (Ignored, Transfers); frequent merchants; largest purchases; what needs a category.

**Recurring:** All (alphabetical by default), Upcoming, Calendar and an Inactive list [HC 3117398]. The phone app [the owner, 2026-12-28]: tabs Upcoming and All only; Upcoming starts with this week over the next, Sunday to Saturday, with a dot on a day with something and a $ on a payday, and tapping it opens a month calendar; All sorts by type, account, amount, due date, frequency or name. Inactive items are behind a button, a new screen on the phone and "Show N inactive" at the foot of the website's page, where one can be marked active. An item opens its own screen [the owner, 2026-12-28]: ⋯ and ✕, icon, type, name, "Coming up in 12 days for … (estimated)" or "Expected 3 days ago for …", View Card Activity on a card payment (the card's balance over 1M to 1Y, credit utilization, recent transactions, details and connection status), "You've earned … over 1 month", a bar per month with its amount that scrolls sideways, then every transaction (payee over date, left of the amount a calendar with refresh arrows on every row, extra paychecks in a month included, then a crossed-out circle on card payments, which it ignores), each opening the usual edit screen.

**Net Worth:** Summary, Assets and Debt, with a chart over 1M, 3M, 6M or 1Y [mock; time frames also HC 5350283].

**Its website** [site app, seen 2026-12-27 with the owner signed in; nothing personal kept]:
- **Recurring:** tabs Upcoming, All Recurring, Calendar. Upcoming has a 14-day strip with a small card under each day (icon and exact amount, pay and card payments too), then Next 7 days and Coming later, each with a count and total. All is grouped by type with a yearly total, search, sort and Show inactive. Calendar is a Sunday-first month with paid ticks. An item's menu: View history, Edit details (type, category, frequency, next amount, next date), Remove from list. Paychecks are listed too.
- **Rules:** name contains a keyword, amount, account, date after; at least one past match is needed. Then change category, rename, assign to bill, ignore or tax deductible. "These will apply to N transactions": past ones change. Seen 2026-12-28: two steps. **If**, a tick box per condition with every match listed live beside them: name contains or exactly matches; amount equal to, between, less than or greater than, with a transaction type (Any and two more); account; date after. **Then**, a tick box per action, and Save Rule.
- **Transactions:** rows have note and ignore buttons, and an ignored amount is grey. Details: date, name, amount, category, note, history, Tax deductible, Ignore, Split, Add rule.
- **Spending:** Last month, This month, Custom; six months of income and spending bars; Include bills; a donut; categories with share, change and amount; Non-spending; needs categorization; a summary (income, bills, spending, saved); three largest purchases.
- **Budgets:** month arrows; Basics (Earnings, Bills & Utilities) and Categories (Everything Else plus any added), each with budgeted, actual and remaining. Spending budget excludes bills. Left for savings = earnings − bills − spending budget. Left to spend, and how much that is per day.

**Desktop:** a website, Premium only [HC 2677184]. It has transactions, budgets, rules, export and the bill calendar. It lacks splitting, category review, manual transactions, Payday View and adding bills by hand.

## Rules and logic

### Bank connection and balances
- Linked through Plaid. Accounts update once every 24 hours; **Sync Account** is Premium [HC 1315287].
- First load takes up to 15 minutes, sometimes 24 hours [HC 934349].
- Status is Healthy, Temporary, Delayed or Needs Connection, which has a Reconnect button [HC 4918001].
- "Pending transactions may not appear" and can make a balance "look off" [HC 4918001]. When one does, it is listed with a Pending tag and counts at once in Spending and in Budgets (checked on the website 2026-12-28). Its category can be changed while it is pending, from the same menu as a posted one (checked 2026-12-29); whether that carries over when it posts is unknown.
- Most investment accounts send only a balance, no transactions [HC 1315287].
- Unlinking permanently deletes that bank's history, edits and rules [HC 6372348].
- Hiding an account takes it out of the budget, with or without its past data [HC 10770751].
- Duplicates usually mean an account linked twice, or PayPal linked beside the bank [HC 6241182].

### Review
- **Noteworthy items**, about the last 14 days, one card at a time. Right = reviewed, left = skip for now, and the middle button opens the categories [owner].
- **Continue reviewing** then goes through every other posted transaction in order [owner].
- Reasons seen: "Category missing" and payday [owner]. The recreation also has "Larger than usual" and "New merchant" [mock].
- The help center describes another version: the ten most recent transactions, left opens the categories, and it returns after ten new transactions [HC 13778317]. **The owner's phone wins.**

### Categories
- Assigned automatically. Custom ones are Premium, with a name, icon, color, spend or income, and a group: Expenses, Earnings or Ignored [HC 3332081].
- Default categories can't be edited [mock].
- Non-spending groups: Tax-Deductible, Reimbursements, Ignored, Transfers, Income [HC 10770105].
- **The list** [owner]. *Expenses:* Auto & Transport, Bills & Utilities, Business, Cash & Checks, Charitable Donations, Dining & Drinks, Education, Entertainment & Rec., Family Care, Fees, Gifts, Groceries, Health & Wellness (first word cut off in the screenshot), Home & Garden, Legal, Loan Payment, Medical, Personal Care, Pets, Shopping, Software & Tech, Taxes, Travel & Vacation. *Earnings:* Income, Investment. *Ignored:* Credit Card Payment, Ignore, Internal Transfers, Reimbursement, Savings Transfer. The owner's Coffee was a test.
- **The picker** [owner]: a sheet over the review card. The transaction's icon, name and amount stay on top, then Search, the chips All, Expenses, Earnings and Ignored, and a 3-column grid under those headings, alphabetical, with **Create Category** first.

### Transfers, card payments, refunds
- Between your own accounts: **Internal Transfers**, in neither spending nor income [HC 3584527].
- Paying a linked card: **Credit Card Payment**, not counted, since the card's charges already are [HC 3584527].
- Paying a card that isn't linked: a spending category such as Bills & Utilities [HC 3584527].
- Refund: same category as the purchase, so they cancel out [HC 3584530].
- Work expense paid back: both sides in **Reimbursements**, counted in neither spending nor income [HC 3584529].
- A friend's share of a bill: same category as the bill, so it lowers it [HC 3584529].

### Ignore
- **From Budgets:** leaves the budget, stays in the spending report [HC 3584535].
- **From Everything:** leaves budgets, spending and reports, but stays in Transactions [HC 3584535].
- An investment transaction couldn't be un-ignored [owner].

### Rules
- **If** the name and/or amount matches, **then** change category, add tags, rename, assign to a bill or ignore [HC 10328100; owner]. Premium.
- Made from a transaction, or in Settings › Categories, Tags & Rules.
- The recreation previews what would change before saving [mock].

### Tags, notes, splits
- Tags cut across categories (a trip, for example) and are totalled in Spending. Each has a name and color [HC 12461821]. Tax Deductible is built in [HC 4839084].
- Tags in the phone app [the owner, 2026-12-29, with made-up manual charges]: a charge with two tags counts in full under each; Spending › Tags is a plain list without a donut or total; a rule adds its tag and keeps those already there; a split's parts keep the charge's tags.
- Tags on the website [its code and generic labels, 2026-12-29; nothing personal seen or changed]: a name of at most 20 characters, a swatch or custom color and a maximum number of tags; deleting one can't be undone and leaves its transactions. It can't tag a transaction, add a tag in a rule or show spending by tag; its server can tag many transactions at once.
- Split by amount, equally or by percent. Each part has its own category, note and ignore. Removing the split restores the original and drops its notes [HC 4363893].

### Manual transactions
- Premium, phone only: spend or income, name, date, amount, category. They count in the budget and can be deleted [HC 4402227]. Only these are documented as deletable.

### Income and safe to spend
- Tapping "Is Paycheck?" marks a deposit as pay [HC 3584528].
- Payday View needs 3 paychecks with steady timing and names, and can't take income by hand [HC 6235627].
- It lists bills due before the next payday and a **safe to spend** number [HC 6235627]. No formula is published; a competitor describes it as cash less upcoming bills and card payments before payday [review].

### Budgets
- Income is estimated from past deposits, bills are suggested, and each category starts at your average [HC 2649810].
- **Left after bills** = income − bills. **Total budget** = bills + category budgets [HC 2649810].
- What no category budget covers lands in **Everything Else** [mock]. Adding a category budget takes its amount from Everything Else and deleting it gives it back; the spending budget and savings stay the same (checked on the website 2026-12-29).
- **Spending budget** starts as income − bills − 15% of income for savings, and equals the category budgets including Everything Else [HC 8167499].
- A category opens a page with 12 monthly bars, its transactions, its own Left to spend ring and a summary: total transactions, average, largest, total (website 2026-12-29). Everything Else opens the list of categories inside it.
- **Add Budget** lists categories with their average; Add saves at once.
- **Desktop** [the owner, 2026-12-29]: rings fill with what is spent; changing an amount shows the past 3 months and their average; Everything Else opens in a dialog; Spending Budget and Left For Savings are grey rows; a trash can on hover.
- **Phone** [the owner, 2026-12-29]: a strip of months with rings; "Your budget is looking good" over what is left of everything, a bar, Spending and Bills rows and the amount per day; a card per budget, Everything Else opening in place; a budget's screen has bars, sorting (date or amount, both ways) and the total of its transactions at the foot; "Start a Budget" where there is none.
- Setup suggests bills at their average plus 5% [mock].
- Rollover: one review says yes, another says no.

### Recurring
- Subscriptions and bills are detected from transactions; missing ones are added by hand on the phone [HC 2185531].
- Upcoming covers the next two weeks. No payment in the past month moves an item to Inactive; a new payment moves it back [HC 2185531].
- A card payment shows as minimum, statement balance, total or a custom amount [HC 14326165].
- The next date follows when you last paid, so it can drift [review, with Rocket Money's reply].

### Net worth
- Assets − debt [HC 5350243]. Linked balances update by themselves; manual ones are updated by hand every few weeks or months [HC 5350313].
- Assets: cash, investments, retirement, homes, vehicles, valuables [HC 9184603]. Debts: cards, loans, mortgages [HC 9184597].
- Switches: include checking [HC 9184665], include home [HC 9184671]. Missing history shows as a gray line [HC 5350283].

### Alerts
- Low balance: under $200 in checking by default [HC 8418019].
- Also large charges, price increases, duplicates, fees and upcoming bills [site].

### Left out of this app
Canceling subscriptions, bill negotiation, its savings accounts, credit score, the Rowan assistant, challenges, the Learning hub and partner sharing: services it sells, or not about tracking.

## Where we differ
**Decided** = go build it that way. **Open** = ask the owner first.

| Topic | Rocket Money | This app today | Status |
|---|---|---|---|
| When a charge counts | Nothing found that waits for review | Right away; possible repeats, unnamed transfers and uncategorized money in wait (R51) | Built (D289) |
| Account balance | The bank's number | The bank's number (R52) | Built (D288) |
| Review | Noteworthy cards, then the rest | The same on the phone, from a card on Home (R59); Inbox for what is missing; Review filter in Transactions (R58) | Built (D299, D300) |
| Amount and date | No editing seen | Locked on bank charges (R54) | Built (D291) |
| Pending charges | Listed and counted at once | The same (R47) | Built (D317, D358) |
| Bank removes a charge | Not documented | Goes by itself (R48) | Built (D292) |
| Categories | 23 expense, 2 earnings, 5 ignored | Our own list plus Utilities, Home and Donations; yours first, then Plaid's (R55) | Built (D293, D298) |
| Card payments | Filed as Credit Card Payment, not counted | Filed as Credit card payment, and joined with the same amount arriving on the card (R56, R57) | Built (D295, D297) |
| Internal transfers | Filed without asking | Clear ones the same; Zelle, Venmo and unclear ones ask (R57) | Built (D297) |
| Category picker | Search, group chips, 3-column grid, Create Category first | `CategoryGrid` in a sheet | Open. Suggest: copy the layout in our style |
| Disconnecting a bank | Deletes its history | Keeps it | Decided: keep ours (R53) |
| Money paid back by friends | Same category as the expense, or Reimbursements | Same category as the expense (R06) | Built (D308) |
| Ignore | Two levels | Two levels, from transaction details or a rule, with an Ignored filter | Built (D303, R60) |
| Rules | Name and/or amount, five actions | One screen instead of two steps (D318): name, amount, direction, account, date after; category, rename or ignore; learning from fixes kept | Built (D305, R61–R64), tags included (D361); no bills or tax deductible |
| Tags | Yes, Tax Deductible built in | The same, with Undo after a delete; no built-in tag or custom colors (R76, R77) | Built (D359–D365) |
| Transfers | A category on each side | Two linked transactions (R07) | Decided: keep ours |
| Budgets | From income, with bills and Everything Else; 15% kept for savings; new budgets come out of Everything Else | Built the same (R67–R69, R75); income and bills are plain 6-month averages; nothing rolls over | Decided: copy (D306, D334–D336) |
| Default categories | Fixed | All editable | Decided: keep ours |
| Safe to spend | Yes | None | Open |
| Spending | Week to year or custom, donut, tags, frequent merchants | Month or custom range, bars, frequent spend, tags as a list (R65, R66, R74, R77) | Built (D307, D320, D360) |
| Recurring | Detected | Detected from your transactions (R70–R73); no adding by hand, alerts or cancelling; a card payment shows the last amount, and the next date keeps the usual day of the month | Decided: copy (D309); built |
| Net worth | Switches for checking and home | Every account counts (R35) | Open |

## Still unknown: check on the phone
1. Every reason the review cards give.
2. Which rule wins when two disagree?
3. Does an unused budget carry into the next month?
