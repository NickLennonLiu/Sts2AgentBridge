using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed class EventLog
{
    private readonly object _lock = new();
    private readonly List<object> _recent = new();
    private readonly string _eventsPath;
    private readonly string _snapshotsPath;

    public EventLog(string directory)
    {
        Directory.CreateDirectory(directory);
        _eventsPath = Path.Combine(directory, "bridge-events.jsonl");
        _snapshotsPath = Path.Combine(directory, "snapshots.jsonl");
    }

    public void Append(string type, object? payload)
    {
        object record = new
        {
            time = DateTimeOffset.UtcNow,
            type,
            payload
        };

        string json = JsonSerializer.Serialize(record, JsonOptions.Compact);
        lock (_lock)
        {
            File.AppendAllText(_eventsPath, json + Environment.NewLine);
            _recent.Add(record);
            if (_recent.Count > 1000)
            {
                _recent.RemoveRange(0, _recent.Count - 1000);
            }
        }
    }

    public void AppendSnapshot(object snapshot)
    {
        string json = JsonSerializer.Serialize(new
        {
            time = DateTimeOffset.UtcNow,
            snapshot
        }, JsonOptions.Compact);

        lock (_lock)
        {
            File.AppendAllText(_snapshotsPath, json + Environment.NewLine);
        }
    }

    public IReadOnlyList<object> Recent(int limit)
    {
        lock (_lock)
        {
            return _recent.TakeLast(Math.Clamp(limit, 1, 1000)).ToList();
        }
    }
}
