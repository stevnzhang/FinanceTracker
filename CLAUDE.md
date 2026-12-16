# FinanceTracker: instructions for coding agents

A single-user, self-hosted budgeting app (ASP.NET Core + PostgreSQL + React/TypeScript) that will grow into a personal finance platform. Read the doc that covers your task before changing anything:

- `docs/product.md`: goal, feature IDs (MoSCoW), milestones, screen specs
- `docs/ledger-rules.md`: **how money behaves** (rules R01–R28, glossary, test ledger)
- `docs/architecture.md`: modules, folder layout, conventions
- `docs/design.md`: UX principles, patterns, design system
- `docs/decisions.md`: **everything already decided**, my working preferences, open questions, lessons learned. Read it every session.

## How to work
**Check `docs/decisions.md` before asking me anything.** If it's already answered, follow the answer. When I answer a new product, design, business or technical question, or correct a mistake, record it there in the same change.

1. **Plan before non-trivial work.** If a task has 3+ steps, touches more than one module, or involves an architectural or money-rule decision, plan first and get approval before editing. Simple, obvious fixes don't need a plan.
2. **Stop and re-plan when things go sideways.** If an approach isn't working, or you find the task is bigger than planned, stop and explain. Don't keep pushing.
3. **Fix root causes.** No temporary workarounds, silenced errors or skipped tests. If a proper fix is out of scope, say so instead of patching over it.
4. **Bugs:** when the cause is clear from errors, logs or failing tests, fix it without asking for hand-holding. Ask first if the fix would change money behavior, a documented decision or the data model.
5. **Prove it before calling it done.** Run the relevant tests and builds, and show the result. For UI changes, check the screen itself. If something couldn't be verified, say so plainly.
   After every code change, once tests and builds pass, rebuild and restart the app with `docker compose up -d --build` so my desktop and phone show it, then confirm the app started cleanly (`docker compose ps`, `docker compose logs app`) (D129).
6. **Challenge your own work before presenting it.** For non-trivial changes, ask whether there's a simpler solution that touches less code. Prefer it.
7. **Explain changes in plain language:** what changed, why, and anything I should check.

## Code rules
1. **Small, targeted changes.** Change only what the task needs. No drive-by refactors, renames or reformatting.
2. **Feature folders.** New behavior goes in its own folder: `Modules/<Module>/Features/<Feature>/` (backend) or `src/features/<feature>/` (frontend).
3. **Module boundaries.** Other modules depend on Ledger, never the reverse. Cross-module calls go only through `Modules/<Name>/Public`.
4. **Money logic** lives in `Modules/Ledger/Domain` (or a module's `Domain` folder) and in SQL for reports. Never put it in UI components, and never calculate totals in the frontend.
5. **Any change to money behavior** must cite the rule number (R##) it implements and add or update a test named after that rule. If no rule covers it, stop and propose a rule first.
6. **No floating point for money.** Use `decimal` / `numeric(19,4)`.
7. **No new dependency** (NuGet or npm) without an entry in `docs/decisions.md` explaining why.
8. **The frontend API client is generated.** Never hand-edit `frontend/src/api/`; regenerate it.
9. **UI uses only design tokens and components** from `frontend/src/design/`. No one-off colors or sizes. Amounts are always shown with `Money`. **Follow `docs/design.md`** for how every screen looks: use each token for what its table says it's for (for example `warning` for archive, sign out and form errors) and follow its patterns and sizes. If a screen needs something the design system doesn't cover, add it to `docs/design.md` in the same change instead of improvising (D130).
10. **Update docs in the same change** when behavior, features or decisions change. **`README.md` is the owner's manual:** when a change adds or changes a command, a setup step or anything needed to run the app, update it in the same change (D107).
11. **Code comments are short and plain:** at most one sentence (a little more only for a complex function), no ending period or question mark, and never a reference to the docs (no D##, R##, M#, `§`, or doc file names). Test names may still carry a rule number, as rule 5 requires (D108).

## Git
1. **Never push or open pull requests.** Not to any remote or branch, for any reason. I do both myself; give me the commands instead. A local `pre-push` hook blocks pushes.
2. **Commit only when I ask.** Leave changes uncommitted otherwise.
3. **Never rewrite history or discard work without asking:** no `--force`, `reset --hard`, `rebase`, `commit --amend`, `checkout -- <file>`, `clean`, or deleting branches.
4. Never commit secrets, `.env` files, backups or data exports.
5. **Line endings are CRLF (Windows).** Write every text file with CRLF. `.gitattributes` enforces it; the exceptions are files that run inside Linux containers (`*.sh`, `Dockerfile`) and the generated OpenAPI document and API types, which stay LF. Add new exceptions to `.gitattributes`, not by hand.

## Security
- Never log amounts, descriptions or tokens.
- Never expose the app's PostgreSQL outside Docker or enable Tailscale Funnel. The only exception is the test database, which listens on 127.0.0.1 only (D113).
- Never use real financial data in tests or examples; use the test ledger in `docs/ledger-rules.md`.

## Commands
Every command (development, Docker, Tailscale, backups) is in `README.md`, the owner's manual. Docker Desktop must be running for `dotnet test`; the backup tests also need the PostgreSQL 18 command-line tools (README, first-time setup).

## Lessons learned
Lessons are recorded in `docs/decisions.md` §6. When a lesson becomes a permanent rule, add it to the rules above.
