# AGENTS.md

## Current QA workflow: non-implementing (2026-11-06)

Delegate scoped QA to the project custom agent `qa_engineer` in [.codex/agents/qa_engineer.toml](.codex/agents/qa_engineer.toml). Read [invocation and boundaries](qa/SUBAGENT.md), [the runbook](qa/RUNBOOK.md), and [report requirements](qa/REPORT_TEMPLATE.md). The earlier setup's autonomous repair instructions are superseded: QA tests and reports; the parent/implementer owns fixes.

Routine QA must not modify production code, application configuration, tracked tests/fixtures or approved baselines. Write reports and temporary outputs under artifacts/qa; never restore another agent's changes. Run only the parent's assigned scope; a comprehensive run needs an explicit assignment. Databases, ports and app data must be isolated. Never use the normal app launcher for QA. Return actual commands, tested revision/dirty state, pass/fail and skipped/blocked checks, reproducible defects, severity, evidence and recommended corrections directly to the parent. Do not start autonomous repair cycles or merge changes.

All development/QA SDK restore, build, test, and publish commands must use
`scripts/Invoke-BoundedDotNet.ps1`. This applies to external temporary probes as
well as repository projects. Restore needs its own worker limits; limiting only
the subsequent build is insufficient. Never fall back to raw `dotnet restore`,
`dotnet msbuild -t:Restore`, or `dotnet run` after a wrapper failure. Stop and
report missing assets/failures instead. Direct execution of already-built DLLs
and read-only SDK inventory commands remain permitted. Audit process counts
before and after SDK operations; stop further launches on unexplained growth.

## Permanent Three Agent Workflow

Current owner scope adjustment (2026-11-19, decision 0016): balance evaluation
is the first stretch goal after MVP completion, not an acceptance gate. Keep
mechanical/schema validation required and preserve existing balance features,
but do not spend MVP cycles completing balance profiles or assistance.

The default authorized cycle is capped at two implementation iterations and one
consolidated QA pass, then STOP and report. This cap includes QA preparation and
does not authorize an open-ended repair loop. A new defect goes on the next-cycle
backlog after the pass unless the owner explicitly extends this cycle. Fresh
allowance percentages authorize the agreed bounded cycle, not unlimited work.

The primary development agent is the coordinator. It organizes authorized work
into bounded development cycles containing multiple coherent implementation
iterations. During a cycle it identifies applicable requirements, implements and
commits reviewable revisions, and runs proportionate developer checks. At the end
of the cycle it prepares one consolidated QA handoff and delegates independent
verification to `qa_engineer`. The handoff must name every revision in scope,
intended behavior, acceptance criteria, exact relevant checks, isolation
requirements, and any limits on the test scope.

Do not invoke QA after every small implementation commit. Use an earlier focused
QA pass only when a high-risk boundary cannot safely wait, a defect blocks the
remaining cycle, or the owner explicitly requests it. Connected local-model and
broad regression testing normally belong at the cycle boundary. This batching is
required to preserve the owner's limited Codex usage while retaining independent
verification.

If QA reports a defect, the primary agent investigates and corrects it, then
delegates retesting. It repeats only while there is meaningful progress. After
three unsuccessful attempts at the same defect, it records the evidence and
escalates rather than looping indefinitely. QA never implements a correction.

At major milestones, significant architectural changes, recurring development
problems, or when priority is uncertain, the primary agent delegates a bounded
read-only assessment to `project_advisor` in
[.codex/agents/project_advisor.toml](.codex/agents/project_advisor.toml). The
advisor evaluates evidence using [the project reference register](docs/project-reference.md).
Its GREEN/YELLOW/RED findings must be considered. A YELLOW finding does not block
unrelated authorized work; a RED finding blocks only the affected work until the
owner resolves it.

Responsibilities are deliberately separate:

- **Development:** implementation, defect correction, documentation, Git,
  worktree coordination, commits, and handoffs.
- **QA:** independent testing, test-case design, UI verification, regression
  testing, and defect reporting. No production implementation changes.
- **Project Advisor:** independent requirements, architecture, priority, scope,
  and completion-risk assessment. No implementation, testing, Git changes, or
  unilateral requirements changes.

Never silently reinterpret unclear requirements to continue work. Before the
owner explicitly activates autonomous execution, do not start a new feature or
advance to an unapproved task. Once activated, routine implementation and
verification may proceed without per-step approval, but stop or escalate for an
owner decision, unresolved ambiguity, critical safety/architecture problem,
missing required resource or permission, execution limit, or completion of all
authorized tasks.

Maintain [docs/project-status.md](docs/project-status.md) after verified work.
This owner-specific status record and manual testing notes are local, ignored
files. Preserve existing local copies. In a fresh checkout, initialize a local
status record from the tracked requirements, decisions and Git evidence rather
than assuming missing personal notes are authoritative project decisions.
It is the concise persistent record of the current task, latest verified revision
and QA evidence, outstanding defects, advisor findings and unresolved decisions,
remaining authorized tasks, and next owner action. Do not duplicate detailed QA
reports or decision records there.

Do not create a tracked documentation commit for each QA run, testing result, or
status refresh. Detailed run evidence belongs under ignored `artifacts/qa`.
Accumulate tracked testing summaries and project-status updates, then commit them
periodically as one consolidated documentation commit at a meaningful milestone.
Keep functional implementation and defect-fix commits separate from that batched
documentation commit.

## Owner Intervention Notifications

Owner-specific hooks, audio/watchdog scripts and their operations guide are
optional local files excluded from Git. Preserve installed local copies and use
them when available. A fresh checkout must not assume these files exist or run
missing scripts. Report notification availability before enabling unattended
work; do not claim an alarm was delivered when no local mechanism is installed.

Use the project-scoped notification system documented in
[`docs/operations/owner-notifications.md`](docs/operations/owner-notifications.md).
Sound an alert only when the main development agent is stopping because owner
attention is required. Before such a final response, update project status
and invoke `scripts/Notify-Owner.ps1` directly as a fallback unless the tracked
Codex Stop hook has been reviewed and trusted. The final response must begin at
character zero with exactly one of these markers:

- `ACTION REQUIRED: OWNER DECISION`
- `ACTION REQUIRED: HUMAN INPUT`
- `ACTION REQUIRED: BLOCKER`

Do not sound any notification or use these markers for ordinary task completion,
progress, QA reports, non-blocking advisor findings, successful milestones, or
suspected inactivity while development may still be running. Keep the watchdog state current: set it to
`AwaitingOwner` before a marked stop, `Completed` only after the full approved
MVP is independently verified, and `IntentionalStop` for a planned shutdown.
The watchdog may log suspected inactivity silently. It may sound only for a
confirmed monitored-process termination, because that proves the development
process stopped unexpectedly. It must never restart Codex, bypass account limits,
or terminate a user-owned process.

Before starting each new autonomous development iteration, retrieve the current
Codex five-hour and weekly remaining-usage percentages from a supported source
(the current Codex `/status` view or Settings > Usage). If either applicable
allowance has 5% or less remaining, stop before beginning the iteration, record
which allowance caused the stop, and wait for explicit owner authorization to
resume. If both values cannot be retrieved reliably, stop rather than assuming
usage is available. Never redeem a reset, purchase credits, or continue on
promotional/purchased credits without explicit owner authorization.

## Project: WorldSeed — AI-Assisted Tabletop Role-Playing Game Design System

### Project Purpose

This is a 10-week Master's of Artificial Intelligence capstone project for CSC545 - AI Tools at Neumont University.

The project is an AI-assisted, open-ended tabletop role-playing game (TTRPG) design system. The long-term goal is to allow a TTRPG designer to provide relatively unstructured natural-language rules, mechanics, concepts, and design goals. The system interprets that information, establishes a structured representation of the particular game, assists with generating additional game content, validates that content against the game's own rules, evaluates balance where possible, and keeps the human designer in control through approval/rejection/revision.

The system must NOT assume that every TTRPG contains monsters, items, abilities, characters, spells, classes, levels, hit points, armor classes, or other concepts associated with a particular existing game. Those are examples of possible game concepts, not universal concepts.

The central architectural principle is:

> The system has a universal meta-schema that defines how a TTRPG can define its own structures. The meta-schema does not define what a TTRPG must contain.

### Current Architectural Model

The intended conceptual hierarchy is:

    META-SCHEMA
        |
        | Defines how structures can be described
        v
    GAME SCHEMA
        |
        | Defines the structures used by one particular TTRPG
        v
    GAME DATA
        |
        | Contains actual instances/content
        v
    PLAYABLE GAME CONTENT

The three layers must remain conceptually distinct.

The meta-schema is universal across all TTRPGs created with this system.

The game schema is specific to one TTRPG and can define arbitrary entity types, properties, relationships, behaviors, and rules.

Game data consists of actual instances of those game-specific definitions.

### Reference-Table Inspiration

The designer has professional experience with FAST Enterprises and is intentionally taking inspiration from its reference-table pattern.

In the project, reference definitions should conceptually function like metadata/reference tables that establish the structure of other dynamically defined structures.

The meta-schema therefore behaves somewhat like a relational database's reference-table layer:

- It defines what kinds of definitions are possible.
- It defines how those definitions relate to one another.
- It does not contain actual game content.
- A game-specific definition can effectively establish the structure of a virtual "table" or document.
- Actual content can then conform to that game-specific definition.

Do not prematurely hard-code domain concepts such as Monster, Item, Ability, Character, Weapon, Spell, etc.

### Meta-Schema v0.1

The first draft of the meta-schema currently contains these conceptual definition types:

1. EntityType
2. PropertyDefinition
3. DataTypeDefinition
4. RelationshipDefinition
5. RuleDefinition
6. BehaviorDefinition
7. ValidationDefinition
8. GameSchema

The current draft JSON is:

```json
{
  "metaSchema": {
    "name": "TTRPG Design System Meta-Schema",
    "version": "0.1.0",
    "description": "Universal schema used to define the structure of an individual TTRPG.",

    "definitionTypes": {
      "entityType": {
        "description": "Defines a type of game entity that can exist within a TTRPG.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "description": {
            "type": "string",
            "required": false
          },
          "properties": {
            "type": "reference",
            "target": "propertyDefinition",
            "collection": true,
            "required": false
          },
          "relationships": {
            "type": "reference",
            "target": "relationshipDefinition",
            "collection": true,
            "required": false
          },
          "rules": {
            "type": "reference",
            "target": "ruleDefinition",
            "collection": true,
            "required": false
          },
          "behaviors": {
            "type": "reference",
            "target": "behaviorDefinition",
            "collection": true,
            "required": false
          }
        }
      },

      "propertyDefinition": {
        "description": "Defines a property that can exist on an entity type.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "description": {
            "type": "string",
            "required": false
          },
          "dataType": {
            "type": "reference",
            "target": "dataTypeDefinition",
            "required": true
          },
          "required": {
            "type": "boolean",
            "required": true
          },
          "collection": {
            "type": "boolean",
            "required": true
          },
          "defaultValue": {
            "type": "any",
            "required": false
          },
          "rules": {
            "type": "reference",
            "target": "ruleDefinition",
            "collection": true,
            "required": false
          }
        }
      },

      "dataTypeDefinition": {
        "description": "Defines the type of value that a property may contain.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "baseType": {
            "type": "enum",
            "values": [
              "string",
              "integer",
              "decimal",
              "boolean",
              "date",
              "reference",
              "object",
              "any"
            ],
            "required": true
          },
          "referenceTarget": {
            "type": "reference",
            "target": "entityType",
            "required": false
          }
        }
      },

      "relationshipDefinition": {
        "description": "Defines a relationship between two entity types.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "description": {
            "type": "string",
            "required": false
          },
          "source": {
            "type": "reference",
            "target": "entityType",
            "required": true
          },
          "target": {
            "type": "reference",
            "target": "entityType",
            "required": true
          },
          "cardinality": {
            "type": "enum",
            "values": [
              "oneToOne",
              "oneToMany",
              "manyToOne",
              "manyToMany"
            ],
            "required": true
          },
          "bidirectional": {
            "type": "boolean",
            "required": true
          }
        }
      },

      "ruleDefinition": {
        "description": "Defines a game rule. A rule may be fully structured, partially structured, or primarily natural language.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "description": {
            "type": "string",
            "required": true
          },
          "structured": {
            "type": "boolean",
            "required": true
          },
          "conditions": {
            "type": "object",
            "required": false
          },
          "effects": {
            "type": "object",
            "required": false
          },
          "naturalLanguageRule": {
            "type": "string",
            "required": false
          },
          "appliesTo": {
            "type": "reference",
            "target": "entityType",
            "collection": true,
            "required": false
          }
        }
      },

      "behaviorDefinition": {
        "description": "Defines an action, ability, procedure, or other behavior an entity can perform or possess.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "description": {
            "type": "string",
            "required": true
          },
          "activation": {
            "type": "object",
            "required": false
          },
          "conditions": {
            "type": "object",
            "required": false
          },
          "effects": {
            "type": "object",
            "required": false
          },
          "rules": {
            "type": "reference",
            "target": "ruleDefinition",
            "collection": true,
            "required": false
          }
        }
      }
    },

    "validation": {
      "validationDefinition": {
        "description": "Defines a constraint that can be applied to a game structure or game data.",
        "fields": {
          "id": {
            "type": "string",
            "required": true
          },
          "name": {
            "type": "string",
            "required": true
          },
          "description": {
            "type": "string",
            "required": false
          },
          "target": {
            "type": "string",
            "required": true
          },
          "expression": {
            "type": "object",
            "required": false
          },
          "naturalLanguageRule": {
            "type": "string",
            "required": false
          },
          "severity": {
            "type": "enum",
            "values": [
              "information",
              "warning",
              "error"
            ],
            "required": true
          }
        }
      }
    },

    "gameSchema": {
      "description": "A TTRPG-specific schema constructed using the meta-schema.",
      "fields": {
        "id": {
          "type": "string",
          "required": true
        },
        "name": {
          "type": "string",
          "required": true
        },
        "version": {
          "type": "string",
          "required": true
        },
        "description": {
          "type": "string",
          "required": false
        },
        "entityTypes": {
          "type": "reference",
          "target": "entityType",
          "collection": true,
          "required": true
        },
        "dataTypes": {
          "type": "reference",
          "target": "dataTypeDefinition",
          "collection": true,
          "required": false
        },
        "relationships": {
          "type": "reference",
          "target": "relationshipDefinition",
          "collection": true,
          "required": false
        },
        "rules": {
          "type": "reference",
          "target": "ruleDefinition",
          "collection": true,
          "required": false
        },
        "behaviors": {
          "type": "reference",
          "target": "behaviorDefinition",
          "collection": true,
          "required": false
        },
        "validations": {
          "type": "reference",
          "target": "validationDefinition",
          "collection": true,
          "required": false
        }
      }
    }
  }
}
```

### Special Rules and Unstructured Mechanics

The system must not require every game rule to fit a predefined mechanical structure.

A TTRPG may contain specialized mechanics that have no obvious universal representation. For example, a D&D-like creature might have a specialized trait whose behavior is difficult to decompose into generic fields.

Rules therefore have three conceptual levels of representation:

1. Fully structured rules.
2. Partially structured rules supplemented by natural language.
3. Primarily or entirely natural-language rules.

The natural-language rule should remain authoritative. Structured interpretation is derived information that allows the software to validate, reason about, or simulate the rule when possible.

Failure to fully structure a rule should not prevent the rule from existing in the game.

This principle is important:

> The meta-schema defines what information the system can represent, not what information a TTRPG is allowed to contain.

### AI Rule Interpretation

The system is expected to accept unstructured natural-language game rules.

An intended workflow is:

    Designer's unstructured rules
        ↓
    LLM interpretation
        ↓
    Structured game definitions
        ↓
    Human review/approval
        ↓
    Canonical game schema

The LLM should not be assumed to understand every rule perfectly. The system should preserve original natural-language information and distinguish source information from AI-generated interpretations.

The eventual system should be able to identify uncertainty or ambiguous interpretations rather than silently inventing authoritative mechanics.

### Validation Philosophy

Universal TTRPG-specific validation rules should NOT be hard-coded.

Universal structural validation is appropriate, such as:

- malformed data
- invalid references
- missing required fields
- incorrect data types
- invalid schema relationships

Game-specific validation should be derived from the particular TTRPG's definitions and rules.

A game that defines "characters may equip no more than three abilities" can have that constraint represented in its game-specific rules.

A game with no abilities does not need that constraint.

Natural-language rules that cannot be converted into deterministic validation logic can still exist and remain authoritative, although they may not be machine-verifiable.

### Current Technology Direction

Primary development language: C# / .NET.

Expected technologies include:

- C# / .NET
- ASP.NET Core or an equivalent .NET application architecture
- JSON / JSON Schema
- An LLM API
- MongoDB or another document database for persistent game data
- Vector/embedding retrieval if it proves useful
- Docker / Docker Compose
- Git / GitHub
- xUnit or another .NET testing framework

The database choice is not final.

The meta-schema should be designed independently of the persistence technology.

The developer has relational database experience and is comfortable thinking in terms of reference tables, relationships, keys, and metadata. That experience should be used when designing the conceptual model even if the eventual persistence layer is a document database.

### Containerization Requirement

The project should be containerized using Docker.

The goal is for the complete application environment to be portable and easily testable on another machine.

The intended containerization includes:

- application/backend
- database
- supporting services
- other project infrastructure

The AI models themselves are excluded from the containerization requirement. They may be accessed externally.

Prefer Docker Compose for local orchestration unless there is a compelling reason to use another approach.

Do not introduce container complexity prematurely, but the architecture should remain compatible with this requirement.

### Development Priorities

Current priority is NOT UI, advanced balance systems, image generation, or a production-grade deployment.

The immediate architectural priority is understanding and testing the meta-schema.

Before implementing substantial application code:

1. Examine the current meta-schema.
2. Identify concepts that are genuinely universal.
3. Identify concepts that are accidentally tied to common TTRPGs such as D&D.
4. Stress-test the model against radically different hypothetical TTRPGs.
5. Revise the meta-schema as necessary.
6. Only then begin implementing persistent models and application services.

Do not treat the current v0.1 JSON as immutable. It is a starting hypothesis.

### Testing the Meta-Schema

Use deliberately different hypothetical games to test whether the meta-schema remains generic.

Useful examples include:

- A D&D-like fantasy RPG with creatures, weapons, spells, abilities, and characters.
- A narrative RPG with almost no numeric statistics.
- A science-fiction game where ships are the primary entities.
- A game where the primary entities are factions, resources, and political relationships.
- A strange/custom game containing mechanics that do not fit conventional RPG categories.

The question is not whether these games can be represented with the same game schema.

The question is whether they can all construct their different schemas using the same meta-schema.

### Important Architectural Principle

The system is not intended to be "an LLM that generates TTRPG content."

The intended distinction is:

    LLM = interprets and proposes
    Structured knowledge = stores canonical game information
    Software = enforces structural constraints and performs deterministic operations
    Human designer = approves and controls authoritative game decisions

The project should preserve this distinction throughout development.

### Future Architecture

The eventual architecture is expected to develop toward:

    Natural-language rules
            ↓
    Rule interpretation
            ↓
    Game-specific schema
            ↓
    Structured knowledge base
            ↓
    Content generation/reasoning
            ↓
    Validation
            ↓
    Balance evaluation where applicable
            ↓
    Revision
            ↓
    Human approval
            ↓
    Canonical game knowledge

Do not implement the entire pipeline immediately. Build and validate the underlying representation first.

### Coding Guidance

Prefer clear, maintainable C# over premature abstraction.

Do not hard-code TTRPG concepts merely because they are common.

Do not create classes such as Monster, Spell, Character, or Item as universal domain classes unless later architectural work demonstrates that they belong in a genuinely game-agnostic abstraction.

Prefer generic structures that correspond to the meta-schema.

Keep source natural-language rules separate from derived/structured interpretations.

Preserve versioning because both the meta-schema and individual game schemas will likely evolve.

Write tests for the meta-schema and its interpretation before building large amounts of generation functionality.

When a design decision is uncertain, document the uncertainty rather than silently locking in an assumption.

### Current Immediate Task

The next major task is to review and refine the meta-schema v0.1.

Do not immediately create a full application.

First determine whether the proposed meta-schema can represent arbitrary TTRPG structures without requiring changes to the universal layer.

The developer is specifically interested in whether concepts such as:

- entity types
- properties
- data types
- relationships
- rules
- behaviors
- validations

are sufficient, excessive, or incorrectly defined.

The developer expects the meta-schema to change as testing reveals weaknesses.
