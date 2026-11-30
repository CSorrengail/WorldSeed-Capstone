# WorldSeed Project Status

## Approved MVP Status

**In progress.** On 2026-11-13 the owner approved decision 0015, replacing the
creature-focused demonstration as the active MVP finish line. The class MVP is
now the complete experienced-designer workflow from several loose files to a
substantially fleshed-out TTRPG with cohesive rules, expanded systems and
game-specific content, mechanical/schema validation, preserved decisions, and organized readable
publication. The completed creature slice remains verified evidence for the
architecture; it is not described as the completed WorldSeed MVP.

**Owner scope amendment, 2026-11-19 (decision 0016):** Balance evaluation is
the first stretch goal after the complete MVP, if time and usage permit.
Missing balance profiles or evaluation coverage do not block MVP acceptance.
Mechanical/schema validation remains required. Preserve existing balance
functionality and clearly identify unevaluated content; do not spend MVP
implementation cycles expanding balance features.

Standalone testing and status commits were consolidated locally on 2026-11-07.
QA reports retain the original commit IDs they actually tested; rewriting commit
parents changed the equivalent IDs on `main`. The pre-consolidation history is
preserved at `backup/main-before-test-doc-squash-20261107`.

## Current Development Task

**Nontechnical Schema Clarification And Designer Choices (2026-11-30),
cumulative iteration 35, `acd93c4`.** Owner reported an Acolyte language-choice
rule prompting for technical content-type fields/ID/name. Prompt now assigns
implementation representation to WorldSeed; a guard retries detected technical
questions internally and safely fails repeated ones rather than exposing them.
Genuine questions about missing game decisions remain supported. This detection
is heuristic, not a guarantee that every possible technical paraphrase is caught.

Ask Later persists an incomplete/deferred outcome and keeps the selected rule(s)
queued while processing other items; pressing Process Queue starts a fresh pass
and retries deferred items. No Answer Needed records a designer text-only choice,
without changing the rule text or creating a structure, then continues. Both save
before dismissing the question; failures retain the pending question. Global
discovery can skip the pending plan. Clarification-request popup architecture is
otherwise unchanged; these buttons are on the Schema tab clarification panel.

Developer checks: two technical/game-question tests and two headless choice tests
passed. Independent QA verified exact `acd93c4`: 60 SchemaTranslation tests passed, one
live-model opt-in skipped, and 20 scoped discovery/clarification headless checks
passed. Evidence at
`artifacts/qa/20261130-schema-question-options`. No live model calls, user-data
writes, or process termination. Latest verified functional revision: `acd93c4`.
This bounded fix cycle is complete. Prior queue/discovery and current clarification
notes are consolidated in one documentation commit; real-model case remains for
manual retry after rebuilding.

**Unfinished-Only Schema Discovery (2026-11-30), cumulative iteration 34,
`645a413`.** Owner requested whole-project builds exclude completed rules using
the same criterion as Hide Completed Rules. Discovery now filters on current
`IsSchemaProcessed` assessments regardless of checkbox state. Empty unfinished
scope makes no model requests. Explicit manual queue processing is unchanged;
designers may still deliberately queue a completed rule. Legacy citations/name
matches remain unassessed, not automatically complete. No Content/Game Data
features changed. Independent QA passed all 16 scoped schema tests on exact `645a413`; evidence:
`artifacts/qa/20261130-unfinished-schema/report.md`. This bugfix cycle is complete.
Latest verified functional revision: `645a413`. No live model calls or user-data
writes; no unrelated development started. Testing notes await the next batched
documentation commit.

**Sequential Schema Queue And Cohesive Intake (2026-11-30), cumulative
iterations 32–33, `2c32d64` and `6fd258a`, with corrections `5442cde` and
`c88e06b`.** Owner authorized work with 94%
five-hour / 99% weekly allowance. The exposed queue now only schedules the
individual rule processor, with a fixed list for each pass. Whole-project
discovery is separate and collapsed; it never determines the queue scope.
Stop After Current Rule awaits the active request/validation/save, retaining
remaining items for another pass. Failed items stay queued without being retried
indefinitely in that pass; independent items continue, with a final failure
summary. Clarification still pauses the queue to preserve answer ownership.
Per-item position and elapsed time are displayed.

Source citation anchors and saved project records are unchanged. New extraction
uses paragraph grouping and heading context with a bounded 12-passage/4,800-
character target budget, retaining the existing split/recovery/output limits.
Working-rule preparation can combine compatible statements for the same mechanic
with all supporting citations. Existing saved rules are not automatically merged
or renumbered. This is not a claim of a measured full-corpus speedup or model
semantic correctness; long lists/tables may still require bounded fragments.

Independent QA initially found four old-boundary fixture failures. The 12-passage
request budget now also permits 12 rules within the unchanged 3,200-token output
cap, avoiding unnecessary retries on twelve distinct mechanics. Fixtures retain
citation, coverage, metadata and neighboring-context assertions with updated
boundaries. Corrected `5442cde` passed 27 RuleDrafting, 27 WorkingRules, and 13 scoped
headless checks. Queue actions now wrap on narrow windows (`c88e06b`), with final 13/13 focused
headless checks passing on exact `c88e06b`. Evidence: `artifacts/qa/20261130-queue-ingestion`.
Advisor found no material architecture blocker; GREEN on grouping/provenance and
compatible formalization. No live-model calls, application termination, or user-data
writes. Latest verified revision: `c88e06b`. This bounded cycle is complete; next action
is owner manual testing with the rebuilt desktop/API. Live-model
speed/semantic fidelity and real-corpus outcome remain unverified. Documentation
updates are pending the next consolidated documentation commit.

**Explicit Schema Rule Outcomes (2026-11-25), cumulative iteration 31,
`dc1f60a`.** Owner approved the correction after actual rules for an educational
disclaimer, combat design intent, and condition interpretation produced unrelated
redefinitions. Five-hour allowance reset; owner suspended weekly checks until
further notice. One implementation iteration and one consolidated QA pass in this
bounded cycle; no live model calls or changes to user projects.

Rules can create/extend structures, reuse saved definitions, remain text, retain
document information without structural work, or require clarification. No-change
outcomes are valid. Ordinary extensions use the shared merger after additive-only
safety checks. Revision/rule/schema/dependency fingerprints and append-only outcome
history persist beside the proposal. Old schema/citations are preserved; legacy
citations/name matches are visibly unassessed rather than automatically completed.
Discovery remains selective; this does not certify all 827 rules or repair old data.

Developer checks: 17 accounting and 12 focused headless tests passed. Independent
QA verified exact `dc1f60a`: 58 schema tests and 16 focused headless tests passed;
one opt-in local-model test skipped. API Release build passed with zero warnings
or errors. No live model or MongoDB roundtrip was exercised. Evidence:
`artifacts/qa/20261125-schema-rule-outcomes`. Advisor reviewed the committed guards:
GREEN, no material blocker; both earlier YELLOW concerns (no-op parsing and safe
extensions) addressed. Semantic model fidelity still needs real-data verification.

Latest verified functional revision: `dc1f60a`. This bounded cycle is complete;
no owner decision or alert is needed. Next action: manual schema retry with the
rebuilt desktop/API, especially nonstructural rules and existing-definition reuse.
Real corpus semantic behavior and existing suspect structures remain unverified;
no claim of automatic repair or complete corpus coverage. Testing/status updates
are consolidated with prior accumulated notes in one documentation commit.

**Schema task grounding and bounded context (2026-11-24), cumulative iteration
30, `a8d76c6`.** Owner supplied 64% five-hour / 30% weekly. Read-only metadata
inspection found the saved schema is 61,721 formatted characters (56 entity
types, 7 value types). Prompt context now uses a relevant definition/dependency
projection plus a complete ID index, bounded to 6,000 serialized characters;
validation/merging still use the untouched full schema. Selected source rules
and saved clarification history remain retained. Task instructions are repeated
after context. Generic application-purpose questions get one automatic correction
and then fail safely; genuine new clarifications require selected rule IDs,
an unclear detail, and a reason, displayed with the question. Native response
alternatives require the question and grounding together. Corrective prompts
no longer echo rejected JSON. Numeric request/response/token/time/finish metadata
is logged without source text, prompts or response payloads.
Independent QA passed 30 schema-service, 6 Ollama contract and 9 headless cases
on `a8d76c6`: ignored `artifacts/qa/20261124-schema-clarification-guard/report.md`.
Live evidence is LIMITED: 3 initially authorized gemma3:12b calls plus 2 explicitly
approved extra calls were used with synthetic input only. A clear Location
proposal passed. The Omen unknown-enumeration case repeatedly proposed an empty
enum; validation rejected it. Both bounded runs stopped before the usual final
retry, so successful live clarification is not verified and a guaranteed
production failure is not established. Input counts were 2,158–2,452 tokens,
well below configured context size. Final corrective wording was not retested
live. Synthetic responses are ignored evidence under
`artifacts/qa/20261124-schema-clarification-native/`. No more model calls are
authorized in this cycle. Follow-up: investigate missing-information branch
selection in a separately authorized bounded model check; keep this limitation
visible. No user project/database writes or model downloads occurred. Owner can
rebuild and manually test the guard/context update; no full-corpus pass claimed.
Notes await the next consolidated documentation commit.

**Schema filtering and incremental discovery (2026-11-24), cumulative iteration
29, `fc6f9c8`.** Owner supplied 81% five-hour / 32% weekly. With 827 corpus rules,
Schema now has Hide Completed Rules above the categories (default off). It uses
the existing processed status, affects only the list, preserves queued items and
build scope, and remembers expansion state when groups disappear/reappear.
The latest UTC-named log contains duplicate JSON `name` ArgumentExceptions and
an empty assistant response during discovery. Recursive JsonNode materialization
now converts ambiguous duplicate keys to reported format failures; empty model
responses are skipped with a failure record. Discovery processes 12 source rules
at a time and saves translated content types before the next discovery batch.
Relationships wait until all content-type batches finish. Existing saved schema
is supplied to later batches. Clarifications retain the pending offset/plans for
continuation. Fatal errors now explicitly preserve earlier saves; this is not a
new persistent schema-job checkpoint system. Active Schema work suppresses idle
closure. Developer and independent QA passed 6 discovery and 9 focused headless
cases on `fc6f9c8`; report: ignored
`artifacts/qa/20261124-schema-filter-streaming/report.md`. No live model/corpus or user-data writes, API
server, Docker or computer control were used. Notes await the next batched commit.

**Schema partial success and category state (2026-11-24), cumulative iteration
28, `33838ed` / `92901c7`.** Owner supplied 97% five-hour / 35% weekly. Invalid
discovery batches now report failures while retaining valid plans. Automatic
whole-project and queued structure passes skip failed translations/saves and
continue later plans. Each saved addition is retained and its successful rules
leave the manual queue immediately; failed/shared rules remain available for
retry. A candidate becomes the in-memory saved proposal only after its API save
succeeds. Final status reports saved/failed counts and preserves failure details.
Clarification still pauses for an answer. Rule-category expanders retain their
individual expansion state across queue refreshes using stable kind tags.
Developer checks: 3 discovery tests and 6 headless scoped/global cases passed,
including simulated model and persistence failure. Independent QA passed initial
3+5 cases and final 6/6 headless cases at `92901c7`; report is in ignored
`artifacts/qa/20261124-schema-partial-progress/report.md`. No live model, user
data, Docker, normal launcher or computer control used. Owner app left running;
close and rebuild before testing. Notes await the next batched documentation commit.

**Resumable Rules checkpoints (2026-11-24), cumulative iterations 26–27,
`60d2fe3` backend, `b7e9694` desktop, `35a45a8` promotion integrity.** Owner supplied 71% five-hour / 39%
weekly after losing a 24-minute run to idle closure and model failure. Each
validated batch/sub-batch is now awaited into a separate MongoDB preparation
document before another model call. Resume skips its prepared source references;
errors, app closure and final-save failure retain work. A fingerprint binds
selected source drafts/evidence, existing project rules, operation mode and
contract version. API promotion rechecks the live binding and full coverage;
unfinished/stale work cannot replace saved project rules. One checkpoint per
project; Resume and Discard controls load with the Rules workspace. Discard
does not remove current rules or sources. Active Rules work suppresses idle
shutdown and restarts the idle grace period on completion/failure.
Developer checks passed 20 formalization tests, 3 targeted headless cases, and
an isolated real Mongo/API interruption/resume/promotion test. API Release build
passed without warnings. Independent QA passed 27 WorkingRules cases, 3 headless
cases and 1 real Mongo/API case at `b7e9694`. Advisor assessment was YELLOW:
no material persistence/stale-resume defect, but promotion needed exact payload
binding. `35a45a8` shares deterministic checkpoint composition between client/API
and rejects altered final payloads even if citations match. Final independent QA
passed the API Release build, 1 real Mongo/API case (including altered-payload
refusal), and 5 checkpoint service cases. Unchanged UI coverage remains 3/3 at
`b7e9694`. Evidence: ignored `artifacts/qa/20261124-rule-checkpoints/report.md`. Concurrent
multi-editor synchronization is deferred hardening for this single-designer MVP,
not an owner decision blocking current work.
No real documents, user databases, models or normal launcher were used. The owner
must rebuild both desktop and Docker API before using this feature. Old runs
from before checkpointing cannot be recovered. Testing/status notes are pending
the next batched documentation checkpoint.

**Live project-rule preparation progress (2026-11-24), cumulative iteration 25,
`25baac8`.** Owner terminated a long Rules operation because static text looked
stuck. Both add/rebuild now show prepared/total input rules, original batch count,
model request count/size, recovery stages, validation and saving. While a model
request is pending, an elapsed/wait clock updates every second and a busy bar
stays visible. Prepared rules are explicitly Not Yet Saved; no fake ETA or claim
that the model is emitting tokens. UI timers/busy state and late callbacks are
cleaned up on success, failure and no-op. Developer checks: 15 formalization
tests plus 2 focused headless cases passed. Independent QA passed the 1 progress
service case and 2 headless progress/no-op cases on `25baac8`; evidence is in
ignored `artifacts/qa/20261124-working-rule-progress/report.md`.
Latest supplied usage was 87% five-hour / 42% weekly; no live model/corpus test.
Notes are pending the next consolidated documentation checkpoint.

**Project-rule omission recovery and contextual help (2026-11-24), cumulative
iteration 24, `f65bbf0`.** Owner reports all Sources now process, but Add Missing
Draft Rules failed when a valid four-rule response covered only one input.
Owner supplied 87% five-hour / 42% weekly. Formalization now retains valid batch
rules and requests only omitted citations; invalid multi-rule batches split and
single-rule failures receive one retry before a named error. Complete coverage
remains mandatory before persistence. No source reprocessing is required.
Rules actions now say Add New Source Rules, Rebuild Project Rules, and Reload
Saved Rules. Reusable hover-help icons explain source drafts, project rules,
active schemas, content types, and content proposals at relevant headings.
Developer and independent QA checks passed 14 formalization tests and 4 headless
source/help tests on `f65bbf0`. Evidence is in ignored
`artifacts/qa/20261124-project-rule-recovery-help/report.md`. No live model/corpus
or user-data changes. Next action: close the app, rebuild desktop/API, and retry
Add New Source Rules on the existing project. Do not rerun Sources for this fix.
The accumulated intake/review/rules notes are batched into one documentation
checkpoint rather than one documentation commit per run.

**Source review actions (2026-11-24), cumulative iteration 23, `6132432`.** Owner
supplied 98% five-hour / 43% weekly. Saved draft OpenQuestions now have answer
inputs and Save Answers And Retry Source; each item can instead be explicitly
classified as non-game material. Decisions persist with source anchors and time,
original text/rules remain intact, and whole metadata passages are excluded on
retry. Partial-fragment decisions do not exclude unrelated facts in the same
catalog passage. Existing source retries reuse the session and saved answers;
pending interview turns resume their questions. Review controls appear above
original text. Existing close policy for incomplete interviews is unchanged.
Developer checks: 11 session tests (including two new review cases) and 3 headless
source UI tests passed. Independent QA passed 2 review service cases and 3 headless
cases on final revision `6132432`; report is in ignored
`artifacts/qa/20261124-source-review-actions/report.md`. No live model/corpus/user-data test. Owner must rebuild desktop/API
before testing existing project notices. Notes are included in the consolidated
November 24 documentation checkpoint.

**Intake coverage and source status follow-up (2026-11-23), cumulative iteration
22, revision `b708816`.** Owner reported omitted-passage failures and requested
a hoverable source-status icon. Valid batch rules are now retained while only
omitted passages are retried. A repeated omission is preserved with original text
in OpenQuestions and visibly flagged for review in Sources; it is not fabricated
as a rule or claimed complete. Context includes two following passages as well
as preceding context. Source rows now use a fixed status glyph and tooltip.
Sentence anchors remain unchanged for persisted citation compatibility. Combining
batch output is still aggregation, not a whole-document semantic reconciliation;
distant dependencies and semantic completeness remain manual verification risks.
Developer checks passed all 26 drafting tests and 2 source headless checks.
Independent QA passed 9 intake and 2 source headless cases at `b708816`;
evidence: ignored `artifacts/qa/20261123-intake-coverage-icons/report.md`.
No live corpus rerun; owner app was left running. Rebuild after closing it.

**Fresh-source intake repair (2026-11-23), cumulative iteration 21.** Owner supplied
95% five-hour / 47% weekly and requested this fix with minimal QA; owner will
perform the live corpus retest. Functional revision `13585c5` replaces ordinary
whole-note drafting with bounded passage extraction, compact transport citations
restored to durable source IDs, adaptive subdivision for invalid/incomplete JSON,
and explicit extraction instructions with generic task-question refusal. Source
progress is shown in the desktop. Expansion interviews retain their existing path.
Developer checks: all 23 RuleDrafting tests and 9 DesignSessionService tests passed;
Debug desktop build passed with zero warnings/errors. Independent QA passed all
six new bounded-intake cases and scoped review at `13585c5`; evidence is in ignored
`artifacts/qa/20261123-bounded-intake/report.md`. No live model, user-data,
Docker, or UI run was performed for this repair. The owner must rebuild and retry
Ancestry, Classes And Training, and Advancement before this corpus intake is called
verified. More bounded model calls per source are expected; no partial completed
draft is saved if any batch fails. Notes are included in the consolidated
November 24 documentation checkpoint.

Previous cycle evidence follows; it does not verify this fresh-source repair.

**Live integration cycle complete; ready for owner manual bug passes (2026-11-20).** Owner supplied
61% five-hour / 53% weekly and authorized the next bounded cycle. Six local
`gemma3:12b` calls were made, then the enforced call budget stopped further model
work. Two production fixes are committed: `2abe3ad` (cumulative iteration 19)
and `268a985` (cumulative 20). No user project/database was changed.

The actual captured D&D rules reconciled successfully: spell definition plus
cantrip casting became one faithful rule (214 to 213 active rules), with both
originals/evidence archived, and a compatible explicit schema review/activation
to r4. Existing five entries remained intact. A clearly QA-authored optional
magic-item/spell-reference relationship extension initially failed three model
responses because references/relationship endpoints were malformed. `2abe3ad`
adds explicit native response contracts and examples; the next call succeeded,
and compatible r5 preserved all existing entries. This extension is not asserted
as an official SRD rule.

The sixth call produced a structurally valid item referencing the actual spell,
but omitted its explicitly requested link and invented a once-per-day frequency.
The probe refused approval/application: this is diagnostic proposal evidence,
not a sixth canonical entry. `268a985` requires structured relationship output
and rejects explicitly requested links omitted without reported gaps. Its new
native content contract has NOT received a subsequent live-model check because
the six-call budget is exhausted. Independent QA PASSED 77 targeted checks:
Schema Translation 30, Content 34, focused headless workspaces 13. No additional
model calls were made by QA. Its scope did not include live API/Mongo, launcher,
or actual desktop interaction. Evidence:
`artifacts/qa/20261120-manual-ready-9ee34f3/`.

Final tested revision is `268a985`. QA report:
`artifacts/qa/20261120-live-integration-268a985/report.md`. The normal Debug
desktop executable was rebuilt successfully with zero warnings/errors using the
bounded wrapper. No application was launched and no user process was stopped.
The advisor assessment is GREEN for manual discovery testing, with YELLOW limits
for the untested post-fix model behavior and normal API/launcher/GUI paths.
This is not final MVP acceptance or rehearsal readiness.

Manual handoff will use the current desktop/API build and the owner's existing
projects; ignored QA state files are not represented as GUI-importable projects.
Do not seed or overwrite the owner's normal database to hide that distinction.
Owner should close WorldSeed normally and run `RunWorldSeed.bat --rebuild` once
before testing so the Docker API and desktop agree. The application/database
were not updated through the normal launcher during isolated QA.

All probe processes exited. Coordinator verified the eight remaining dotnet
processes as editor host 23640 and seven direct editor-owned reusable workers;
none were killed. Local commits are retained; documentation notes await the next
periodic consolidated batch.

### Previous Verified Cycle

**Functional implementation cycle complete; execution is stopped (2026-11-20).** Owner confirmed weekly
allowance is fine after reporting 98% five-hour remaining and explicitly asked
for functional completion over polish. Two implementation iterations are
committed locally: `299a8f9` (cumulative 17) and `9ee34f3` (cumulative 18).

- Rules now support designer-selected reconciliation proposals, clarifications,
  accept/apply or rejection, archived originals/evidence and saved proposal
  provenance, applied revisions/idempotency, and explicit schema-review
  preparation. Add Missing preserves history; a rebuild cannot silently undo
  applied reconciliations. This is a manual selection workflow, not an automatic
  scan/merge of the entire rulebook.
- Generation now receives bounded game-owned reference/relationship context;
  new entries can propose owned links for visible review and joint canonical
  application. Preview uses existing canonical data; invalid references,
  endpoints, attributes and cardinality remain blocked. Link snapshots are
  fingerprinted/persisted/exported; reader output uses labels. Reviewed content
  proposals cannot be overwritten. Mechanical results explicitly exclude
  unexecuted prose-only conditions. Balance remains deferred.

Independent consolidated QA PASSED 121 deterministic checks against `9ee34f3`:
Working Rules 19, Schema Translation 29, Content 33, Publication 22, Mongo DTO
persistence 5, and focused headless UI 13. This includes reconciliation through
explicit schema preparation, stale/foreign/unclear refusals, archived originals,
legacy BSON compatibility, connected entry/link validation, cardinality rejection,
canonical-context preview, and reader labels. Evidence:
`artifacts/qa/20261120-functional-9ee34f3/report.md`.

The new reviewed-proposal API guard was source-reviewed, not exercised in a live
server. Optional live-model observations were skipped; the new prompts are not
claimed to have passed a real-model run yet. Existing D&D checkpoint evidence
remains valid at its actual earlier tested revisions. No model or API/Mongo
service calls were made this cycle. Advisor architecture review accepted the
existing mutable stable-ID proposal architecture and explicit immutable active
history boundaries; its QA-pending concern is closed for this deterministic
scope, not overall MVP sufficiency. No owner decision is needed.

Known editor process baseline is now 12 dotnet processes: host 23640 and eleven
direct editor-owned reusable workers, verified by coordinator CIM inspection.
No user-owned process was stopped. All SDK operations remain wrapper-bounded.

### Previous Planning Checkpoint

**Functional work planned; awaiting current weekly allowance (2026-11-20).**
Owner prioritizes wonky-but-functional MVP development over polish and reports
98% five-hour remaining. The last weekly report was 63%; a fresh confirmation
is pending under the AGENTS.md usage guard. No implementation or SDK/QA run has
started for this new cycle. The immediate sequence is recorded in the existing
`docs/mvp-plan.md`: rule reconciliation, connected content, explicit mechanical
coverage. Resume with reconciliation's proposal/audit and designer review path.
The advisor found no RED scope issue, but requires preserving prior provenance,
explicit reviewed schema successors, materialized rule revisions/idempotency,
and protection against rebuild silently undoing accepted reconciliation.

### Previous Verified Cycle

**Bounded cycle complete; execution is stopped (2026-11-20).** Owner reports five-hour reset and
63% weekly remaining. Two implementation iterations: reusable card-game workflow
coverage (`dfb90c1`, cumulative 15) and preservation of schema proposals across
Working Rule updates (`1ae8f05`, cumulative 16). Five new Wretched tests pass
locally. The API and prepared expanded-checkpoint probe built successfully.

The live-path investigation found that PUT Working Rules deleted the saved
schema proposal, preventing the later no-schema-change workflow from reloading
it. The API now retains its original binding and source maps, rejects stale
review/activation, and requires an updated proposal. The desktop reloads retained
schema work after formalization and explains when its rule binding is older.
Independent consolidated QA PASSED 21 Publication tests (including the five
card-game cases) and six headless schema/planning regressions. The actual
214-rule/r3, five-entry checkpoint passed isolated API/Mongo restart/reload and
cleanup: 15 source notes including the 12 original inputs and saved designer
answer, 13 sessions/146 draft statements, eight content proposals/eight decisions,
five applications, three ordered schema transitions, and a Ready publication.
Stale review/activation attempts returned 409 without mutating active state;
normal reviewed rule-context activation then succeeded. The rejected duplicate
spell remained outside canonical data. Zero model calls this cycle.
Evidence: `artifacts/qa/20261120-checkpoint-1ae8f05/report.md`.

The first API attempt exposed a historical enum-string parsing mismatch in the
temporary replay harness only. After the permitted typed-read correction, one
fresh isolated run passed. No production assertions or records were relaxed.
QA-owned API/container resources were removed. These checks close the retained
schema-work and expanded-checkpoint persistence gaps, not final MVP sufficiency.
The Wretched check is reusable fixture coverage, not new live SRD ingestion.

Advisor assessment: GREEN for direction and the closed persistence checkpoint;
YELLOW observations remain for content breadth, final owner UI rehearsal, and a
smaller second-game live workflow. Next priority is a curated D&D content tranche
and reader artifact using existing generation/review/application/publication,
not further persistence retesting or balance work. No owner decision is needed.

Editing the test project caused VS Code to start nine reusable MSBuild workers.
Coordinator CIM inspection verified each as a direct child of editor PID 23640;
all were preserved. Current known editor baseline is ten dotnet processes.

### Previous Verified Cycle

**Larger owner-authorized cycle complete; execution is stopped.** The owner reported 89% five-hour
remaining and renewed authorization after reporting weekly allowance clear.
The live isolated API/Mongo check at `00eccae` passed: the 12-source, 144-draft,
212-rule/r2 checkpoint, schema-change provenance, two canonical entries,
decisions, transitions, and Ready publication survived API restart/reload and
project cascade cleanup. It does not yet verify the later 214-rule/r3 checkpoint
through persistence. Evidence: `artifacts/qa/20261119-mvp-persistence-00eccae/report.md`.

Two narrow implementation iterations (`6f4257a`, `3f25d3d`; cumulative 13–14)
address generic nested records: generation contracts now describe their fields
and constraints; reader editions use their labels rather than raw technical JSON.
Focused developer checks passed eight generation and one publication test.
Independent QA at `3f25d3d` passed 29 Content and 16 Publication tests. Four actual
local `gemma3:12b` calls generated two spells and two ancestries using all 214
Working Rules. QA rejected one spell as semantically duplicative and gave
explicit QA-only simulated approvals to the other three. Normal application
preserved the two original Magic Items, producing five canonical entries across
three game-owned types and a Ready 214-rule publication. The rejected candidate
was absent. Evidence: `artifacts/qa/20261119-mvp-multitype-00eccae/report.md`.

The smaller Wretched & Alone check passed 23 SchemaValidation tests, including
the existing approved schema/data fixture. Its requested lifecycle/publication
probe was not completed within the bounded window, so it is PARTIAL, not a second
end-to-end demonstration. Evidence:
`artifacts/qa/20261119-mvp-wretched-3f25d3d/report.md`. There were four model calls
total, no model retries, two implementation iterations, and one consolidated
verification cycle in three scoped stages (the last partial).

One external QA probe failed on a harness assertion that wrongly required the
intentionally rejected spell to become canonical. The coordinator verified the
exact owned probe PID 72564 and its QA shell parent 21772 via CIM, stopped only
that hung probe, and its child 30476 exited. The corrected external assertion
then passed. This was not MSBuild worker proliferation or a production defect;
only the pre-existing editor dotnet PID 23640 remained after cleanup.

The advisor assessment is YELLOW: complete persistence and cross-type canonical
publication evidence before claiming a complete-game MVP. No new owner decision
or architecture change is required. Balance remains deferred under 0016.

### Previous Verified Cycle

**Bounded cycle finished; execution is stopped.** The owner reported the
five-hour allowance reset and weekly allowance clear. This cycle completed ONE
implementation (`00eccae`, cumulative iteration 12) and ONE consolidated QA pass.
The provenance blocker RC-001 is fixed: rule-context preparation resolves exact
citations against current Working Rules and freshly loaded, Applied, same-project
schema-change records with an applied timestamp. Unknown, unapplied, foreign,
and incomplete records remain invalid; expansion decisions still require real
Working Rule IDs. Schema JSON and source mappings are retained unchanged.

Independent QA passed 31 Planning, 11 Game Data, and six headless workspace tests
(48 total). The cached SRD51 continuation passed: 214 rules, Compatible explicit
review/activation, active schema revision 3, both canonical entries retained,
Ready publication, and immutable prior snapshots. Zero model calls or live
API/Mongo/desktop access were used; only editor-owned dotnet PID 23640 remained.
Evidence: `artifacts/qa/20261119-provenance-00eccae/report.md`. This verifies the
cached service and headless paths, not the complete live demonstration or final
content breadth. Next bounded cycle should verify isolated API/Mongo reload,
then expand multi-type content evidence. Balance remains the first stretch goal.

### Previous Bounded Cycle

**Bounded cycle finished; execution is stopped.** The owner reported 63%
five-hour and 79% weekly allowance. This cycle used ONE implementation
(`0442e84`, cumulative iteration 11) and ONE consolidated QA pass, then stopped.
Independent tests passed 11 Game Data, 24 Planning, and six headless UI cases.
The cached real-corpus continuation FAILED a new overly strict citation guard:
the legitimate applied Name/Effect schema-change ID
`schema-change-f1d13e4d5c6b4e7495c053d436fad9a0` is retained in proposal provenance
but is not a Working Rule ID. Preparation refused it before any activation or
publication. No citations were dropped, no schema/data were modified, and no
model/API/Mongo calls were made. Candidate `0442e84` is not fully verified for
the real walkthrough. Evidence:
`artifacts/qa/20261119-rule-context-review-0442e84/report.md`.
Do not start another repair/feature cycle without authorization and current
allowance readings. Next fix: resolve citation IDs against both current Working
Rules and durable, Applied, same-project schema-change records; unknown, failed,
or foreign records must remain invalid. Reuse the same cached continuation.
Ten additional MSBuild workers observed before the first build were identified
by CIM as children of the existing live VS Code host 23640 (`nodeReuse:true`);
they were preserved as editor-owned. Bounded test builds added no orphans.

The preceding bounded cycle used ONE implementation (`5cec0be`, cumulative
iteration 10) and ONE QA pass, then stopped as agreed. Do not treat prior
allowance readings as current usage information.

The structured expansion fix passed independent QA: 17 RuleDrafting and 9
DesignSessions tests, plus three actual local-model calls. The first turn
provided two questions with distinct A/B mechanics and tradeoffs. Explicit saved
Q&A selections yielded two traced draft rules; incremental formalization retained
all 212 old rule IDs/text/evidence and added two (214 total). Rejected options
were not adopted. No new planner call or user-data mutation was needed; process
audits retained only VS Code PID 23640. UI/API/Mongo were outside this pass.
Evidence: `artifacts/qa/20261119-structured-choices-5cec0be/report.md`.

The previous walkthrough boundary was a narrative-only expansion whose newer
Working Rule Set could not be published against the older active binding.
Revision `0442e84` adds the separate preparation/review/activation route and
preserves pending schema work, but the real project needs the provenance fix
above before it can complete this route. The publication exact-revision guard
remains unchanged. Component/headless success is not a connected-corpus pass.

The previous nine-iteration run exceeded the five-hour allowance and consumed
credits. The owner-limited verification below finished before this new cycle.

Iteration 9 outcome: 22 planning tests passed. One real focused plan call cited
the exact selected unresolved question and produced a meaningful recommendation
(2449 input / 352 output tokens reported by the local model). One subsequent
expansion clarification call asked three ordinary questions but supplied no
clearly labeled Proposed Option/tradeoff. The trusted expansion feature remains
connected-test FAILED at that boundary. No designer answer, follow-up draft,
Working Rule change, schema decision, or publication was made in this run.
Full evidence: `artifacts/qa/20261119-expansion-options-07d97c7/report.md` and its
`iteration9` captures. The coordinator verified the leftover ExpansionProbe
PID 70184, stopped it, and its child 6580 exited; only pre-existing VS Code
dotnet PID 23640 remained. No alarm was sounded for this owner-requested stop.

On 2026-11-19 the owner reported both allowances reset and authorized the main
presentation push. The primary acceptance run now uses all 12 owner-supplied
SRD51_Capstone_Corpus INPUT_DOCUMENTS in an isolated project. README, evaluation
guide, and full SRD stay outside product-model context. The objective is an
initial readable export and a complete-path blocker list, followed by generic
product fixes. SOT remains development-only. Owner manual testing stays on the
backlog until a complete rehearsal workflow is ready. QA is running the first
connected corpus assessment with cached stage outputs for resumability.

Iteration 1 of this push is verified at `339137f`: Working Rule formalization
now preserves included source drafts' open questions and exclusions, and keeps
assumptions explicitly unconfirmed. The connected corpus imported all 12 files;
11 initial drafts plus one health/rest deferral produced 144 draft statements.
QA independently passed 16 focused tests and replayed 38 cached model responses
with no new model calls. All 212 Working Rules retained identical IDs, text,
evidence, and draft references; seven source-draft questions now survive instead
of zero. Rule counts do not establish semantic coverage. Structure discovery and
the first readable publication remain in progress. Evidence:
`artifacts/qa/20261119-srd51-wrs` and
`artifacts/qa/20261119-draft-uncertainty-regression`.

The advisor's 2026-11-19 review is YELLOW and non-blocking: the bounded D&D
workflow is aligned, but the first export is only a checkpoint. After it, verify
publication integrity, one reviewed completion of an incomplete mechanic, one
original content entry through mechanical/balance evaluation and approval,
cross-stage traceability, and the smaller genericity check. Coverage gaps are
not proof of product failure; inability to expose or resolve them through normal
review would be a blocker. No new owner decision was identified.

Iteration 2 is committed at `6213cf2`, with 28 developer schema-translation tests
passing and independent connected retesting pending. Discovery produced 63 plans
from 18 bounded calls. The first Ancestry translation failed all three attempts
by modeling referenced nested value shapes as extra content types. The fix
constrains explicit single-content-type discovery goals in the output contract
and service, clarifies value-shape references, and includes the rejected response
in corrective retries. Validation is not weakened. QA is resuming Ancestry,
Magic Item, and Spell from the cached Working Rules and plans.

Independent connected retesting passed `6213cf2`: four local-model calls built
all three selected types, a normal reviewed transition activated schema r1,
and one original Magic Item passed mechanical validation, simulated explicit
approval, canonical application, export, and Ready-edition publication. The
initial reader artifact is
`artifacts/qa/20261119-srd51-initial-artifact-6213cf2/publication-edition-ready.md`;
the consolidated report is `artifacts/qa/20261119-srd51-corpus/report.md`.
This is a partial service-connected checkpoint, not MVP completion: the item has
no usable effect field, balance is explicitly NotConfigured, and API/Mongo/UI
round trips remain unverified for this corpus.

Iteration 3 is independently verified at `6c073fa`, with 15 publication tests
passing. Unnamed entries use numbered reader headings instead of technical IDs;
supplied labels and manifest IDs remain intact. A real model translated an
optional name/effect schema change; compatible activation advanced to r2 and
preserved the old canonical item. Two further content calls exercised requested
revision, linked replacement, approval, application, and a revised Ready edition
containing Ring of the Everbloom. Balance remains NotConfigured. Evidence:
`artifacts/qa/20261119-srd51-evolution-6c073fa/report.md`.

Iterations 4 and 5 are independently checked at `1002594`: 27 Content tests and
one real Spell evaluation call passed. Relevant context included late rules
`b021-r004`/`b022-r001`; a typed 0-9 spell-level constraint proposal was reviewed
in memory but not applied. The API now rejects changed mutable proposal IDs
with 409 while preserving the document; a normal stable-ID update returns 204.
Remaining API activation/restart/history assertions are BLOCKED by the temporary
probe's numeric-enum reading error, not a product endpoint failure. API retries
were stopped. Reports: `artifacts/qa/20261119-evaluation-context-1002594/report.md`
and `artifacts/qa/20261119-srd51-api-mongo-1002594/report.md`.

**Iteration count this push: 9.** Iteration 6 (`61e9a48`) contains the execution
incident: two external restore attempts omitted worker-limit switches, and 100
orphan MSBuild workers appeared under their exited SDK parents. The coordinator
verified and stopped exactly those 100, retaining VS Code PID 23640. All further
feature work paused. A mandatory bounded SDK wrapper now enforces limits on
Restore as well as Build/Test/Publish; four mocked developer tests passed without
launching the SDK. Independent verification passed: four mocked tests and one
controlled real cached restore exited successfully, leaving only VS Code PID
23640 before and after. Evidence:
`artifacts/qa/20261119-bounded-sdk-wrapper-61e9a48/report.md`.
Do not bypass the mandatory wrapper with raw SDK commands.

Iteration 7 (`07d97c7`) implements trusted expansion-only proposed design options
in clarification, with explicit designer selection and retained Q&A citations.
Follow-up drafting requires a persisted designer-answer source. The advisor
assessed this GREEN with no owner architecture decision; ordinary source intake
remains strict. Developer and independent focused tests passed 9 DesignSessions,
10 RuleDrafting, and 17 Planning cases, with no extra workers. Connected corpus
expansion verification is in progress. Compact owner testing guides are in
`qa/MANUAL_MVP_SMOKE.md`; owner testing remains deferred.

Iteration 8 (`3aef256`) added bounded planner observations and category-specific
evidence contracts; its 20 tests passed. A connected plan became structurally
valid, but selected unrelated source coverage. Inspection found a roughly
37,000-character prompt and a fixture that never communicated its chosen
question's literal ID/text. Iteration 9 (`e8bd5c9`) caps the planner's user
context at 8,000 characters, summarizes rule coverage, marks clipped metadata,
and bounds corrective-response history. All 22 planning tests passed. The
connected check explicitly passed the chosen question and retained all raw
responses. The planner correction passed; the subsequent options behavior did
not. Do not treat the earlier unrelated plan as an accepted game design
decision or claim that rule-system expansion is fully verified.

Reviewed mechanic completion, evaluation application, multi-type content,
the remaining API round trip, and owner testing remain unfinished. They are
backlog items pending the owner's post-iteration discussion, not authorization
to continue this run.

## Historical Development Checkpoints

A single connected local-model recovery check was authorized with 9% weekly
allowance remaining. QA's first disposable probe obtained drafting/formalization
responses but its baseline rule lacked a required completed-draft citation.
The validator correctly rejected that fixture. Separately, 30 orphaned reusable
MSBuild workers appeared during the in-repository probe build. The coordinator
verified dead parent IDs and worker command lines before stopping exactly those
30 processes. The existing VS Code host and its child were retained (2 dotnet
processes). Editor project discovery is a suspected cause, not a confirmed one.
The generated in-repository project was disabled, and the runbook now places
executable probes outside the open repository. The corrected external probe
passed with local `gemma3:12b` in about 21 seconds and no process growth (2 before
and after). Four actual model calls produced a traceable recovered draft, an
incremental Working Rule Set retaining the baseline rule, an `armorSet` schema
proposal, and a generated candidate with `armorValue: 12`. The candidate had no
reported schema gaps and passed deterministic validation. Inventory recognized
the recovered original passage. Evidence is under
`artifacts/qa/20261117-live-recovery-42aa611/attempt2/`. This verifies the isolated
production-service path with temporary JSON project persistence, not a new
desktop/API/Mongo end-to-end demonstration. Advisor YELLOW reflects infrastructure
recurrence risk. No production code changed. No owner-operated test is required
before the next larger authorized MVP cycle after the weekly reset.
Final independent QA report:
`artifacts/qa/20261117-live-recovery-42aa611/report.md` (PASS at `42aa611`).

The tight cycle authorized after the five-hour reset (17% weekly remaining)
implements omitted-passage recovery at `b039d12`. Project Inventory offers Draft
Selected Passage. It creates or reuses an exact linked review source, retaining
parent source/passage IDs in optional portable origin metadata, then uses normal
drafting/clarification. Working Rule incorporation and schema review remain
separate actions. Inventory follows validated literal parent evidence to mark
the original passage covered after incorporation, while retaining sibling gaps.
A roleplay integration test exercises source -> draft -> incremental Working
Rules -> schema proposal. Developer ProjectPlanning 17/17 and focused inventory
UI 6/6 passed. Advisor review is GREEN. Coverage findings remain selective review
opportunities, especially for deliberately incomplete demo inputs. Zero findings
is not an acceptance target. Final QA passed `b039d12` with ProjectPlanning
17/17, DesignSessions 6/6, WorkingRules 14/14, Inventory headless 6/6, and clean
App/API Release builds. Evidence:
`artifacts/qa/20261117-source-coverage-recovery/report.md`. Local update-only
deployment succeeded. One implementation iteration. The connected integration
uses deterministic model responses; live local-model recovery and owner visual
testing remain demonstration evidence to collect later.

Revision `fd5b046` adds generic incremental draft-rule recovery. In Rules,
Add Missing Draft Rules formalizes only draft citations not yet incorporated,
preserving existing rule IDs/text, concepts, questions, exclusions, and conflicts.
It validates the full combined result before saving. If all drafts are covered,
it skips both the model and persistence, retaining the current schema proposal.
The full rebuild remains an explicit separate action. Developer Working Rules
tests passed 13/13. This is one implementation iteration using the owner's
reported 48% five-hour/18% weekly allowance. Revision `cf5ecf8` adds a second
iteration covering history: incremental mode considers only the latest completed
session per source, avoiding reintroduction of superseded drafts. Full rebuild
retains its existing behavior. Independent QA passed the final `cf5ecf8`
revision with 14 WorkingRules tests, 9 focused headless GUI tests, and clean
App/API Release builds. Evidence:
`artifacts/qa/20261117-incremental-draft-recovery-final/report.md`.
The local update-only deployment completed successfully. Next, use reviewed
source drafts and this incremental action to recover coverage, then propose
game-owned schema additions through normal designer review and activation.

Revision `09b3f3e` adds the desktop coverage-review handoff. Project Inventory
keeps its factual category summaries and now offers individual coverage findings
with selectable details and Open Evidence navigation to sources/draft rules or
content proposals. Historical missing evidence has explicit rebuild guidance.
The generic roleplay example and content-proposal navigation passed all 5 focused
developer headless tests. This is one implementation iteration following the
owner's reported 60% five-hour/20% weekly allowance. Independent QA passed 8/8
Inventory/Planning headless tests and the desktop Release build. Evidence:
`artifacts/qa/20261117-inventory-coverage-navigation/report.md`. Source and
content navigation have dedicated headless coverage; exact session/rule draft
navigation was statically verified. Local update-only deployment succeeded.

The owner approved generic source/rule/schema coverage work, superseding the
SOT-specific Skill-first checkpoint. Revision `ffa6ea5` adds advisory inventory
observations for uncited complete source passages, current draft rules without
Working Rule citations, and unresolved current content-proposal schema gaps.
The planner can recommend review of these observations. Fully cited narrative
rules require no schema definition. Existing persisted observation enum values
are preserved. Developer tests passed 16/16, including armor and roleplay prose.
The updated local SOT inventory surfaced 59 uncited passages and 7 reported
schema gaps, including the original Armor Set/Armor Value source statement.
Advisor review is GREEN with a nonblocking observation-volume risk.
Independent QA passed the exact `ffa6ea5` revision with 16 ProjectPlanning tests,
5 headless Inventory/Planning tests, and clean API/App Release builds. Evidence:
`artifacts/qa/20261117-generic-coverage/report.md`.

Owner clarification: SOT is a development stop-gap, not the final presentation
project. The final comparison demonstration will use existing TTRPG sample
documents supplied separately by the owner. Do not create additional SRD copies.
The deadline is Week 9; prioritize functional completion before polish.

The owner authorized the proposed SOT plan revision and feature-focused work,
superseding the earlier requirement to stop this cycle for refreshed usage.
Revision `df1ad32` added a linked-plan revision command; `e15c420` added a
reviewable existing-project content command. The local model saved plan version 2
with canonical content before evaluation. It remains unapproved. Two generated
unapproved samples exposed a concrete project-schema coverage gap: Armor Class
represents only weight category, and Skill only cooldown duration. Chainmail
reported missing protection/description; Guard Break reported missing AP cost,
activation requirement, and effect description. No sample became canonical.
These are partial candidates, not evidence of a complete game.
Plan v2 was generated as a linked replacement after recording the owner's
revision guidance. Its content recommendations include Action Point, Armor Class,
and Skill. The Action Point modeling choice still needs designer review.
The source audit found that Working Rules b003-r002/b003-r003/b004-r002 support
skill AP cost and activation requirements, but armor protection details in the
imported Armor source are absent from the current Working Rules. Recover that
source coverage before proposing protection fields. Advisor: YELLOW; prepare
rule-backed project schema enrichment, with explicit review/activation.
QA passed at `e15c420`: 24 Content tests, 11 ProjectPlanning tests, 3 headless
Development Plan tests, and the EndToEnd Release build. Static checks confirmed
both commands preserve proposal-only authority. Evidence:
`artifacts/qa/20261116-plan-demo-revision/report.md`.
Owner review checkpoint: approve the revised content-first direction while
deferring Action Point catalog generation. Recommend Skill as the first useful
content slice, with rule-backed schema enrichment before canonical application;
Armor needs source-to-Working-Rule coverage recovery first.

Milestones 1 through 5 are complete. The three-iteration Milestone 3 cycle added the
persisted, designer-reviewable multi-type expansion run at revision `73f8f68`
(`584b70d`, `c178ca8`, `73f8f68`). Runs select arbitrary active-schema-owned
content types, quantities, and explicit earlier-stage dependencies while binding
the exact active-schema and Working Rule Set revisions. Each generated item
remains an independent proposal. A downstream stage cannot generate until every
upstream slot has been explicitly approved and applied to canonical Game Data.
No run operation approves or applies content automatically.

Independent QA passed 21 Content tests, 8 focused Avalonia headless tests, both
Release builds, static genericity/authority review, and an isolated tmpfs
Mongo/random-port API lifecycle with 8/8 checks. It proved persistence, reload,
idempotent linkage, pre-application dependency refusal, post-application release,
and project-delete cleanup. Evidence:
`artifacts/qa/20261115-multitype-expansion-cycle/report.md`. The milestone advisor
assessed the result GREEN and authorized progression to Milestone 4 Evaluation
Assistance without a new owner design decision.

The two-iteration Evaluation Assistance cycle is independently verified at
revision `d0ab3f3` (`cb6edde`, `d0ab3f3`). Local models can propose either
game-specific deterministic validation or advisory balance-profile coverage,
but every proposal must cite existing Working Rules and real properties from the
exact active schema/rule revisions. Proposals and decisions persist separately;
creation changes nothing. Only the exact approved version can prefill the existing
Schema workflow or save a versioned, project/schema-specific balance profile.
QA passed 24 Content tests, 8 focused Avalonia headless tests, both Release builds,
static authority/genericity review, and 9/9 isolated API/Mongo lifecycle checks.
Evidence: `artifacts/qa/20261115-evaluation-assistance/report.md`. The milestone
advisor assessed the result GREEN and authorized progression to Complete Game
Publication. Live Sword of Truth proposal quality remains final-demonstration
evidence rather than a blocker.

Milestone 6 is active. A three-iteration stabilization cycle at `fed57c9`
(`fd7a8ae`, `8eed959`, `fed57c9`) added a loopback-only existing-project plan
demonstration command, required every recommendation category to be supported by
the kind of inventory observation it cites, and added at most two corrective
local-model retries with the exact validation error. QA passed 11 ProjectPlanning
tests, 3 focused headless Development Plan tests, and EndToEnd/API/App Release
builds. Evidence: `artifacts/qa/20261116-development-plan-evidence/report.md`.

The real SOT inventory now records 6 source documents, 32 Working Rules, 6
active-schema content types, 0 canonical entries, and 12 observations covering
empty content and missing evaluation. The post-fix local `gemma3:12b` plan is
factually supported but proposes only evaluation work despite acknowledging the
empty types. It remains unapproved and executed nothing. The advisor assessed
this YELLOW and recommends that the owner request revision before any expansion
is authorized. The older pre-fix plan also remains unapproved immutable history;
it must not be treated as current or executable.

The one-iteration Complete Game Publication cycle is independently verified at
revision `89fefcd`. Immutable snapshots now incorporate only the latest approved
game-specific balance profile for the exact active-schema revision. Broken rule,
content-type, or property provenance is refused. Ready editions show friendly
messages, ranges, named references, and rationales without internal IDs, while
the snapshot and edition manifests retain exact profile, signal, and Working
Rule provenance. Projects without evaluation profiles remain supported. QA
passed 13 Publication tests, 4 focused Avalonia headless tests, and both Release
builds. Evidence: `artifacts/qa/20261115-evaluation-publications/report.md`.
The milestone advisor assessed the result GREEN and directed work to Milestone 6
Full Demonstration And Stabilization. The lack of a separate live API/Mongo run
for this newest wiring is final-demonstration coverage, not missing functionality.

The inventory cycle used four implementation iterations followed by one
consolidated QA pass. QA passed 45 focused/regression tests, Release API/App
builds, static ownership/no-model inspection, and an isolated tmpfs Mongo/API
lifecycle proving immutable r1/r2 history, latest selection, factual observation
changes, reload, and project-delete cleanup. Evidence:
`artifacts/qa/20261113-project-inventory/report.md`.

The Development Plan cycle used five implementation iterations followed by one
consolidated QA pass. QA passed 6 planning tests, 4 focused headless Avalonia
tests, both Release builds, static boundary review, and an isolated tmpfs
Mongo/API lifecycle proving immutable plan v1/v2 lineage, separate plan/item
decisions, reload, and project-delete cleanup. Evidence:
`artifacts/qa/20261113-development-plan-cycle/report.md`. The milestone advisor
assessed the result GREEN and recommended Accepted Recommendation -> Expansion
Request as the next implementation priority; no owner decision is currently
required.

The three-iteration Expansion Request cycle is complete and independently
verified at revision `9b7c159` (core boundary `7aac7d9`, desktop handoff
`4c52321`). An accepted
recommendation can now become one immutable Expansion Request bound to the exact
inventory, plan, recommendation, and acceptance decision. The API refuses stale
inventory/plan lineage, rejected or revision-pending plans, and any recommendation
whose latest decision is not Accepted. It creates a traceable project source note
that explicitly treats the inventory as planning evidence rather than approved
mechanics. The desktop exposes Start/Open Expansion only after acceptance, opens
the generated traceable source on the Sources tab, and the drafting pipeline
supplies an expansion-specific instruction while deterministically refusing any
first-turn rule draft instead of clarification. QA passed 8 ProjectPlanning
tests, 6 DesignSessions tests, 3 focused headless Avalonia tests, both Release
builds, and an isolated tmpfs Mongo/API lifecycle covering acceptance gating,
idempotency, provenance/source reload, stale/rejected/nonaccepted refusal paths,
and project-delete cleanup. Evidence:
`artifacts/qa/20261113-expansion-request-handoff/report.md`.

A subsequent three-iteration progress cycle is verified at revision `d1f9127`
(`2a55859`, `a7adb15`, `d1f9127`). Expansion state is derived from persisted
sessions and Working Rule provenance as Ready For Clarification, Clarification
In Progress, Draft Ready, or Working Rules Incorporated; the desktop refreshes
and navigates accordingly. QA passed 18 focused tests, both Release builds, and
an isolated tmpfs Mongo/API Ready -> Clarification -> Draft -> Incorporated
lifecycle with exact session, draft, Working Rule revision/ID evidence and
cleanup. Evidence: `artifacts/qa/20261114-expansion-progress/report.md`.
The milestone advisor assessed this checkpoint GREEN, with a YELLOW requirement
gap: expansion still needs an explicit designer-controlled handoff from its
incorporated Working Rules into schema proposal/review/activation, including a
valid "no schema change required" outcome, before milestone 3 becomes primary.

The four-iteration Expansion-to-Schema cycle is complete at revision `ad30f40`
(`087cc42`, `e428996`, `018a240`, `ad30f40`). Designers can send the exact
expansion-derived Working Rules into the existing Schema queue without manually
regrouping them, or record a rationale-backed No Schema Change Required decision.
Schema proposal and activation remain separate designer actions, and progress is
derived through Schema Work Requested, Proposal Ready, and Activated. QA's first
isolated lifecycle found formatting-sensitive schema comparison defect ES-001;
the semantic-JSON correction passed 9 regressions, a clean API build, and 8/8
isolated API/Mongo lifecycle checks including actual activation and mismatch
refusal. Evidence: `artifacts/qa/20261115-expansion-schema-handoff/report.md` and
`artifacts/qa/20261115-expansion-schema-handoff-es001-retest/report.md`.
The advisor assessed milestone 2 GREEN and complete. A later Sword of Truth live
model/owner demonstration remains milestone 6 evidence, not a blocker to
multi-type content expansion.

The previously described post-creature work is now recognized as foundation for
the expanded MVP. Its first complete sequence is independently verified: bounded context-backed content
generation (`36f638d`), explicit promotion of approved proposals into canonical
Game Data (`776fbba`), and deterministic human-readable publication (`a05f827`).
The Publication workspace creates immutable Markdown snapshots and provenance
manifests from the exact active-schema-bound Working Rule Set revision and valid
canonical Game Data. Draft, rejected, and unapplied proposals are excluded.
QA passed all 124 tests, focused service and headless UI checks, both Release
builds, and an isolated live API/Mongo exercise proving two immutable snapshots,
distinct fingerprints after an upstream data change, and project-delete cleanup.
Evidence is retained at
`artifacts/qa/20261110-publication-snapshots/report.md`.

Revision `7490b9c`, followed by section-ID correction `585f4d0`, adds a
designer-reviewed Publication Edition layer bound to one immutable snapshot.
Designers can revise title/subtitle, top-level section visibility/order, and
game-owned content-type order without editing mechanics. Draft and Ready
revisions are append-only; only Ready Markdown is export-eligible, and every
edition manifest retains snapshot, rule, schema, fingerprint, revision, and
state provenance. Revision `ae4f7e6` also makes suspected watchdog inactivity
silent and records the owner-approved Codex usage gate. QA passed all 127 tests,
focused Publication and headless UI checks, both Release builds, an isolated
live r1/r2/r3 Mongo/API history with stale-update refusal and cleanup, and silent
notification checks. Evidence is retained at
`artifacts/qa/20261110-publication-editions-final/report.md`.

Revision `66abd7b` adds immutable structured publication units for individual
rules, value types, content types, canonical entries, and relationships. Each
unit retains a stable ID, parent where applicable, deterministic body, and exact
canonical source references. New snapshots render Markdown and editions from
these units instead of reconstructing structure from presentation headings;
legacy snapshots without units retain the previous compatibility path. QA passed
all 129 tests, six focused Publication tests, two headless Publication workspace
tests, both Release builds, and an isolated API/Mongo round trip covering every
unit kind, legacy documents, manifests, edition fallback, and cleanup. Evidence
is retained at `artifacts/qa/20261110-publication-units/report.md`.

Revision `b1c50fd` removes technical Rule ID lines from newly generated
player-facing snapshot and edition Markdown while retaining the exact working-rule
mapping in structured publication units and provenance manifests. QA passed all
six Publication service tests and both headless Publication workspace tests in a
usage-bounded run. Evidence is retained at
`artifacts/qa/20261110-player-publication-text/report.md`.

Revision `0e56e4d` establishes the safe core contract for section-scoped
editorial proposals. Targets are derived from one immutable snapshot's structured
publication units; a proposal must cite every unit in its selected section
exactly once. Revisions preserve project, snapshot, section, series, and prior
proposal linkage, while approve/reject/revision-request decisions remain
append-only and separate from canonical mechanics. QA passed all eight focused
Publication tests and found no contract defect. Evidence is retained at
`artifacts/qa/20261110-editorial-contract/report.md`.

Three subsequent verified iterations make that contract operational. Revision
`5790db5` adds project-scoped Mongo/API persistence, indexes, validation, listing,
and deletion cleanup for editorial proposals and decisions. Revision `fa64dbb`
adds bounded local-model drafting for one immutable section: the model receives
at most 24 exact source units and can return only one proposed-Markdown field;
WorldSeed retains all provenance and revision authority. Revision `4a06e4a`,
corrected at `6363e26`, adds Section Editorial Review to the Publication
workspace with target selection, guidance, proposal history, and persisted
approve/reject/revision decisions. QA found and verified fixes for model-selection
button refresh and API rejection of forged blank-guidance revision decisions.
Focused evidence is retained under `artifacts/qa/20261110-editorial-persistence`,
`artifacts/qa/20261110-editorial-generation`, and
`artifacts/qa/20261110-editorial-workspace-retest`.

Revision `9f47210` closes the publication loop for approved prose. A new edition
revision can compose only the latest explicitly approved editorial proposal for
each visible section; sections without approved prose retain deterministic
snapshot text. Rejected, missing, mismatched, duplicate, omitted-section, and
legacy-unitless selections are refused. Edition records and manifests preserve
the exact editorial proposal revision, approval decision, source units, snapshot,
rules, schema, and Game Data provenance. QA passed 11 Publication tests, 3
headless Publication workspace tests, and clean API/App Release builds. Evidence
is retained at `artifacts/qa/20261111-editorial-composition/report.md`.

Revision `998779a` separates player-facing Ready Markdown from technical
publication records. Reader exports omit internal IDs, provenance headers, and
schema type labels while manifests and structured units retain exact technical
traceability. Revision `ebf71be` then makes the editorial safety boundary
visible: the selected section's immutable source material appears separately
from proposed reader prose, proposal selection synchronizes its source section,
and missing legacy source references fail visibly instead of crashing. QA passed
11 Publication tests, 3 headless Publication workspace tests, and a clean App
Release build for the latest revision. Evidence is retained at
`artifacts/qa/20261111-reader-publication/report.md` and
`artifacts/qa/20261111-editorial-source-review/report.md`.

Revision `329b1fb` closes the normal-launcher publication review finding by
distinguishing current editable snapshots from legacy snapshots that require a
new current snapshot. The same desktop pass confirmed that Publication is
functional but visually dense; broader layout polish remains optional. Revisions
`3617be5`, `8426fcc`, and `9cfab98` then add and harden a bounded sequential
Content Expansion Queue. It generates 2-5 entries one at a time, retains each as
an independently validated and reviewable proposal, supports stop-after-current,
refuses stale project/schema/rule results, and never approves or applies content
automatically. Revision `1900df5` lets each completed queue row open its exact
proposal for review. QA passed 8 headless Content Review tests, 17 Content tests,
and a clean App build. An isolated connected smoke with `gemma3:12b`, a real API,
and tmpfs Mongo proved two sequential calls, distinct persistence/reload,
prior-ID exclusion, independent mechanical validation, no decisions or
applications, and complete cleanup. Evidence is retained under
`artifacts/qa/20261111-content-expansion-queue`,
`artifacts/qa/20261111-content-expansion-connected`, and
`artifacts/qa/20261111-expansion-queue-navigation`.

Advisor review selected rule-conforming content expansion before publication.
Revision
`36f638d` implements the first bounded increment: Content Review can suggest one
new entry from current-schema canonical examples and applicable designer
decisions, record the exact context IDs, refuse duplicate IDs, and display
advisory similarity warnings without mutating canonical Game Data. Independent
QA passed 117 tests, focused headless UI and persistence checks, both Release
builds, and one isolated `gemma3:12b` observation that produced a distinct
`stone-shambler`. Evidence is retained at
`artifacts/qa/20261110-context-backed-generation/report.md`.

Revision `776fbba` resolves that question. Approval is now an eligibility
condition, while a separate **Apply Approved To Game Data** action performs
current-schema revalidation and records a durable Pending/Applied application
event. It never overwrites a duplicate ID, requires a second confirmation for
visible advisory warnings, and recovers idempotently if canonical data was saved
before event finalization. QA passed 121 tests and an isolated live API/Mongo
exercise covering unapproved refusal, one-entry application, repeat idempotency,
duplicate conflict, and project cleanup. Evidence is retained at
`artifacts/qa/20261110-content-application/report.md`.

The owner-authorized creature MVP implementation, isolated connected QA, and
normal-launcher smoke workflow are complete. Tested revision `6887ab9` (current equivalent `c569cbc`) connected the
actual Content Review controls and production generation path to local
`gemma3:12b`, an isolated Docker API and
Mongo database, persistence/reload, mechanical validation, game-specific
balance evaluation, revision history, approval/rejection, and approval-gated
export. QA independently passed that flow without reproducing the corrected
proposal-list stack overflow. On 2026-11-10 the owner completed the normal-launcher
smoke workflow: the corrected chainmail request generated without a value-shape
error, routed an unrepresentable armor-value concept to Schema, and exported
successfully. The owner marked the run passed while identifying proposal lineage
after schema changes as the remaining usability problem.

Manual smoke testing then exposed unclear recovery from mechanical validation
failures and an incomplete revision workflow. Revision `0202da6` now lists
allowed enumeration IDs, explains how to configure a missing game-specific
balance profile, and turns a recorded revision request into an explicit
Generate Requested Revision workflow with replacement linkage. Independent QA
passed the focused headless workflow, blank-guidance and new-proposal checks,
and 34 content/schema regressions. Evidence is retained at
`artifacts/qa/20261108-content-revision-guidance/report.md`. Owner verification
through a rebuilt normal-launcher client remains the next manual check.

The owner's chainmail smoke test then identified a value-shape defect: the local
model inferred the correct `heavy` category but copied its schema descriptor into
`candidate.values`. Revision `0550b71` replaces the broad schema prompt with a
selected-type runtime-value contract and clarifies descriptor-shaped validation
errors. QA passed 36 focused regressions, and a non-persisting live
`gemma3:12b` fixture run returned `"weightCategory": "heavy"` with zero
mechanical violations. Evidence is retained at
`artifacts/qa/20261108-runtime-value-contract/report.md`.

Revision `3241c82` closes the remaining silent-omission problem exposed by that
test. Content generation now records advisory schema gaps separately from the
candidate, shows them in Content Review, points the designer to the existing
Schema workspace, retains them through proposal versions and Mongo persistence,
and includes them as non-canonical export provenance. QA passed 47 automated
checks and an API build; a non-persisting live `gemma3:12b` SOT fixture returned
`"weightCategory": "heavy"` plus a separate `armorValue` schema gap with zero
mechanical violations. Evidence is retained at
`artifacts/qa/20261110-content-schema-gaps/report.md`.

Revision `29719c4` closes the proposal-lineage problem from the successful manual
smoke. WorldSeed retains the original designer request, labels proposals tied to
older schema revisions, and can re-evaluate one against the current schema as a
linked replacement. Only the current lineage tip appears in the proposal list;
older versions and decisions remain visible in its history. QA passed all 114
tests, six focused headless UI checks, persistence compatibility, and both
Release builds. Evidence is retained at
`artifacts/qa/20261110-proposal-lineage/report.md`.

The completed workflow covers traceable fixture rules and schemas, bounded
proposal generation, hard mechanical validation, game-specific advisory balance
profiles, designer approval/rejection/revision history, approval-gated JSON
export, and documented results for the mechanically distinct Emberbound and
Quiet Horizons systems. See `docs/mvp-demonstration-results.md`.

The tracked Codex Stop hook still requires the owner's normal `/hooks` trust
review; no hook-trust bypass is permitted. The direct-call notification fallback
remains available for any later owner-action stop.

## Workflow Verification

- **Coordinator policy:** documented in `AGENTS.md` at revision `c79819d`.
- **QA confirmation:** verified that the historical clarification-dialog report
  applies exactly to `cb3e884`; `python qa/verify_setup.py` passed. It correctly
  did not claim that the newer documentation-only revision was application-tested.
- **Advisor assessment:** GREEN for evidence handling and role separation, with
  YELLOW reminders that the QA scope is narrow and owner MVP decisions remain
  open.
- **Agent boundaries:** QA and the advisor made no file, test, service, or Git
  changes during this demonstration.

## Latest Verified Application Revision

- **Latest scoped verified production revision:** `268a985`, including `2abe3ad`.
  Independent QA passed 77 targeted schema/content/headless checks after live
  integration exposed malformed schema translation and a silently omitted link.
  Live reconciliation and post-fix schema translation passed; the post-fix
  content contract has not had another model call. Earlier `9ee34f3` passed 121
  domain/DTO/headless checks for reconciliation and connected content.
  The reviewed-proposal API guard remains source-reviewed rather than live tested.
  The previous `1ae8f05` actual API/Mongo checkpoint verified 214 rules/r3 and five
  entries across three types. Neither result establishes final content
  sufficiency, owner UI rehearsal, or a new second-game live ingestion run.
- **Current evidence:** `artifacts/qa/20261120-live-integration-268a985/report.md`,
  `artifacts/qa/20261120-manual-ready-9ee34f3/`,
  `artifacts/qa/20261120-functional-9ee34f3/report.md`,
  `artifacts/qa/20261120-checkpoint-1ae8f05/report.md`, and
  `artifacts/qa/20261119-mvp-multitype-00eccae/report.md`.
  Earlier intake/schema/publication evidence remains under
  `artifacts/qa/20261119-srd51-corpus/` and
  `artifacts/qa/20261119-srd51-evolution-6c073fa/`.

The records below describe earlier verified checkpoints, not the current HEAD.

- **Tested revision:** `3be5ce2` - Preserve schema transition history, following
  deterministic review at `6ecb209` and explicit compatible activation at
  `88fbeec`.
- **QA result:** PASS. Ten Game Data tests, two headless transition-workspace
  tests, Release API/App builds, and an isolated Mongo/API exercise passed. The
  connected exercise preserved authored data across a compatible optional-field
  update, retained exact immutable before/result snapshots for revisions 1 and
  2, and removed transition history with project deletion. A first apparent
  one-record failure was superseded after raw JSON proved it was a disposable
  PowerShell array-parsing error rather than a product defect.
- **Behavior:** the first desktop action reviews a saved proposal without
  mutation; a compatible result requires a second explicit activation action;
  changes requiring data work remain blocked with affected paths. Successful
  activations retain an immutable transition record and server-side review is
  repeated before writes.
- **Evidence:** `artifacts/qa/20261112-schema-transition-review/report.md`,
  `artifacts/qa/20261112-schema-transition-activation/report.md`, and
  `artifacts/qa/20261112-schema-transition-history/report.md`.

- **Tested revision:** `ed2ff8e` - Constrain local schema translation output,
  following scoped queued-rule discovery at `47141b3`.
- **QA result:** PASS. All 26 Schema Translation tests and the App/probe Release
  builds passed. An isolated connected `gemma3:12b` run then completed typed
  source -> Working Rules -> bounded Habitat structure discovery -> saved schema
  proposal. Every live translation request carried the native structured-output
  schema; the saved definition-source mapping used only the one rule selected by
  the discovered plan; no active schema was created.
- **Evidence:**
  `artifacts/qa/20261112-schema-structured-output-connected/report.md`.

- **Tested revision:** `47141b3` - Build schema structures from queued rules.
- **QA result:** PASS on the exact revision: 2 focused Avalonia tests, all 26
  Schema Translation tests, and a clean App Release build. The bounded run left
  zero MSBuild or compiler-server workers.
- **Behavior:** designers can queue several related Working Rules and discover
  schema structures using only that selected scope. The existing sequential,
  traceable proposal flow handles each discovered structure; clarification
  resumes the same plan; only successfully handled rules leave the queue; saved
  proposals remain editable and non-canonical; activation remains explicit.
- **Evidence:** `artifacts/qa/20261112-scoped-schema-discovery/report.md`.

- **Tested revision:** `1463eda` - Preserve typed design ideas as sources.
- **QA result:** PASS on the exact revision: 4 Source Ingestion tests, 2
  Avalonia headless tests, and a clean App Release build.
- **Behavior:** the Sources workspace can preserve a designer's incomplete
  mechanic, system, or concept as exact original source text. The idea is saved
  in the project database, selected for inspection, and enters the existing
  clarification/rule-drafting flow only when the designer starts it. It does not
  call a model, create rules, or change schema merely by being preserved.
- **Evidence:** `artifacts/qa/20261111-design-idea-source/report.md`.
- **Connected evidence:** revision `bbc9e83` passed the bounded direct-DLL
  `gemma3:12b` reliability suite after an environment cleanup: complete
  procedural and facilitator-driven ideas became validated, traceable Working
  Rule Sets, while the deliberately incomplete idea produced a focused
  clarification. Nine LLM adapter tests and the Release tool build also passed.
  Evidence: `artifacts/qa/20261111-design-idea-connected-retest/report.md`.
- **Resource incident:** an interrupted unbounded SDK build and a `dotnet run`
  preflight left 310 orphaned MSBuild workers consuming about 10.6 GB. Their
  parent wrappers no longer existed; development removed only those exact
  orphan workers. Connected QA now requires bounded build-then-direct-DLL
  execution, which left zero MSBuild workers. Ollama failures now retain bounded
  structured local-runtime diagnostics.

- **Tested revision:** `1900df5` - Open proposals from expansion queue,
  following queue implementation and concurrency corrections through `9cfab98`.
- **QA result:** PASS: 8 Content Review headless tests, 17 Content tests, clean
  App Release builds, and an isolated connected two-entry `gemma3:12b` run with
  real API and tmpfs Mongo.
- **Behavior:** a bounded 2-5 item queue generates strictly sequential,
  separately persisted proposals; later prompts exclude earlier successful IDs;
  stop, workspace replacement, and stale-result UI paths are safe; completed
  rows open their exact proposal; approval and application remain individual.
- **Evidence:** `artifacts/qa/20261111-content-expansion-queue/report.md`,
  `artifacts/qa/20261111-content-expansion-connected/report.md`, and
  `artifacts/qa/20261111-expansion-queue-navigation/report.md`.

- **Tested revision:** `ebf71be` - Show exact sources during editorial review,
  following reader-facing export cleanup at `998779a`.
- **QA result:** PASS: 11 focused Publication tests, 3 headless Publication UI
  tests, and a clean App Release build.
- **Behavior:** designers compare immutable section sources with separately
  labeled proposed reader prose; proposal selection follows its source section,
  and missing legacy source units show an explicit unavailable state.
- **Evidence:** `artifacts/qa/20261111-editorial-source-review/report.md` and
  `artifacts/qa/20261111-reader-publication/report.md`.

- **Tested revision:** `9f47210` - Compose approved editorial sections.
- **QA result:** PASS: 11 focused Publication tests, 3 headless Publication UI
  tests, and clean API/App Release builds.
- **Behavior:** approved section prose is incorporated into a new immutable
  edition revision; every unapproved section uses deterministic fallback text,
  and exact editorial/source/canonical provenance remains exportable.
- **Evidence:** `artifacts/qa/20261111-editorial-composition/report.md`.

- **Tested revision:** `6363e26` - Validate editorial review interactions,
  following the Publication workspace implementation at `4a06e4a`.
- **QA result:** PASS after two corrected medium defects: 10 Publication tests,
  3 headless Publication workspace tests, and clean API/App Release builds.
- **Behavior:** designers can generate one source-bound section draft with a
  selected local model, inspect persisted history, and approve, reject, or
  request revision. Model selection immediately updates availability, and the
  API revalidates decision guidance before persistence.
- **Evidence:** `artifacts/qa/20261110-editorial-workspace-retest/report.md`.

- **Tested revision:** `fa64dbb` - Generate source-bound editorial proposals.
- **QA result:** PASS: 10 focused Publication tests and independent prompt,
  parsing, limit, provenance, and mutation-boundary inspection.
- **Behavior:** a local model receives one immutable section and its exact units;
  output is restricted to bounded proposed Markdown and remains non-canonical.
- **Evidence:** `artifacts/qa/20261110-editorial-generation/report.md`.

- **Tested revision:** `5790db5` - Persist publication editorial reviews.
- **QA result:** PASS: 8 Publication tests, 4 Mongo serialization tests, a clean
  API Release build, and static endpoint/store inspection.
- **Behavior:** proposal and decision history is project-scoped, source-validated,
  revision-specific, listed through the API, and removed with its project.
- **Evidence:** `artifacts/qa/20261110-editorial-persistence/report.md`.

- **Tested revision:** `0e56e4d` - Define section editorial proposal contract.
- **QA result:** PASS: 8 focused Publication tests plus independent contract
  inspection. UI and live persistence were intentionally outside this bounded
  foundation increment.
- **Behavior:** editorial work is limited to one immutable snapshot section with
  exact source-unit coverage, append-only revision lineage, and explicit designer
  decisions. It cannot mutate canonical rules, schema, or Game Data.
- **Evidence:** `artifacts/qa/20261110-editorial-contract/report.md`.

- **Tested revision:** `b1c50fd` - Hide rule IDs from publication text.
- **QA result:** PASS: 6 focused Publication tests and 2 headless Publication UI
  tests. The full suite and live services were intentionally excluded from this
  small usage-bounded correction.
- **Behavior:** new player-facing snapshot and edition Markdown omit technical
  Rule ID lines; source-unit and manifest provenance still identify each working
  rule. Existing immutable snapshots are not rewritten.
- **Evidence:** `artifacts/qa/20261110-player-publication-text/report.md`.

- **Tested revision:** `66abd7b` - Add stable publication source units.
- **QA result:** PASS: 129 solution tests, 6 focused Publication tests, 2
  headless Publication UI tests, clean App/API Release builds, and isolated live
  Mongo/API persistence and legacy-compatibility verification.
- **Behavior:** immutable snapshots now carry stable source-bound units for
  rules, value types, content types, canonical entries, and relationships.
  Markdown and editions use those units directly; existing snapshots without
  units remain compatible.
- **Evidence:** `artifacts/qa/20261110-publication-units/report.md`.

- **Tested revision:** `ae4f7e6` - Guard autonomous usage and stop-only alerts,
  including Publication Editions from `7490b9c` and normalized section IDs from
  `585f4d0`.
- **QA result:** PASS: 127 solution tests, 4 Publication tests, 2 headless
  Publication UI tests, clean App/API Release builds, and isolated live Mongo/API
  edition history and deletion cleanup.
- **Behavior:** edition r1/r2/r3 history is immutable and snapshot-bound; stale
  revision writes return conflict; Ready state gates Markdown export; suspected
  inactivity and ordinary completion queue no audio. New autonomous iterations
  require reliable five-hour and weekly usage values above 5% and never redeem
  resets or spend promotional/purchased credits without explicit authorization.
- **Evidence:** `artifacts/qa/20261110-publication-editions-final/report.md`.

- **Tested revision:** `a05f827` - Publish canonical project snapshots as
  Markdown.
- **QA result:** PASS on the exact revision: 124 solution tests, two Publication
  service tests, a focused headless Avalonia Publication check, clean API and App
  Release builds, and an isolated live API/Mongo exercise.
- **Behavior:** publication uses the exact active-schema-bound Working Rule Set
  and mechanically valid canonical Game Data; it creates append-only Markdown
  snapshots and machine-readable provenance manifests without an LLM. Later
  canonical changes create a new fingerprint and snapshot without altering the
  old one, and project deletion removes publication history.
- **Evidence:** `artifacts/qa/20261110-publication-snapshots/report.md`.

- **Tested revision:** `29719c4` - Re-evaluate proposal lineages after schema
  changes.
- **QA result:** PASS on the exact clean revision: 114 solution tests, six
  focused headless Avalonia checks, five lifecycle/export checks, two Mongo
  compatibility checks, and clean API and App Release builds.
- **Behavior:** original designer requests survive persistence and export;
  historical-schema proposals receive explicit unavailable evaluation state;
  re-evaluation produces a linked current-schema replacement while the proposal
  list shows one current lineage tip and preserves earlier versions in history.
- **Evidence:** `artifacts/qa/20261110-proposal-lineage/report.md`.
- **Manual evidence:** the owner passed the normal-launcher chainmail and export
  workflow immediately before this correction and accepted schema routing for
  an unrepresentable concept.

- **Tested revision:** `3241c82` - Report content schema coverage gaps.
- **QA result:** PASS on the exact revision with only this accumulated status
  file dirty: 13 Content tests, 23 SchemaValidation tests, 2 Mongo persistence
  tests, 9 headless UI tests, an API Release build, and one non-persisting live
  `gemma3:12b` SOT fixture probe.
- **Behavior:** representable candidate values remain schema-conformant;
  unsupported requested concepts are explicit advisory gaps rather than invented
  fields or silent omissions. Reported, no-gap, and legacy/unreported states are
  distinct. Gaps survive persistence, revision context, and approved export
  provenance without modifying canonical schema or game data.
- **Evidence:** `artifacts/qa/20261110-content-schema-gaps/report.md`.
- **Isolation:** QA used fixture data only and did not access the normal launcher,
  port 5080, user projects, the development API/Mongo stack, or Docker volumes.

- **Tested revision:** `0550b71` - Distinguish schema types from content values.
- **QA result:** PASS on the exact revision with only the accumulated status file
  dirty: 12 Content tests, 23 SchemaValidation tests, one focused Content Review
  test, and one non-persisting live `gemma3:12b` fixture probe.
- **Behavior:** content prompts describe runtime property values rather than
  exposing the entire schema as an output template. Enumeration fields name
  their exact string entry IDs and show a correctly typed example. Descriptor
  objects remain invalid and now receive explicit correction guidance.
- **Evidence:** `artifacts/qa/20261108-runtime-value-contract/report.md`.
- **Isolation:** QA used fixture schema/rules only and did not access the normal
  app, API, Mongo, Docker volumes, port 5080, or user project data.

- **Tested revision:** `0202da6` - Guide content proposal revisions.
- **QA result:** PASS on the exact clean revision: one tracked Content Review
  headless test, one disposable headless UI probe, 11 Content tests, and 23
  SchemaValidation tests.
- **Behavior:** mechanical enumeration errors show allowed IDs; missing balance
  profiles point to the profile editor without inventing a universal score;
  revision guidance becomes a visible Designer Request; requested regeneration
  creates and links a replacement; blank guidance is refused; Start New Proposal
  resets the workflow.
- **Evidence:**
  `artifacts/qa/20261108-content-revision-guidance/report.md`.
- **Boundary:** no live model/API/Docker/normal-launcher path was used for this
  focused correction. An existing user-owned app process was observed and left
  untouched.

- **Tested revision:** `6887ab9` - Prevent content proposal selection recursion,
  following deterministic Content Review readiness at `438a01f`.
- **Current equivalent after consolidation:** `c569cbc`, following `12ea0ff`.
- **QA result:** PASS on the exact clean revision: 9 Avalonia QA tests, 11
  Content tests, an API Release build, and one connected real-model lifecycle.
- **Connected behavior:** the real local model generated an Emberbound creature;
  the UI persisted and reloaded it, displayed separate mechanical and balance
  results, recorded revision/approval/rejection decisions, preserved replacement
  linkage, and produced an approved export with provenance. The previous native
  stack overflow did not recur.
- **Evidence:** `artifacts/qa/connected-desktop-6887ab9/report.md`.
- **Boundary:** this is headless production-shaped UI evidence with isolated
  services. It does not claim manual launcher, interactive file-picker, or
  visual screenshot verification.

## Historical Clarification Dialog Verification

- **Revision:** `cb3e884` — Integrate focused Avalonia QA infrastructure.
- **QA result:** PASS on the exact revision: two Avalonia headless
  clarification-dialog tests and 26 schema-translation tests passed.
- **Evidence:**
  `artifacts/qa/clarification-dialog-integrated-cb3e884/report.md`.
- **Scope:** the dialog's question display, blank-answer refusal, accepted
  answer, cancellation, and same-request resume behavior; not whole-application
  accessibility or visual-regression approval.

## Latest Verified Desktop Shutdown Revision

- **Revision:** `09c4c4f` — Isolate native shutdown smoke API, following the
  asynchronous shutdown fix at `94c355b`.
- **QA result:** PASS: 5 headless QA checks and the App Release build passed. An
  isolated native process closed through the normal Avalonia lifetime, exited 0
  in 3.35 seconds, and left no process behind.
- **Behavior:** close housekeeping no longer blocks the UI thread; it has an
  eight-second limit and cannot prevent shutdown. The native smoke path can use
  a process-local API URI so QA never contacts user projects.
- **Evidence:** `artifacts/qa/desktop-shutdown-ds001-09c4c4f/report.md`.

## Latest Verified Content Persistence Revision

- **Revision:** `bf19ae5` - Add isolated content API verifier, including the
  Mongo persistence correction at `d70d7b4`.
- **QA result:** PASS on the exact clean revision. The focused persistence test,
  11 content tests, and 5 Avalonia QA tests passed; the API and verifier Release
  builds completed without warnings or errors.
- **Live isolation:** QA used tmpfs Mongo storage, a random database, and an
  ephemeral loopback API port. A nested proposal and approved decision were
  saved and reloaded successfully, then the disposable project, process, and
  container were removed. No serialization or unhandled-error markers appeared.
- **Safety:** the reusable .NET verifier refuses the normal development port
  5080, so it cannot accidentally exercise the user's regular project stack.
- **Evidence:** `artifacts/qa/mongo-content-proposal-bf19ae5/report.md`.

## Latest Verified Normal-Flow Stabilization

- **Local generation (`4e4dee8`):** the production Ollama prompt/parser with
  local `gemma3:12b` produced a complete Emberbound creature that passed
  deterministic schema validation. Evidence:
  `artifacts/qa/content-generation-live-4e4dee8/report.md`.
- **Validation and balance presentation (`e071693`):** Content Review now shows
  separate mechanical and advisory panels, including clear no-profile behavior
  without inventing a universal score. App build, 8 QA tests, 11 content tests,
  and default/minimum-size control-tree checks passed. Evidence:
  `artifacts/qa/content-review-presentation-e071693/report.md`.
- **Game Data entry creation (`0da828e`):** Add Selected Entry now derives all
  required starter fields from the active game-owned schema instead of creating
  an empty values object. App build, 5 Game Data tests, and 8 QA tests passed.
  Evidence: `artifacts/qa/schema-aware-game-data-0da828e/report.md`.
- **Decision lifecycle (`0656cb2`):** isolated live API/Mongo verification passed
  for revision request, version-2 replacement linkage, approval, rejection,
  reload, and approval-gated export provenance. Evidence:
  `artifacts/qa/content-decision-lifecycle-0656cb2/report.md`.
- **Current launcher (`66978af`):** normal startup detects stale desktop and API
  sources, uses bounded single-worker restore/build, supports update-only and
  desktop-only rebuilds, reuses current services, opens no GUI in update-only
  mode, and leaves no launcher-owned build worker. Evidence:
  `artifacts/qa/launcher-bounded-66978af/report.md`.

## Latest Verified Development Infrastructure

- **Revision:** `f2fc132` — Add owner notification and watchdog infrastructure.
- **QA result:** PASS on the exact clean revision. QA independently verified
  PowerShell parsing, project Stop-hook filtering, asynchronous playback-worker
  receipts for all three alert categories, ordinary-completion silence, watchdog
  suspected/confirmed interruption classification, terminal-state suppression,
  cooperative stop, and ignore rules.
- **Evidence:** `artifacts/qa/owner-notifications-f2fc132/report.md`.
- **Known limitation:** only the owner can trust a project-local Codex hook.
  Until `/hooks` (or Desktop Settings > Hooks) approves it, the coordinator must
  invoke the tested direct alert fallback before any marked owner-action stop.

## Latest Verified MVP Milestone

- **Revision:** `32c8f01` — Define two-system creature MVP contracts.
- **Advisor assessment:** GREEN. The contract work is game-owned, remains within
  the meta-schema boundary, and needs no new owner decision. The advisor's YELLOW
  risk—fixed system, balance, revision, and export inputs before implementation—is
  addressed by `docs/mvp-demonstration-contracts.md` and its two fixtures.
- **QA result:** PASS on the exact clean revision: 23 Release schema-validation
  tests passed. QA verified both schemas, valid/invalid/advisory fixture behavior,
  rule/profile traceability, required lifecycle/export fields, and mechanical
  distinction without universal creature, dice, or challenge-rating code.
- **Evidence:** `artifacts/qa/mvp-contracts-32c8f01/report.md`.

## Latest Verified MVP Evaluation Layer

- **Revision:** `5f0449c` — Add generic content balance evaluation service.
- **QA result:** PASS on the exact clean revision: 3 content-evaluation tests
  and 23 schema-validation regression tests passed.
- **Scope:** generic, game-owned entity/property profile evaluation; existing
  active-schema validation remains the source of hard mechanical violations,
  while numeric and explicitly requested collection-count signals remain advisory
  balance concerns. No creature, dice, CR, or cross-game formula was added.
- **Evidence:** `artifacts/qa/content-evaluation-5f0449c/report.md`.

## Latest Verified MVP Lifecycle Layer

- **Revision:** `24f67b1` — Add content proposal lifecycle persistence.
- **QA result:** PASS on the exact clean revision: 6 content lifecycle tests and
  a Release API build passed with no warnings/errors.
- **Scope:** proposal versions retain exact active-schema and Working Rule Set
  revisions; revision guidance/replacement linkage is required; decisions are
  append-only artifacts separate from canonical game data; Mongo/API endpoints
  remain project-scoped.
- **Evidence:** `artifacts/qa/content-lifecycle-24f67b1/report.md`.

## Latest Verified MVP Generation Layer

- **Revision:** `0fa44c9` — Add guarded content proposal generation.
- **QA result:** PASS: 8 content tests and 23 schema-validation regression tests
  passed. Model output is limited to a strict, reviewable candidate for the
  requested game-owned entity type; it never persists or applies game data.
- **Evidence:** `artifacts/qa/content-generation-0fa44c9/report.md`.

## Latest Verified MVP Review Layer

- **Revision:** `f2a8b97` — Add content proposal review workspace.
- **QA result:** PASS on the exact clean revision: 3 Avalonia headless tests,
  8 content tests, and 23 schema-validation regression tests passed.
- **Scope:** Content Review is a proposal-only workspace. It loads a project’s
  persisted proposal/decision history, prevents no-context actions, submits one
  bounded local-model candidate against the active schema and Working Rule Set,
  shows structural validation only for the matching active-schema revision, and
  records approval, rejection, or a guided revision request without changing
  canonical game data. The screen explicitly does not invent a universal balance
  score when a project has no game-specific balance profile.
- **Evidence:** `artifacts/qa/content-review-f2a8b97/report.md`.
- **Limit:** QA intentionally did not exercise live Ollama, API, Mongo, Docker,
  or user data. The existing deterministic service and fixture tests remain the
  evidence for those isolated domains until an end-to-end demonstration run.

## Latest Verified MVP Balance-Profile Layer

- **Revision:** `d75b24c` — Scope balance profile upserts to projects (following
  implementation at `e451968`).
- **QA result:** PASS after one corrected medium-severity isolation defect: API
  Release build passed and 9 content tests passed. The original QA pass also
  covered 3 headless UI tests and 23 schema-validation regressions.
- **Scope:** Profiles are project-owned, revisioned, and tied to an exact active
  schema revision and content type. They retain source Working Rule IDs, named
  signals, and references. Content Review applies only a matching profile and
  presents advisory concerns separately from mechanical violations; otherwise it
  assigns no universal score. The profile editor remains optional and expects
  explicit game-owned JSON data.
- **QA correction:** BP-001 found a global Mongo upsert key. `d75b24c` scopes
  the filter to both project and profile ID; QA independently retested it.
- **Evidence:** `artifacts/qa/balance-profile-e451968/report.md` and
  `artifacts/qa/balance-profile-bp001-d75b24c/report.md`.
- **Limit:** Mongo/API behavior was statically reviewed, not live-database
  exercised. This remains a final two-system demonstration check.

## Latest Verified MVP Export Layer

- **Revision:** `ac87891` — Add approved content JSON export.
- **QA result:** PASS: 11 content tests, 3 headless UI tests, and 23
  schema-validation regressions passed; the App Release build passed with no
  warnings or errors.
- **Scope:** Only a proposal whose latest decision is approval can export. The
  portable JSON artifact contains the candidate content plus game-schema,
  Working Rule Set, proposal-version, and designer-decision provenance. Export
  does not modify canonical game data.
- **Evidence:** `artifacts/qa/content-export-ac87891/report.md`.
- **Limit:** The interactive save picker/file-write path and live services were
  intentionally not exercised by isolated QA; final demonstration evidence must
  cover observable exported artifacts.

## Latest Verified Complete Publication Layer

- **Revision:** `89fefcd` — Include evaluation context in publications.
- **QA result:** PASS on the exact revision: 13 Publication tests, 4 focused
  Avalonia headless Publication tests, and API/App Release builds.
- **Scope:** immutable snapshots combine canonical Working Rules, the active
  schema, applied Game Data, and current game-specific evaluation references.
  Ready Markdown remains reader-facing; manifests preserve technical provenance.
- **Evidence:** `artifacts/qa/20261115-evaluation-publications/report.md`.
- **Advisor:** GREEN. Milestone 5 is functionally complete; proceed to the final
  connected demonstrations rather than adding another publication subsystem.

## Open Defects And Technical Limits

- No confirmed product defect is currently open.
- Owner-operated manual testing of the Project Inventory, Development Plan,
  coordinated expansion, and schema-handoff screens is deferred to the testing
  backlog. These areas retain automated evidence but must not be described as
  owner-verified until that later hands-on pass is completed.
- The environment still cannot retrieve authoritative Codex allowance
  percentages automatically. The owner reported 100% five-hour and 35% weekly
  remaining before the `89fefcd` cycle on 2026-11-16. A later autonomous
  iteration requires a supported reading or a new explicit owner report.
- QA observed 47 residual `dotnet` processes that predated the latest bounded
  test run. Current low-worker commands did not increase the count. Their command
  lines could not be read without elevated Windows process inspection, so they
  were not terminated while ownership remained uncertain.
- On 2026-11-10 both supported Windows computer-control surfaces failed before
  listing windows with `failed to start Node runtime: The system cannot find the
  path specified. (os error 3)`, including after a runtime reset. This is an
  environment/tooling blocker to automated normal-launcher visual evidence, not
  a reproduced WorldSeed defect.
- A user-running Debug `WorldSeed.App.exe` can lock Debug build output. QA uses
  isolated Release builds and must not terminate a user-owned process.
- Approved screenshot baselines and broader desktop accessibility/high-DPI review
  remain future QA work, not a failure of the verified dialog workflow.

## Approved MVP Direction And Remaining Decisions

The owner-approved class MVP is the complete experienced-designer workflow in
decisions 0015 and 0016, `docs/mvp-plan.md`, and `qa/MVP_ACCEPTANCE.md`. It begins with
several loose files and ends with a substantially fleshed-out, mechanically validated, and
human-readable game. The prior creature demonstration satisfies a subset of this
contract and remains evidence rather than the finish line.

No owner decision blocks the first milestone. The owner deliberately left
“fully fleshed out” as a product-sufficiency judgment rather than a universal
numeric threshold; final acceptance therefore includes an owner-observed
demonstration using the supplied D&D corpus. Sword of Truth remains a development
case. Balance evaluation is the first stretch goal rather than an MVP gate.

## Advisor Review Of Expanded MVP Scope

- **Date reviewed:** 2026-11-13.
- **Assessment:** GREEN. Decision 0015 expands the demonstration standard while
  preserving the original capstone architecture, game-agnostic boundary, human
  authority, and system-specific evaluation.
- **YELLOW guidance adopted:** project planning will surface minimum evaluation
  coverage early; dependencies and publication links remain bounded to explicit
  project-owned evidence; beginner polish and universal planning/retrieval
  engines remain deferred.
- **Owner decisions:** none required before milestone 1.

## Historical Advisor Review Of Creature Slice

- **Revision reviewed:** `4b082d3`.
- **Assessment:** GREEN. The creature vertical slice preserves the proposal's
  complete-workflow intent while keeping creature concepts and balance profiles
  game-specific.
- **Critical owner decisions:** none beyond explicit activation of autonomous
  development.
- **YELLOW implementation risks:** select and document the two systems, their
  balance-reference datasets, export fields/format, and revision comparison before
  the corresponding implementation milestones.

## Latest Advisor Stabilization Review

- **Revision reviewed:** `6887ab9` and its connected QA report.
- **Assessment:** GREEN. The connected Emberbound run closes the reopened
  functional-usability blocker, while the deterministic Emberbound and Quiet
  Horizons demonstration remains the required cross-system evidence.
- **Optional hardening:** manual launcher/file-picker visual verification, a
  fully API-activated balance-profile fixture path, and applying approved
  proposals to canonical Game Data are not approved MVP requirements.
- **Owner decisions:** none.

## Latest Advisor Schema-Coverage Review

- **Revision reviewed:** `0550b71` and the owner's SOT chainmail observation.
- **Assessment:** YELLOW, non-blocking. Correct schema conformance was GREEN;
  silent omission of requested but unrepresentable concepts was a bounded
  usability risk rather than an MVP architecture failure.
- **Response:** completed at verified revision `3241c82`. WorldSeed now reports
  game-specific schema gaps without inventing an armor property or universal
  balance model.
- **Remaining owner decision:** whether the SOT schema should actually gain an
  armor-value rule/property and references is a game-design choice, not an
  implementation assumption. It is not required to verify the generic workflow.

## Historical Creature-Slice Completion Review

- **Revision and evidence reviewed:** application revision `29719c4`, its QA
  report, the two-system demonstration contracts/results, connected Emberbound
  evidence, and the owner's normal-launcher smoke.
- **Assessment:** GREEN for the historical creature-slice criteria. Decision
  0015 subsequently expanded the active MVP; this finding does not claim that
  the complete-game authoring MVP is finished.
- **Non-blocking limitation:** Windows visual automation remains unavailable, and
  the lineage QA was headless rather than screenshot-based. This is optional UX
  and automation debt, not missing functional acceptance evidence.
- **Continuation boundary:** rule-conforming expansion, full-game planning, and
  human-readable publication are now part of the active MVP under decision 0015.

## Remaining Authorized Work

- Finish the owner-supplied D&D corpus demonstration through normal persistent
  application paths, reviewed mechanic completion, multi-type content and
  evaluation, then a smaller mechanically different genericity check. SOT
  remains development-only and is excluded from the final presentation.
- Preserve the optional future retrieval seam; semantic embeddings remain
  unnecessary while the structured project context is sufficient.

## Next Action Required

Owner manual bug passes may begin after closing the app normally and rebuilding
both services/client once with `RunWorldSeed.bat --rebuild`. Use existing projects
or fresh disposable projects created in the GUI; QA state JSON is not importable.
Next coordinator cycle should handle reported functional blockers and confirm
post-fix connected-generation output/guarded server writes. Do not repeat the
old ingestion checkpoint. Continue content breadth and eventual reader artifact
work once those paths are usable. A smaller live second-game workflow remains before
claiming final MVP completion. Balance evaluation is deferred under decision
0016. Reuse successful captures;
do not rerun intake or claim MVP completion from the verified partial path.
