using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed class BridgeRuntime : IDisposable
{
    private readonly StateSnapshotBuilder _snapshotBuilder = new();
    private readonly CommandDispatcher _commands;
    private readonly EventLog _eventLog;
    private readonly LocalHttpBridgeServer _server;
    private readonly ConcurrentQueue<QueuedCommand> _commandQueue = new();
    private int _lastCombatHistoryCount;
    private bool _runEventsAttached;
    private bool _combatEventsAttached;
    private bool _disposed;

    public BridgeRuntime()
    {
        _eventLog = new EventLog(GetLogDirectory());
        _commands = new CommandDispatcher(_snapshotBuilder, _eventLog);
        _server = new LocalHttpBridgeServer(
            "http://127.0.0.1:17262/",
            _snapshotBuilder,
            _eventLog,
            _commandQueue);
    }

    public void Start()
    {
        _eventLog.Append("bridge_started", new { url = _server.Url });
        _server.Start();
    }

    public void Pump()
    {
        if (_disposed)
        {
            return;
        }

        AttachGameEventsIfAvailable();

        while (_commandQueue.TryDequeue(out QueuedCommand? command))
        {
            CommandResult result = _commands.Execute(command.Command);
            command.Complete(result);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DetachGameEvents();
        _server.Dispose();
        _eventLog.Append("bridge_stopped", new { });
    }

    private void AttachGameEventsIfAvailable()
    {
        if (!_runEventsAttached && RunManager.Instance != null)
        {
            RunManager.Instance.RunStarted += OnRunStarted;
            RunManager.Instance.RoomEntered += OnRoomEntered;
            RunManager.Instance.RoomExited += OnRoomExited;
            RunManager.Instance.ActEntered += OnActEntered;
            _runEventsAttached = true;
            _eventLog.Append("run_events_attached", new { });
        }

        if (!_combatEventsAttached && CombatManager.Instance != null)
        {
            CombatManager.Instance.CombatSetUp += OnCombatSetUp;
            CombatManager.Instance.TurnStarted += OnTurnStarted;
            CombatManager.Instance.TurnEnded += OnTurnEnded;
            CombatManager.Instance.AboutToSwitchToEnemyTurn += OnAboutToSwitchToEnemyTurn;
            CombatManager.Instance.StateTracker.CombatStateChanged += OnCombatStateChanged;
            CombatManager.Instance.History.Changed += OnCombatHistoryChanged;
            _combatEventsAttached = true;
            _eventLog.Append("combat_events_attached", new { });
        }
    }

    private void DetachGameEvents()
    {
        if (_runEventsAttached && RunManager.Instance != null)
        {
            RunManager.Instance.RunStarted -= OnRunStarted;
            RunManager.Instance.RoomEntered -= OnRoomEntered;
            RunManager.Instance.RoomExited -= OnRoomExited;
            RunManager.Instance.ActEntered -= OnActEntered;
            _runEventsAttached = false;
        }

        if (_combatEventsAttached && CombatManager.Instance != null)
        {
            CombatManager.Instance.CombatSetUp -= OnCombatSetUp;
            CombatManager.Instance.TurnStarted -= OnTurnStarted;
            CombatManager.Instance.TurnEnded -= OnTurnEnded;
            CombatManager.Instance.AboutToSwitchToEnemyTurn -= OnAboutToSwitchToEnemyTurn;
            CombatManager.Instance.StateTracker.CombatStateChanged -= OnCombatStateChanged;
            CombatManager.Instance.History.Changed -= OnCombatHistoryChanged;
            _combatEventsAttached = false;
        }
    }

    private void OnRunStarted(RunState state)
    {
        _eventLog.Append("run_started", _snapshotBuilder.Build());
        _eventLog.AppendSnapshot(_snapshotBuilder.Build());
    }

    private void OnRoomEntered()
    {
        _eventLog.Append("room_entered", _snapshotBuilder.Build());
        _eventLog.AppendSnapshot(_snapshotBuilder.Build());
    }

    private void OnRoomExited()
    {
        _eventLog.Append("room_exited", _snapshotBuilder.Build());
    }

    private void OnActEntered()
    {
        _eventLog.Append("act_entered", _snapshotBuilder.Build());
    }

    private void OnCombatSetUp(CombatState state)
    {
        _lastCombatHistoryCount = 0;
        _eventLog.Append("combat_setup", _snapshotBuilder.Build(state));
        _eventLog.AppendSnapshot(_snapshotBuilder.Build(state));
    }

    private void OnTurnStarted(CombatState state)
    {
        _eventLog.Append("turn_started", _snapshotBuilder.Build(state));
    }

    private void OnTurnEnded(CombatState state)
    {
        _eventLog.Append("turn_ended", _snapshotBuilder.Build(state));
    }

    private void OnAboutToSwitchToEnemyTurn(CombatState state)
    {
        _eventLog.Append("about_to_switch_to_enemy_turn", _snapshotBuilder.Build(state));
    }

    private void OnCombatStateChanged(CombatState state)
    {
        Dictionary<string, object?> snapshot = _snapshotBuilder.Build(state);
        _eventLog.Append("combat_state_changed", snapshot);
        _eventLog.AppendSnapshot(snapshot);
    }

    private void OnCombatHistoryChanged()
    {
        if (CombatManager.Instance == null)
        {
            return;
        }

        List<object> entries = CombatManager.Instance.History.Entries
            .Skip(_lastCombatHistoryCount)
            .Select(entry => new
            {
                type = entry.GetType().Name,
                round = entry.RoundNumber,
                side = entry.CurrentSide.ToString(),
                actor = SnapshotPrimitives.CreatureRef(entry.Actor),
                text = entry.HumanReadableString
            })
            .Cast<object>()
            .ToList();

        int currentCount = CombatManager.Instance.History.Entries.Count();
        if (currentCount < _lastCombatHistoryCount)
        {
            _lastCombatHistoryCount = 0;
            _eventLog.Append("combat_history_cleared", new { });
            return;
        }

        _lastCombatHistoryCount = currentCount;
        foreach (object entry in entries)
        {
            _eventLog.Append("combat_history_entry", entry);
        }
    }

    private static string GetLogDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, MainFile.ModId, "logs");
    }
}
