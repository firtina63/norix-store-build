using System;
using System.Collections.Generic;
using System.Linq;

namespace Norix.Engine.Core
{
    public sealed class NorixAppHost
    {
        public string AppId { get; }
        public string Name { get; }
        public string Version { get; }
        public NorixKernel Kernel => NorixKernel.Current;

        private NorixAppHost(string appId, string name, string version) { AppId = appId; Name = name; Version = version; }

        public static NorixAppHost Define(string appId, string name, string version = "1.0.0", params string[] permissions)
        {
            var perms = (permissions == null || permissions.Length == 0)
                ? new[] { "vault.read", "vault.write", "ui.theme", "ui.audio", "ui.backdrop" }
                : permissions;
            NorixKernel.Current.RegisterModule(appId, name, version, "norix-app", perms);
            return new NorixAppHost(appId, name, version);
        }

        public void SaveSlot<T>(string slotName, T data)
        {
            Kernel.Security.Assert(AppId, "vault.write");
            Kernel.Vault.Set("saves", $"{AppId}__slot__{slotName}", data);
            Kernel.Log(AppId, $"Kayıt yuvası yazıldı: {slotName}");
        }

        public T LoadSlot<T>(string slotName, T fallback = default)
        {
            Kernel.Security.Assert(AppId, "vault.read");
            return Kernel.Vault.Get("saves", $"{AppId}__slot__{slotName}", fallback);
        }

        public List<string> ListSlots()
        {
            Kernel.Security.Assert(AppId, "vault.read");
            var prefix = $"{AppId}__slot__";
            return Kernel.Vault.ListKeys("saves")
                .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(k => k[prefix.Length..]).ToList();
        }
    }
}
