# STS2 Agent Bridge

`Sts2AgentBridge` is a Slay the Spire 2 mod scaffold for two-way agent integration:

- Export the current run/combat state as structured JSON.
- Append event snapshots and combat-history deltas to local JSONL logs.
- Accept terminal or backend commands over a localhost HTTP endpoint.
- Dispatch supported player actions on the Godot main thread.

The first implementation intentionally keeps the command layer small and explicit. Read-only state and logging are usable first; action support can be expanded command by command after each game API path is verified.

## Local API

Default bind address:

```text
http://127.0.0.1:17262/
```

Endpoints:

- `GET /state` returns the current structured snapshot.
- `GET /events?limit=100` returns recent bridge events.
- `POST /command` queues a command for execution in the game thread.

Examples:

```bash
curl http://127.0.0.1:17262/state
curl -X POST http://127.0.0.1:17262/command \
  -H 'Content-Type: application/json' \
  -d '{"type":"end_turn"}'
curl -X POST http://127.0.0.1:17262/command \
  -H 'Content-Type: application/json' \
  -d '{"type":"play_card","hand_index":0,"target_combat_id":1}'
curl -X POST http://127.0.0.1:17262/command \
  -H 'Content-Type: application/json' \
  -d '{"type":"use_potion","slot_index":0,"target_combat_id":1}'
```

## Command Schema

Supported commands in this scaffold:

- `snapshot`: append and return a fresh state snapshot.
- `end_turn`: call the local player's end-turn command.
- `play_card`: enqueue `PlayCardAction` for a card in hand.
- `use_potion`: enqueue `UsePotionAction` for a potion slot.

Planned commands:

- non-combat choice selection
- map navigation
- reward screen choices
- shop and rest-site decisions
- raw player-choice resumption for paused game actions

## Logs

Logs are written under the platform local-app-data folder:

```text
Sts2AgentBridge/logs/bridge-events.jsonl
Sts2AgentBridge/logs/snapshots.jsonl
```

The exact root is resolved with `Environment.SpecialFolder.LocalApplicationData`, so it is user-writable and does not depend on the game install directory.

## Development Notes

The scaffold follows the analysis in `../docs/STS2-DECOMPILED-SOURCE-ANALYSIS-ZH.md`:

- `RunManager.Instance.DebugOnlyGetState()` for run-level state.
- `CombatManager.Instance.DebugOnlyGetState()` for combat-level state.
- `CombatManager.Instance.StateTracker.CombatStateChanged` for live UI-visible updates.
- `CombatManager.Instance.History.Changed` for combat history deltas.
- `RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(...)` for player-driven actions.

The command server does not directly mutate game state from its listener thread. It queues requests and `BridgeNode._Process` drains them on the Godot main thread.
