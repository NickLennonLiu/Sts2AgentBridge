#!/usr/bin/env bash
set -euo pipefail

base_url="${STS2_AGENT_BRIDGE_URL:-http://127.0.0.1:17262}"
cmd="${1:-state}"

case "$cmd" in
  state)
    curl -sS "$base_url/state"
    ;;
  events)
    limit="${2:-100}"
    curl -sS "$base_url/events?limit=$limit"
    ;;
  command)
    shift
    curl -sS -X POST "$base_url/command" -H 'Content-Type: application/json' -d "$*"
    ;;
  end-turn)
    curl -sS -X POST "$base_url/command" -H 'Content-Type: application/json' -d '{"type":"end_turn"}'
    ;;
  play-card)
    hand_index="${2:?hand index required}"
    target_id="${3:-null}"
    curl -sS -X POST "$base_url/command" -H 'Content-Type: application/json' -d "{\"type\":\"play_card\",\"hand_index\":$hand_index,\"target_combat_id\":$target_id}"
    ;;
  use-potion)
    slot_index="${2:?slot index required}"
    target_id="${3:-null}"
    curl -sS -X POST "$base_url/command" -H 'Content-Type: application/json' -d "{\"type\":\"use_potion\",\"slot_index\":$slot_index,\"target_combat_id\":$target_id}"
    ;;
  *)
    echo "usage: $0 state|events [limit]|command <json>|end-turn|play-card <hand_index> [target_id]|use-potion <slot_index> [target_id]" >&2
    exit 2
    ;;
esac
