using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Norix.Engine.Core
{
    public sealed class NorixSecurity
    {
        public static readonly string[] KnownPermissions =
        {
            "vault.read", "vault.write", "ui.theme", "ui.audio", "ui.backdrop",
            "ipc.emit", "pkg.read", "pkg.install", "pkg.uninstall",
            "usb.master.read", "usb.master.write", "net.lan.sync", "system.launch"
        };

        private readonly ConcurrentDictionary<string, HashSet<string>> _grants = new();

        public IReadOnlyList<string> Grant(string appId, IEnumerable<string> permissions)
        {
            var set = _grants.GetOrAdd(appId, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            lock (set)
            {
                foreach (var p in permissions ?? Array.Empty<string>())
                    if (KnownPermissions.Contains(p, StringComparer.OrdinalIgnoreCase)) set.Add(p);
                return set.ToList();
            }
        }

        public bool Has(string appId, string permission)
        {
            if (string.Equals(appId, "norix.kernel", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(appId, "norix.store", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!_grants.TryGetValue(appId, out var set)) return false;
            lock (set) { return set.Contains(permission); }
        }

        public void Assert(string appId, string permission)
        {
            if (!Has(appId, permission))
                throw new UnauthorizedAccessException($"[NorixSecurity] '{appId}' uygulaması '{permission}' iznine sahip değil.");
        }

        public IReadOnlyList<string> ListPermissions(string appId)
        {
            if (!_grants.TryGetValue(appId, out var set)) return Array.Empty<string>();
            lock (set) { return set.ToList(); }
        }
    }
}
