---
name: improve-codebase-architecture
description: Scan a codebase for deepening opportunities, present them as a visual HTML report, then grill through whichever one you pick.
source: https://github.com/mattpocock/skills/tree/7dd7987c1ed67ba8703b93955830fc755546ec21/skills/engineering/improve-codebase-architecture
license: MIT
---

> Project rules in AGENTS.md and CLAUDE.md win where this skill differs. Copied from `source` above and edited for FrostLens ([list](../README.md)).

# Improve Codebase Architecture

Surface architectural friction and propose **deepening opportunities**: refactors that turn shallow modules into deep ones. The aim is testability and AI-navigability.

This command is _informed_ by the project's domain model and built on a shared design vocabulary:

- Use the `codebase-design` skill for the architecture vocabulary (**module**, **interface**, **depth**, **seam**, **adapter**, **leverage**, **locality**) and its principles (the deletion test, "the interface is the test surface", "one adapter = hypothetical seam, two = real"). Use these terms exactly in every suggestion, and don't drift into "component," "service," "API," or "boundary."
- The source map in CLAUDE.md (and README.md for player-facing names) gives the domain language: the hold lifecycle, worn slot, reference, fit, preset. `docs/decisions.md` (once it exists), CLAUDE.md and project memory record owner decisions this command should not re-litigate.

## Process

### 1. Explore

**Scope before you scan: YAGNI.** Deepening a module pays off by making future changes to it easier, so put extra weight on the parts of the codebase that have recently changed. Decide *where* to look before you look:

- If the user named a direction (a module, a subsystem, a pain point), take it, and skip the inference below.
- Otherwise, walk back a good stretch of the commit history (`git log --oneline`) to find the codebase's hot spots, the files and areas that keep coming up, and let those paths pull your attention first. If the changes are scattered with no clear hot spot, widen the net.

Read the architecture rows and owner decisions for the area you're touching first.

Then walk the codebase yourself. Don't follow rigid heuristics; explore organically and note where you experience friction:

- Where does understanding one concept require bouncing between many small modules?
- Where are modules **shallow**, with an interface nearly as complex as the implementation?
- Where have pure functions been extracted just for testability, but the real bugs hide in how they're called (no **locality**)?
- Where do tightly-coupled modules leak across their seams?
- Which parts of the codebase are untested, or hard to test through their current interface?

Apply the **deletion test** to anything you suspect is shallow: would deleting it concentrate complexity, or just move it? A "yes, concentrates" is the signal you want.

### 2. Present candidates as an HTML report

Write one self-contained HTML page so nothing lands in the repo: `/mnt/project-files/<topic>/architecture-review.html` in a project thread, otherwise the OS temp directory. Attach it to your reply. It is the plan's one-page visual explainer (AGENTS.md: design before code).

Use inline CSS and hand-drawn inline SVG only: no CDN scripts or fonts, since the page must open offline and load nothing from other sites. Keep it under 15 KB. Each candidate gets a **before/after visualisation**. Be visual.

For each candidate, render a card with:

- **Files**: which files/modules are involved
- **Problem**: why the current architecture is causing friction
- **Solution**: plain English description of what would change
- **Benefits**: explained in terms of locality and leverage, and how tests would improve
- **Before / After diagram**: side-by-side, custom-drawn, illustrating the shallowness and the deepening
- **Recommendation strength**: one of `Strong`, `Worth exploring`, `Speculative`, rendered as a badge

End the report with a **Top recommendation** section: which candidate you'd tackle first and why.

**Use the source map's names for the domain, and the `codebase-design` vocabulary for the architecture.** If the guide calls it "the worn slot," talk about "the worn slot module," not "the WornBoundsHelper," and not "the slot service."

**Decision conflicts**: if a candidate contradicts an owner decision, only surface it when the friction is real enough to ask the owner again. Mark it clearly in the card (e.g. a warning callout: _"contradicts the decision to keep one screen read per keypress, but worth reopening because…"_). Don't list every theoretical refactor a decision forbids.

Do NOT propose interfaces yet. After the file is written, ask the user: "Which of these would you like to explore?"

### 3. Grilling loop

Once the user picks a candidate, use the `grilling` skill. Walk the decision tree with them: constraints, dependencies, the shape of the deepened module, what sits behind the seam, what tests survive.

As decisions crystallize:

- **Naming a deepened module after a concept the source map lacks?** Put the new row in the build plan, so the build PR adds it to the source map in CLAUDE.md.
- **User rejects the candidate with a load-bearing reason?** Offer to record it in `docs/decisions.md`, so future reviews don't re-suggest it. Only offer when a future explorer would need the reason; skip ephemeral ones ("not worth it right now") and self-evident ones.
- **Want alternative interfaces for the deepened module?** Sketch two or three radically different ones yourself and compare them on depth, locality and seam placement.

The output is a build-ready plan for an Opus thread; an audit thread doesn't change code itself.
