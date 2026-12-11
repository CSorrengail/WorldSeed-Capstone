# WorldSeed

**Design tabletop role-playing games with local AI, structured rules, and designer review.**

WorldSeed helps turn loose game-design notes into a cohesive rule set, a game-specific schema, reviewed content, and a Markdown sourcebook. Its meta-schema describes how a game defines its structures; it does not require every game to have combat, classes, monsters, or any other fixed set of concepts.

Model output is proposed material. The designer reviews, revises, approves, or rejects it before it becomes canonical game content.

WorldSeed began as an AI capstone project and remains an evolving prototype. The workflow is implemented, but model reliability, sourcebook organization, and the interface still need refinement. Structural validation does not prove that an interpretation is faithful or that a game is balanced.

## Architecture

| Component | Location | Responsibility |
| --- | --- | --- |
| Avalonia desktop application | Your computer | Project management, editing, review, and export |
| ASP.NET Core API | Docker | Project operations and persistence services |
| MongoDB | Docker, with a persistent volume | Sources, rules, schemas, content, decisions, and history |
| Ollama and downloaded models | Your computer | Local language processing and generation |

By default, the desktop application connects to the API at `http://localhost:5080` and Ollama at `http://127.0.0.1:11434`. The GUI is a native application, not a browser interface or a desktop inside Docker. Model files and original local documents are not bundled into the containers.

## Requirements

These instructions cover **Windows**. The application uses Avalonia, but Linux and macOS setup and behavior have not been verified.

Install:

- [Git](https://git-scm.com/downloads), or download and extract this repository.
- [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). Install the **SDK**, not just the runtime: the launcher builds the desktop client from source.
- [Docker Desktop](https://www.docker.com/products/docker-desktop/), with Linux containers and Docker Compose available.
- [Ollama for Windows](https://ollama.com/download/windows), plus a downloaded local text-generation model.

Initial setup needs internet access for packages, container images, and model downloads. Model speed and memory requirements depend on your hardware and model choice. Larger models may be slow without sufficient GPU memory or RAM.

## Quick Start

### 1. Download the Repository

In **Command Prompt**:

```cmd
git clone https://github.com/CSorrengail/WorldSeed-Capstone.git
cd WorldSeed-Capstone
```

For a ZIP download, extract it and open Command Prompt in the directory containing `RunWorldSeed.bat`.

### 2. Install a Local Model

Install and start [Ollama](https://ollama.com/download/windows). Reopen Command Prompt if the `ollama` command is not yet available.

Download Qwen3:

```cmd
ollama pull qwen3:14b
```

**About `qwen3:12b`:** Ollama's official Qwen3 library does not currently list that tag. The command above uses the available `14b` model. A smaller available option is `ollama pull qwen3:8b`. Check the [official Qwen3 tags](https://ollama.com/library/qwen3/tags) for current choices. These are installation examples, not a guarantee of correct results in WorldSeed.

Confirm the model is installed:

```cmd
ollama ls
```

Keep Ollama running while using WorldSeed. If its background service is not running, start `ollama serve` in a separate terminal. An interactive `ollama run` chat is unnecessary: WorldSeed sends requests directly to Ollama. See the [Ollama CLI reference](https://docs.ollama.com/cli) for other commands.

### 3. Configure the Database

Start Docker Desktop and wait until its engine is ready.

Before the first launch, copy the configuration template and choose a database password:

```cmd
copy deploy\.env.example deploy\.env
notepad deploy\.env
```

Set `MONGO_ROOT_PASSWORD`. Leave `WORLDSEED_API_PORT=5080` for the standard launcher. The `.env` file is ignored by Git. Choose the password before MongoDB's first initialization; editing the file later does not change an existing database user's password.

If `.env` does not exist, the service script creates it from the template automatically. Explicit configuration avoids using the template's default local password.

### 4. Launch WorldSeed

```cmd
RunWorldSeed.bat
```

You can also double-click the batch file. It starts the API and database as needed, builds the desktop application, and opens the GUI. The first launch takes longer because dependencies and images must be downloaded and built. Later launches reuse healthy services and existing builds, checking source changes to decide whether rebuilding is necessary.

At startup, select an existing project or create one. In **Sources**, select the installed model, such as `qwen3:14b`, and import your notes. The initial importer supports **`.txt` files**; convert other document formats to text first. Process the sources and answer any clarification questions.

Start with a small input while learning the workflow. Large projects can require many model requests, even when each request is bounded.

## Using the Workspaces

| Workspace | Purpose |
| --- | --- |
| **Sources** | Import notes, clarify their meaning, and review source-grounded drafts. |
| **Rules** | Build a cohesive Working Rule Set from processed drafts. |
| **Schema** | Account for rules, build game structures, and review schema changes and content-type consolidation. |
| **Project Inventory** | Inspect existing rules, structures, content, and gaps. |
| **Development Plan** | Review, revise, and approve a plan for expanding the game. |
| **Content Expansion / Content Review** | Generate proposals, inspect validation findings, and approve, reject, or revise them. |
| **Game Data** | Inspect and edit canonical entries against the active schema. You do not need to manually add one entry for every content type to continue the workflow. |
| **Evaluation Assistance** | Review available evaluation support. Game-specific balance configuration is separate from structural validation. |
| **Publication** | Create snapshots, organize chapters, review prose, and export editions. |

The workflow supports iteration. Changes to rules or schemas can require refreshing later stages. Initial documents need not define an entire finished game; proposed additions remain subject to designer review.

For sourcebook output, create a **current snapshot**, propose or edit an outline, and select **Organize And Save Outline**. Review placement and use **Draft Selected Chapter** before drafting the whole book. Approve the prose you want included, then **Mark Ready** and **Export Ready Markdown**. **Export Snapshot Markdown** produces the underlying reference snapshot instead. Unapproved sections retain original-text fallbacks, and unresolved placement prevents a sourcebook from being marked ready.

## Storage and Persistence

Projects live in MongoDB's `worldseed` database, not in individual project folders. Under the default Compose configuration, database storage is the Docker volume `worldseed_worldseed-mongo-data`.

- Ordinary container restarts and rebuilds preserve that volume.
- Imported source text is stored with the project; original files remain on your computer.
- Exported Markdown and manifests are saved wherever you choose.
- Desktop logs and local settings normally live under `%LOCALAPPDATA%\WorldSeed`.
- Ollama manages its model storage separately.

Deleting the MongoDB volume deletes saved projects. An exported rulebook is not a complete project backup.

## Launcher and Service Commands

Run these from the repository root in Command Prompt:

| Command | Action |
| --- | --- |
| `RunWorldSeed.bat` | Start services as needed and launch the GUI. |
| `RunWorldSeed.bat --verbose` | Show Docker and desktop build output. |
| `RunWorldSeed.bat --check` | Check API health without launching the GUI or starting services. |
| `RunWorldSeed.bat --restart` | Close the desktop instance from this checkout and launch another. |
| `RunWorldSeed.bat --rebuild --restart` | Force API and desktop rebuilds, restarting the existing desktop instance first. |
| `RunWorldSeed.bat --rebuild-app --restart` | Force a desktop rebuild and restart. |
| `RunWorldSeed.bat --update-only` | Update services/client as needed without opening the GUI. Close the existing client first. |
| `deploy\worldseed-local.bat logs` | Follow service logs; Ctrl+C stops following. |
| `deploy\worldseed-local.bat down` | Stop containers while retaining project data. |

For an intentionally empty installation, `deploy\worldseed-local.bat reset` asks for confirmation, **permanently deletes the database volume**, and recreates the services. It is not a routine troubleshooting step for an existing project.

## Repository Structure

```text
WorldSeed-Capstone/
├── RunWorldSeed.bat              # Windows launcher
├── WorldSeed.slnx                # Application and test solution
├── src/                         # C#/.NET application and libraries
├── tests/                       # Unit, integration, and headless UI tests
│   └── Fixtures/                # Actively used schemas and test inputs
├── scripts/
│   └── Invoke-BoundedDotNet.ps1  # SDK helper that limits build workers
└── deploy/
    ├── Dockerfile               # API build/runtime image
    ├── docker-compose.yml       # API, MongoDB, and persistent volume
    ├── .env.example             # Local configuration template
    └── worldseed-local.bat      # Start, stop, logs, and reset commands
```

| Source Project | Responsibility |
| --- | --- |
| `WorldSeed.App` | Avalonia UI, workflow coordination, and service clients. |
| `WorldSeed.Api` | ASP.NET Core HTTP API for project operations. |
| `WorldSeed.Persistence.Mongo` | MongoDB implementations of persistence interfaces. |
| `WorldSeed.SourceIngestion` | Plain-text source import. |
| `WorldSeed.DesignSessions` | Projects, source notes, clarification sessions, and change records. |
| `WorldSeed.LlmIntegration` | Ollama communication and shared model-request contracts. |
| `WorldSeed.RuleDrafting` | Source-grounded drafting and citation validation. |
| `WorldSeed.WorkingRules` | Working rules, provenance, and preparation checkpoints. |
| `WorldSeed.SchemaTranslation` | Schema proposals, rule accounting, extension, and merging. |
| `WorldSeed.SchemaValidation` | Generic schema definitions and structural validation. |
| `WorldSeed.GameData` | Game entries, schema activation/transitions, and type consolidation. |
| `WorldSeed.Content` | Content proposals, designer decisions, validation, and balance support. |
| `WorldSeed.ProjectPlanning` | Inventories, development plans, and expansion coordination. |
| `WorldSeed.Publication` | Snapshots, editions, chapter placement, editorial drafts, and Markdown assembly. |

The conceptual separation is **meta-schema → game-specific schema → game data → publication**. Game concepts belong in a project's schema rather than being hard-coded into the universal framework.

## Development and Tests

Projects target .NET 8. The `.slnx` file requires tooling that understands that solution format; individual `.csproj` files can also be built, as the launcher does.

Use the bundled bounded-build helper for SDK work. For example, run this standalone publication suite from **PowerShell**, without starting Docker or Ollama:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Invoke-BoundedDotNet.ps1 -Operation Restore -Project tests/WorldSeed.Publication.Tests/WorldSeed.Publication.Tests.csproj
powershell -NoProfile -ExecutionPolicy Bypass -Command "& './scripts/Invoke-BoundedDotNet.ps1' -Operation Test -Project 'tests/WorldSeed.Publication.Tests/WorldSeed.Publication.Tests.csproj' -AdditionalArguments @('-c','Release')"
```

Test projects generally mirror the source libraries. `WorldSeed.Qa.Tests` contains headless Avalonia checks and opt-in local-model checks. MongoDB integration tests require an isolated test database; never point them at working project data. Live-model checks are distinct from deterministic tests and do not establish that every generated result is correct.

## Troubleshooting

- **No model appears:** confirm Ollama is running, check `ollama ls`, and refresh the model list in Sources. Use a text-generation model rather than an embedding-only model.
- **Startup fails:** run `RunWorldSeed.bat --verbose`; check Docker Desktop and the .NET SDK installation.
- **An old desktop instance remains:** use `RunWorldSeed.bat --restart` instead of opening additional instances.
- **Changes are not visible:** use `RunWorldSeed.bat --rebuild --restart` to force both builds.
- **The API is unavailable:** check `http://localhost:5080/health` and `deploy\worldseed-local.bat logs`.
- **A model request fails or produces unsuitable content:** inspect its diagnostic and desktop logs. Smaller inputs can help, but valid JSON does not guarantee faithful mechanics or readable prose. Compare with the sources and request revisions before approval.

The default deployment is intended for local use. Hosted-model integrations, packaged distribution, broader platform verification, and more reliable sourcebook editing remain development work.
