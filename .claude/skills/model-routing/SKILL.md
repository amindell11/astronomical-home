---
name: model-routing
description: Pick which model does a piece of work and how to hand it over without wasting cache. Use before delegating any task, starting a subagent or consult, or when a task's kind (3D, 2D art, copy, review, trivial edit, planning) differs from what the current session is good at.
---

# Model routing

The owner's standing assignment of work to models. It applies whenever the
user hasn't named a model; a named model always wins. Existing repo law that
names a worker (the PR loop's Grok-first build step, `design-consult`'s
consultant table) still governs its own step; this skill decides everything
those don't.

## Who does what

| Work | Model | Never / caveat |
| --- | --- | --- |
| 3D: Blender models, blockouts, textures | **Astra** | — |
| 2D design and art: UI, concepts, looks, layout | **Fable** | 3D only in a pinch, when Astra is out |
| Copy: lines, names, flavour text, creative ideation | **Muse** | — |
| Code review, bug hunts, correctness checks | **Sol** | Never visual work; weak on architecture and organisation, so pair a structural question with Opus |
| Planning major builds and refactors; foreman over other workers | **Opus** | Plans and briefs; the build itself goes to a worker. Weak at 3D |
| Trivial, well-scoped work: renames, scoped builds, housekeeping, mechanical sweeps | **Grok** | Follows a brief word for word, so the brief must already be right. A build Grok can't finish falls back to Sol (wiring pending in #1943; until then the PR loop's Opus fallback stands) |
| Talking with the user: grilling, design discussion, orientation | **Neon** | Leans on Opus (architecture) and Sol (code facts) for grounding rather than answering from memory. A session opened on another model carries on in place |

A task spanning two rows gets split into one slice per row, each sent to its
model. A slice that fits no row goes to Opus.

## Where each model lives

`orchestrator_capabilities` is the live catalogue; check it once per thread
before the first cross-provider delegation.

- **Opus, Fable** — the Agent tool (`model: "opus"` / `"fable"`). Same
  provider as a Claude session, so no `delegate_task` needed.
- **Astra, Sol** — `delegate_task`, provider `codex`, model `gpt-6.2-astra` /
  `gpt-6.2-sol`.
- **Grok** — builds in the PR loop use `scripts/grok_worker.py` (PR-loop skill
  Step 2). Other trivial work: `delegate_task`, provider `cursor`, model
  `grok-4.7`.
- **Muse** — `delegate_task`, provider `muse`, model `muse-wonder-full-1.0`.
- **Neon** — the model the owner opens user-facing threads on (provider
  `antigravity`, `gemini-4-neon`). Agents don't switch a thread to it.

## Cache

Every provider caches the prompt prefix it has already seen, per model. The
routing must keep those prefixes warm.

- **The session's model is fixed for its life.** Switching the main thread's
  model makes the next turn re-read the whole history uncached. When the work
  shifts kind, delegate the slice; keep the thread where it is.
- **Lean briefs.** A fresh child pays only for its brief. Point at files,
  issues and docs by path instead of pasting them; send the slice, its
  completion criterion and the verify command — nothing from the parent's
  history the slice doesn't need.
- **One warm child per workstream.** Follow-up rounds on the same slice (a
  fix after review, the next pass of the same asset, the next batch of the
  same sweep) go to the child that did the last round: `SendMessage` for an
  Agent-tool subagent, `t3_thread_send` for a `delegate_task` child. A new
  child is for independent work.
- **Reviews start fresh.** A review or re-check is a new child every time —
  independence is worth more than its cache.
- **Batch by model.** Several slices for the same model go to one child in
  sequence, not one child each.
- **Inline beats a hop.** Work that is a handful of tool calls stays in the
  current session whatever its row; a delegation costs a brief and a cold
  start.
