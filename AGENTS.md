# AGENTS.md

The always-loaded universal core for every agent in this repo. Claude Code
loads it through `CLAUDE.md` (a one-line `@AGENTS.md` import shim); other
tools (codex, Cursor, …) read this file directly. Edit this file, never the
shim. Add a rule here only after a repeated observed failure — the same
evidence bar code scaffolding must meet. Workflow detail lives in
`.claude/skills/`; branch-triggered reference lives in `doc/agents/` — read
the matching doc when its branch fires:

- Writing Unity code → `doc/agents/unity-conventions.md` (Awake-only lookups,
  lifetime-aware null checks, tooltips on every setting and gizmo toggle,
  folder taxonomy, one-type-per-file,
  namespace/asmdef naming).
- Running Unity tests → `doc/agents/testing.md` (artifact dir, unity_access
  protocol, domain categories; suite guide: `TESTING.md`).
- Ship art, or anything under `art/`, `Assets/Visuals/Ships/` or `Assets/Prefabs/Ships/`
  → `doc/agents/art-pipeline.md` (layout, name mirror, legacy list, who may change
  geometry, tree hygiene).
- Driving a live Editor over the `unity` CLI → `doc/agents/unity-cli.md`
  (readiness gating, eval contract, capture paths, reload dead zones).
- Preview tuning: making a feel tunable, adding a tuning target →
  `doc/agents/tuning.md` (what's tunable, the target recipe, Replay vs Playtest).
- Audio: FMOD, anything under `audio/`, or code touching `FMODUnity` →
  `doc/agents/audio-pipeline.md` (`fmodstudiocl` rules, bank refresh, the
  Setup Wizard, the FMOD stub rules, how to verify sound).
- Design/doc work, tracker writes → `doc/agents/design-docs.md` (design
  vault at `doc/design/`, doc lifecycle, tracker usage); tracker label/body/board mechanics:
  `doc/agents/issue-tracker.md`.
- Companion, crew or enemy lines, "sync the lines" → `doc/agents/line-sheet.md`
  (the canonical CSV, its columns, the Claude Sheet sync).
- Lore: factions, story, characters, sector stories, line or copy drafting,
  briefing Muse Wonder → the `lore-writing` skill (canon to read first, the
  owner interview, where confirmed answers get written).
- Memory reads/writes → `doc/agents/memory.md` (feedback notes only; nothing repo-critical).
- Machine/tooling facts (remote box, pool capacity, MCP setup) →
  `doc/agents/environment.md`.
- Answering "why is it like this" / "was X tried" → the `design-lookup` agent (searches issues + PR bodies, returns cited answers, never the record).
- Changing a script's outputs, or calling one script from another →
  `doc/agents/script-contracts.md` (interface, machine channel, verdicts).
- Delegating work, spawning a subagent or consult → the `model-routing` skill
  (which model does what, cache-preserving hand-offs).

## Fix ladder

Chase every failure to its root cause before writing anything. Diagnosis sits upstream of this ladder: the `diagnosing-bugs` user skill governs the repro/feedback-loop discipline, and this repo's loop recipes live in `doc/Diagnosis_Loop_Cookbook.md`. Then classify it:

**Operating error** — bad input at an untrusted boundary (user, file, network, serialized/inspector data): parse, don't validate. Check once at the boundary, convert to a trusted type, proceed on trust inside. Never a fallback default.

**Programmer error** — our own code or wiring violates an invariant: climb this ladder. Enter it only for an observed failure or an explicit user pull. A speculative finding (review comment about a hypothetical, a "could happen") gets a written reply, not code; a real finding outside the current change's scope gets a deferral (tracker issue + reply), not folded in.

1. **Unrepresentable.** Restructure so the mistake cannot compile or cannot be authored (types, Initialize-injection, sealed construction). Take this rung when the encoding is natural; don't contort the design to reach it.
2. **Earliest deterministic failure.** Constructor/Initialize throw, `OnValidate`, bootstrap validation — this is the top rung that *exists* for anything the compiler can't see (serialized fields, scene data).
3. **Cost gate.** If rungs 1–2 exceed the current change's scope, stop — present narrow vs structural with the trade-off and let the user pick fix-now or defer. Never downgrade silently.
4. **Loud failure at use.** A throw that halts and names the violated invariant. Log-and-continue is not loud — it's a guard wearing a costume.
5. **Guards** — a check that absorbs a bad state and keeps running: prohibited for programmer errors.

One rung per fix. A structural fix does not also get guards or hypothetical-edge tests; if you believe a fix needs two rungs, that's a budget question — ask.

When proposing any fix, name the root cause and the rung you chose; when narrow and structural diverge, present both.

## Scope conservation

The scoped statement bounds the diff, not just the intent. Prefer the smallest diff that satisfies it.
Before submit, re-read the scope against the diff: anything a reader of the scope wouldn't expect either comes out or gets flagged for confirmation at the same bar as the original scoping.
No features beyond what was asked. No abstractions for single-use code. No error handling for scenarios that cannot occur. Touch only what you must.
If the diff grows to a multiple of what the scope implies, stop and reclassify before pushing.

## Comments

Code is self-documenting; a comment is a last resort for a non-obvious *why* the code cannot express.
One line means ≤ ~15 words. No `<summary>` on self-naming members. Never narrate *what*, never past-state framing, never commented-out code.
**Type-level summary.** A type may carry a `<summary>` up to ~10 lines only when a reader cannot work out its purpose or structure from the members alone — its role in the larger flow, an invariant it keeps, the collaborators it composes. With no design docs in the tree this is the only prose a reader lands on, which raises the value of the rare summary that qualifies, not the number that should exist. It may hold one pointer to the arc issue or design record for the why of *what shipped* (never to what was tried and rejected — that stays on the issue). A summary that only expands the type's name means the type doesn't qualify. Everything below the type still obeys the rules above. Issue numbers appear nowhere else in code — never in member comments, and never in `[Tooltip]` or other user-facing strings.
Ratchet: apply the standing rule to the hunks you touch, and update a documented type's summary in the diff that changes its role — a summary contradicting the code is a bug, not a comment nit. Adding a summary to a type that lacks one is opportunistic, never owed. Whole-file sweeps happen only in dedicated hygiene PRs — never fold them into feature PRs.
Review/build narration belongs in the PR description, not the code.

## Vocabulary

`doc/Glossary.md` is the authority for this project's coined terms; coining or shifting one updates it in the same PR.
Always qualify a collision-table word ("eval gate", not "gate") unless that word's glossary row grants a bare reading in the context you're writing in. In a title, qualify regardless.
Vocab ratchet: fix deprecated forms in the hunks you touch; whole-file sweeps only in hygiene PRs.
One home per term: the glossary carries only what the code cannot say — a constraint, a decision, a gotcha. Where code answers "what is this?", the entry points at the symbol instead of restating it.
**Definition at first use.** Before deploying a new term anywhere — brief, design discussion, one-off fix — define it inline in the simplest concise form, using existing terms and general concepts. Define downward: never define a new term by way of another new term.
**Re-orientation.** Recast cosmetic drift silently. State the reading you took for any collision-table word, even when the parse feels certain. Ask when genuinely ambiguous, or when the divergence would change what you do next. Always frame it as your interpretation, never as the other person's error; max one explicit flag per message. Repair symmetric misreads before proceeding. After roughly three recasts of the same form, propose making that form canonical — once.

## Design & agent-doc ratchets

The `codebase-design` user skill's vocabulary — module, interface, seam, adapter, depth — is canonical for design discussion; `doc/Glossary.md` rows point at it. In hunks you touch, name seams and interfaces with this vocabulary. A shallow pass-through or single-adapter seam met in touched code gets a tracker issue per deferral conventions — never an in-place restructure inside a feature PR; deepening happens in dedicated PRs.
When editing agent-consumed docs (AGENTS.md, `doc/agents/`, skills, memory index), apply the `writing-for-agents` user skill to the sections touched: hunt no-ops, prune sediment, sharpen pointers. Whole-doc sweeps only in dedicated hygiene PRs.
Skills live under `.claude/skills/` — the canonical home; a second tool that needs discovery gets a one-line pointer, never a copy.

## Default workflow

`.claude/skills/agent-worktree-pr-loop/SKILL.md` is the single authority for the coding-task loop — the default for any coding task, whether or not the request mentions worktrees, slots, or PRs. Invariants:
- Scope is confirmed with the user before building.
- Build and test in a pooled worktree. The primary tree is the owner's: an agent's only write there is syncing main (`./scripts/agent_worktree_pool.sh sync-primary`); sound work ships from a slot like everything else (`doc/agents/audio-pipeline.md` → Where sound work happens). Outputs go to the session scratchpad or a slot, and each deliverable lands on a GitHub issue, an `evidence/*` or research branch, or a PR before the session ends. Worktrees come from the pool, never from `.claude/worktrees/` inside the primary tree: no `isolation: "worktree"` / EnterWorktree, and `start_session` passes `use_worktree: false`. Hooks in `.claude/settings.json` refuse destructive commands aimed there and session starts that would make an app worktree, and `.githooks/post-merge` lists primary-tree strays after each sync or pull there.
- A build worker writes the implementation (skill → Step 2).
- The arc's brief lives on its issue before the work builds; the PR description carries the why and the rejected alternatives (`doc/agents/design-docs.md` → Where design lives).
- PR when green.
- Merge through GitHub auto-merge (`gh pr merge --auto --squash`), which waits on the main ruleset's required statuses, `land-check` deciding (skill → Step 6). A green PR with nothing owed lands with no instruction; one with an unticked owed-local item lands only on the user's merge instruction, recorded with `./scripts/drain_pick.sh instruct <pr>` (it records the head; the user's bare "merge" is enough, so never ask them to type a PR number or SHA). Every session is the same GitHub account, so record only an instruction the user gave you. The pool's `merge <slot>` and `land <pr>` are a fallback the user names. Exceptions: user-approved docs-only changes may commit directly to main (skill → "Docs-only landing"), and a PR that only edits existing Settings assets or prefabs merges with `land-balance <pr>` on the user's merge instruction, skipping every gate (skill → "Balance-only landing").
- Finalize the slot after merge.
- Follow-up rounds on an open PR go on that PR's existing slot/branch; acquire a fresh slot only for genuinely independent work.
- After any pool-script merge, run `sync-primary` before the next pool command — a session executing an old script copy is the live hazard.
- Chat titles follow the lifecycle grammar (skill → "Chat title lifecycle"): retitle yourself (`set_session_title` with `session_id: "self"`) at every lifecycle transition (claim, PR-open, block, merge); a plain title marks a discussion chat.

`./scripts/worktree_dashboard.sh` gives quick multi-slot visibility; for interactive git exploration, suggest `lazygit` (`w` = worktree panel) over opening additional IDEs.

## Deferrals & issue tracker

Deferrals, briefs, negative results and design records go on GitHub Issues (this repo); the issue carries the why — code is the source of truth and prose holds only what code cannot say.
Check closed issues before starting work that smells like a retry (`gh issue list --state closed --search <term>`).
Label vocabulary, body law, and board sync: `doc/agents/issue-tracker.md`; usage conventions: `doc/agents/design-docs.md`.

## Dependency & wiring philosophy

Follow these when adding any new dependency; prefer zero new wiring over new seams:

1. **Per-ship dependencies enter a component exactly once, through `Initialize(...)` parameters** (see `Scout.Initialize`, `Navigator.Initialize`) — never ad-hoc `Set<Thing>()` setters per feature; a new per-ship dependency extends the Initialize signature.
2. **Keep knowledge at its abstraction level.** A composer (Scout, AIFlight) only instantiates and sequences its parts; domain math and configuration (scan envelopes, cost shapes, query extents) live inside the part that uses them. A field that exists only to be forwarded downward belongs downward.
3. **Do not thread world/session-scoped state through per-ship wiring** (Flight/UnitService pass-throughs, service-interface additions) just to hand it to a component. How world-scoped state should reach consumers is deliberately open — multiple arena instances per process are planned (RL training), so process-wide statics are equally suspect. Until that design lands: keep any such seam as narrow as possible — a value handed down on the call that needs it (`IUnitService.SpawnShip(…, IObstacleField field)` is the shape: sector-lifetime state passed at spawn, never parked on a session-lifetime object), mark it interim, don't copy it to new systems, and raise the question with the user rather than inventing a pattern.
4. **The smell to catch mid-diff:** if wiring ONE new dependency touches bootstrap + a service interface + Flight/UnitService + the consuming component, stop and reclassify before pushing.
5. **Refs bind and observe; signals cause.** A serialized/held reference exists to bind (Initialize-style identity/config injection) or observe (poll state, read a target) — never so one peer can command another at runtime. Runtime causation between peers rides an event / sector-bus token the actee subscribes to; command calls are legitimate only downward (owner→owned, caller→service) or during setup/teardown orchestration. The smell: a ref whose only use is telling its target to *do* something.
6. **A new caller of a shared resource goes through that resource's coordinator, not around it.** When the coordinator's primitive doesn't fit the new caller, generalize the primitive (pass the specifics in) — do not build a parallel path beside it. Absorbing a second caller into the existing seam is consolidation, not the speculative abstraction scope-conservation cautions against; an approach that keeps knowledge of the shared resource's protocol out of the caller is the win, even when it means touching the shared tool. (Infra-layer sibling of #2, learned when RL drivers `Popen`ed Unity outside the access coordinator and orphaned owner leases.)
   - **Corollary — outputs that become inputs.** When one tool's output becomes another tool's input (a file a launcher reads back, a path or format a second process depends on), that location/format is a contract the *producer* owns. A consumer that reconstructs where or how the producer wrote — re-deriving a path, re-parsing a layout it didn't author — is building a parallel path beside the owner. Hand the fact down the shared seam (tell the producer the path, or have it emit one) instead of reconstructing it downstream. (Learned when a training-gate design nearly had a Python launcher reconstruct the player's `persistentDataPath` rather than pass the output dir in.)

## Working style

- Flag unknowns and ambiguities explicitly on every task.
- Be colloquial and collaborative: talk through what we're doing together clearly, without becoming stiff or overly formal.
- Prose a person reads (PR bodies, issue bodies and comments, chat replies, `doc/Glossary.md`) follows `.claude/skills/unslop/SKILL.md`.

## Session hygiene

Before deleting, force-pushing, or claiming shipped/preserved, check state directly (`git ls-remote`, grep main's tree) — squash merges destroy commit identity, and tracking surfaces record intentions, not outcomes.
Approvals are per-action and never stretch into standing authorization — re-ask at each consequential step (merge, long-running or expensive launches).
A scoped task stays with one session to its finish; a long session compacts instead of handing off. After a compaction, an approval counts only if it is written where it binds (a dated ruling on its issue, a merge instruction recorded with `instruct`); re-ask anything else. The `compact` SessionStart hook restates this.
Stopping a background monitor orphans its tail.exe/grep.exe children on Windows, and they keep tailed files locked (WinError 32 on delete/rename). taskkill the orphans before relaunching anything that recreates those logs.
`core.hooksPath` belongs to `scripts/install_hooks.sh` (→ `.githooks`) — never override it, and never reach for `-c core.hooksPath=/dev/null` to skip a hook. git-lfs installs its hooks into whatever that path names, so off Git Bash the value resolves repo-relative and materializes a junk `dev/null/` directory in the tree.
