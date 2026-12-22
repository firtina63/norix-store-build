using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Norixium.Core.Console;

public sealed class NorixiumCVar<T>
{
    private T _value;
    public string Name { get; }
    public string Description { get; }
    public T DefaultValue { get; }
    public Func<T, T>? Clamper { get; }
    public event Action<T>? Changed;

    public T Value
    {
        get => _value;
        set
        {
            T next = Clamper is not null ? Clamper(value) : value;
            if (!EqualityComparer<T>.Default.Equals(_value, next))
            {
                _value = next;
                Changed?.Invoke(_value);
            }
        }
    }

    public NorixiumCVar(string name, T defaultValue, string description = "", Func<T, T>? clamper = null)
    {
        Name = name;
        Description = description;
        Clamper = clamper;
        DefaultValue = clamper is not null ? clamper(defaultValue) : defaultValue;
        _value = DefaultValue;
    }

    public void Reset() => Value = DefaultValue;
}

/// <summary>
/// Source/Unreal-grade Console Variable (CVar) &amp; Command Execution Engine with config persistence and autocomplete.
/// </summary>
public sealed class NorixiumConsole
{
    private interface ICVarAdapter
    {
        string Name { get; }
        string Description { get; }
        string GetString();
        bool TrySetString(string raw, out string message);
        void Reset();
    }

    private sealed class CVarAdapter<T>(NorixiumCVar<T> cvar, Func<string, (bool Ok, T Val)> parser) : ICVarAdapter
    {
        public string Name => cvar.Name;
        public string Description => cvar.Description;
        public string GetString() => Convert.ToString(cvar.Value, CultureInfo.InvariantCulture) ?? string.Empty;
        public void Reset() => cvar.Reset();
        public bool TrySetString(string raw, out string message)
        {
            var (ok, val) = parser(raw);
            if (!ok) { message = $"Invalid value '{raw}' for CVar '{Name}'."; return false; }
            cvar.Value = val;
            message = $"{Name} = {GetString()}";
            return true;
        }
    }

    private readonly ConcurrentDictionary<string, ICVarAdapter> _cvars = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string Help, Func<string[], string> Handler)> _commands = new(StringComparer.OrdinalIgnoreCase);

    public NorixiumConsole()
    {
        RegisterCommand("help", "Lists registered CVars and commands.", _ =>
        {
            var sb = new StringBuilder();
            sb.AppendLine("--- COMMANDS ---");
            foreach (var c in _commands.OrderBy(k => k.Key)) sb.AppendLine($"  {c.Key,-20} : {c.Value.Help}");
            sb.AppendLine("--- CVARS ---");
            foreach (var v in _cvars.OrderBy(k => k.Key)) sb.AppendLine($"  {v.Key,-20} = {v.Value.GetString(),-12} ({v.Value.Description})");
            return sb.ToString();
        });
    }

    public NorixiumCVar<int> RegisterInt(string name, int def, int min, int max, string desc = "")
    {
        var cv = new NorixiumCVar<int>(name, def, desc, v => Math.Clamp(v, min, max));
        _cvars[name] = new CVarAdapter<int>(cv, s => (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r), r));
        return cv;
    }

    public NorixiumCVar<float> RegisterFloat(string name, float def, float min, float max, string desc = "")
    {
        var cv = new NorixiumCVar<float>(name, def, desc, v => Math.Clamp(v, min, max));
        _cvars[name] = new CVarAdapter<float>(cv, s => (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float r), r));
        return cv;
    }

    public NorixiumCVar<bool> RegisterBool(string name, bool def, string desc = "")
    {
        var cv = new NorixiumCVar<bool>(name, def, desc);
        _cvars[name] = new CVarAdapter<bool>(cv, s =>
        {
            if (s is "1" or "true" or "on" or "yes") return (true, true);
            if (s is "0" or "false" or "off" or "no") return (true, false);
            return (bool.TryParse(s, out bool r), r);
        });
        return cv;
    }

    public NorixiumCVar<string> RegisterString(string name, string def, string desc = "")
    {
        var cv = new NorixiumCVar<string>(name, def, desc);
        _cvars[name] = new CVarAdapter<string>(cv, s => (true, s));
        return cv;
    }

    public void RegisterCommand(string name, string help, Func<string[], string> handler)
        => _commands[name] = (help, handler);

    public string Execute(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return string.Empty;
        var tokens = Tokenize(commandLine);
        if (tokens.Count == 0) return string.Empty;

        string head = tokens[0];
        string[] args = tokens.Count > 1 ? tokens.Skip(1).ToArray() : Array.Empty<string>();

        if (_commands.TryGetValue(head, out var cmd))
            return cmd.Handler(args);

        if (_cvars.TryGetValue(head, out var cvar))
        {
            if (args.Length == 0) return $"{cvar.Name} = {cvar.GetString()}";
            cvar.TrySetString(args[0], out string msg);
            return msg;
        }
        return $"Unknown command or CVar: '{head}'.";
    }

    public IReadOnlyList<string> AutoComplete(string prefix)
    {
        return _commands.Keys.Concat(_cvars.Keys)
            .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string SaveConfigText()
    {
        var sb = new StringBuilder();
        foreach (var kv in _cvars.OrderBy(k => k.Key))
            sb.AppendLine($"{kv.Key} \"{kv.Value.GetString()}\"");
        return sb.ToString();
    }

    public int LoadConfigText(string text)
    {
        int applied = 0;
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//")) continue;
            Execute(line);
            applied++;
        }
        return applied;
    }

    private static List<string> Tokenize(string line)
    {
        var list = new List<string>();
        var cur = new StringBuilder();
        bool inQuotes = false;
        foreach (char c in line)
        {
            if (c == '"') { inQuotes = !inQuotes; continue; }
            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (cur.Length > 0) { list.Add(cur.ToString()); cur.Clear(); }
            }
            else cur.Append(c);
        }
        if (cur.Length > 0) list.Add(cur.ToString());
        return list;
    }
}
