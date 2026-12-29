# FinanceTracker: instructions for coding agents

A single-user, self-hosted budgeting app (ASP.NET Core + PostgreSQL + React/TypeScript) that will grow into a personal finance platform.

## Where to look
Open only the sections a task needs: Grep the heading or sentence; doc lines are whole paragraphs, so read a few at a time.
- **Before asking me anything:** Grep `docs/decisions.md` for the screen, feature ID, D## or keyword.
- **Code:** `docs/architecture.md` §3 Code map.
- **Money behavior:** the R## rules in `docs/ledger-rules.md`.
- **Screens:** that screen's entry in `docs/design.md` Patterns, plus its spec in `docs/product.md` §4.
- **Scope, feature IDs, milestones:** `docs/product.md` §2–3.
- **How Rocket Money does it, and where we differ:** that topic in `docs/rocket-money.md` (D288).
- **Commands and setup:** `README.md`, my manual.

## How to work
1. **Plan first** when a task has 3+ steps, touches more than one module, or involves an architectural or money-rule decision; get approval before editing. Re-plan when an approach stalls or the task grows.
2. **Fix root causes**, never workarounds, silenced errors or skipped tests; say so when a proper fix is out of scope. Fix clear bugs without asking, unless the fix changes money behavior, a documented decision or the data model. Debugging: reproduce and find the cause before changing code, test one hypothesis at a time; after 3 failed fixes, stop and rethink with me. A bug fix gets a test that fails without it and passes with it.
3. **Prove it:** never say done, fixed or passing without running the check in the same turn; run the affected tests and builds; for UI, run `node scripts/ui-check.mjs <pages>` (add `--click "<text>"` steps to reach a state) and look at the screenshots. State plainly what went unverified. Then `docker compose up -d --build` and confirm a clean start with `docker compose ps` and `docker compose logs app --tail 40` (D129).
4. **Simplest change that works:** minimal, targeted, maintainable (D36).
5. **Explain concisely, in plain language:** what changed, why, what I should check. For unfamiliar concepts give an example and the trade-offs, then one recommendation (D37).
6. **Record answers:** each new product, design, business or technical answer goes into `docs/decisions.md` in the same change; each correction that could recur becomes a rule here tagged `(L##)`, next L15.

## My preferences
- Few, consolidated docs (D38).
- Unsure how a screen should look or behave: follow Rocket Money, in `docs/rocket-money.md` first (L13).
- Borrow established practice from Actual, YNAB, Monarch and Copilot; the old Google Sheet is only a record of what I used before (D19, D40).
- Ease of use wins over tidy looks: fewer taps, the main action in reach without scrolling, nothing moving under the thumb (D140).
- Terse screen text: no lines repeating what the screen shows, no reassurance; a report worth giving is a glanceable list (D181).
- Packages only when truly needed or they simplify the code a lot. Robust backend tests; frontend tests only when I ask (D121).

## Lean context
- Grep or Glob first, then read only the hits, with offset/limit for any file over ~150 lines. Skip re-reading files already in context. Grep generated files (`frontend/src/api/schema.ts`, `backend/openapi/*.json`, migration `*.Designer.cs`, `AppDbContextModelSnapshot.cs`), never read them whole.
- Quiet commands; every command that can print more than ~20 lines ends in `| grep` or `| tail`; report counts and failures only: `dotnet build --nologo -v q 2>&1 | grep -E "error|warning CS" | head`; `dotnet test --nologo -v q --filter <Class or R##>` while working, the full suite once at the end; `npm run build 2>&1 | tail -20`; `docker compose up -d --build 2>&1 | tail -5`; `git diff --stat` before single-file diffs.
- UI checks: one screenshot per layout, cropped to the changed area before reading it (screenshots are full-page: 2560×1440 desktop, 3× phone).
- Targeted edits, not file rewrites. Replies point to `file:line` and give results, not pasted code or narration.

## Subagents
- `.claude/settings.json` sets `opusplan`: plan in plan mode (Opus), then carry out the approved plan in the same session (Sonnet).
- Delegate only wide searches (`Explore`, `model: haiku`) and full test/build/Docker runs (`model: haiku`, failures only).
- Brief each subagent with the exact files, doc sections and rules; it reports conclusions with `file:line`, never raw output, logs or pasted code.
- Start a fresh session after each milestone step; save its state to memory first.
- Review each subagent's `git diff`; check each review finding (`/code-review`, a subagent) against the code before fixing it, and say when one is wrong.

## Code rules
1. **Small, targeted changes:** only what the task needs; no drive-by refactors, renames or reformatting.
2. **Feature folders:** `Modules/<Module>/Features/<Feature>/` (backend), `src/features/<feature>/` (frontend).
3. **Module boundaries:** modules depend on Ledger, never the reverse; cross-module calls go through `Modules/<Name>/Public`.
4. **Money logic** lives in a module's `Domain` and in SQL for reports; the frontend displays totals from the server.
5. **Money behavior changes** cite their rule (R##) and add or update a test named after it, written first and seen failing. No rule covers it: propose one first.
6. **Money is `decimal` / `numeric(19,4)`**, never floating point.
7. **New dependency** (NuGet or npm): add a `docs/decisions.md` entry saying why.
8. **The API client is generated:** regenerate `frontend/src/api/` with `npm run api`; never hand-edit it.
9. **UI is built from `frontend/src/design/` tokens and components only;** amounts always via `Money`. Follow `docs/design.md` exactly: each token for its listed use (e.g. `warning` for archive, sign out, form errors), its patterns and sizes everywhere. What it doesn't cover gets added to `design.md` and `/design` in the same change (D130). Mockups go on the matching page of the existing design file, "FinanceTracker visual directions", never in a new artifact (L10).
10. **Docs change with the code** when behavior, features or decisions change; any new or changed command or setup step goes into `README.md` (D107).
11. **Comments:** at most one sentence (a bit more for a complex function), no ending period or question mark, no doc references (D##, R##, M#, `§`, file names). Test names may carry a rule number (D108).
12. **React effects use a block body** (`useEffect(() => { … })`): an arrow's return value becomes the cleanup, and `scrollIntoView` returns a promise, which once blanked a page. Test menus with real pointer clicks (`ui-check.mjs --click`) and watch for page errors (L05).

## Gotchas
- A cell that sticks out past its row (`CellButton` with `-mr-2.5`) needs no `overflow-hidden` parent on that layout: the clip cuts its box, and focusing it scrolls the row sideways so labels lose their first letter (L06).
- iPhone Safari 18 doesn't stretch items inside a `<button>` flex column: give them `w-full`. `ui-check.mjs` runs Chrome and won't show it (L09).
- A swiped card needs `touch-none`: with `touch-pan-y`, iPhone takes a slightly slanted swipe as a scroll and cancels it (L11).
- A `FinanceTracker.Api` process you didn't start can lock `backend/src/FinanceTracker.Api/bin/`: ask me to close it; never build elsewhere (`--artifacts-path` breaks `ModuleBoundaryTests`) (L07).
- Connect to a database port on this PC as `127.0.0.1`, never `localhost`: Docker listens on IPv4 only, and Windows spends 2 s on IPv6 for each new connection, so pages stall now and then (L14).
- API tests use the real clock, and test-ledger dates (2027) are in the future: build "today"-sensitive tests from `TimeProvider.System.GetLocalNow()` (L08).
- `.gitignore` matching is case-insensitive on Windows (`backups/` once hid `Platform/Backups/`); after adding a folder, check `git status --untracked-files=all` lists its files (L04).

## Git
1. **Never push or open pull requests**; give me the commands. A `pre-push` hook blocks pushes.
2. **Commit only when I ask.**
3. **Ask before rewriting history or discarding work:** `--force`, `reset --hard`, `rebase`, `commit --amend`, `checkout -- <file>`, `clean`, deleting branches.
4. Never commit secrets, `.env`, backups or data exports.
5. **CRLF line endings**, enforced by `.gitattributes`; LF only for files run in Linux containers (`*.sh`, `Dockerfile`) and the generated OpenAPI document and API types (add new exceptions there). A hook fixes line endings when each turn ends; don't check them yourself.

## Security
- Logs never contain amounts, descriptions or tokens.
- PostgreSQL stays inside Docker and Tailscale Funnel stays off; only the test database listens, on 127.0.0.1 (D113).
- **My sensitive information never enters the chat (L12):** names (mine or other people's), amounts, balances, accounts, employer, transactions, passwords and keys, by any route: screenshots, page text, element search, scripts, file reads, logs, database queries. Before opening a page or file that may hold them (Rocket Money, the bank, the everyday app and its database, exports, `.env`), say how you will hide or leave them out; hide first, have a script confirm it by returning only yes or no, then look. Return only counts, labels or percentages, use made-up numbers in examples, and if it can't be hidden, stop and ask me.
- Tests and examples use the test ledger in `docs/ledger-rules.md`, never real financial data.
