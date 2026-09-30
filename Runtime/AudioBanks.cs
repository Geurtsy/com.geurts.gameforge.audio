// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FMODUnity;

namespace Geurts.GameForge.Audio
{
    /// <summary>One owner's interest in prepared banks. Dispose on the Unity main thread.</summary>
    public sealed class AudioBankLease : IDisposable
    {
        private AudioBanks _owner;
        internal readonly string[] Names;
        internal AudioBankLease(AudioBanks owner, string[] names) { this._owner = owner; Names = names; }
        /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
        public void Dispose() { var previous = _owner; if (previous == null) return; previous.CheckThread(); _owner = null; previous.Release(Names); }
    }

    internal sealed class AudioBanks : IDisposable
    {
        private sealed class Entry { public int Interests; public bool Samples; }
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly int _thread = Environment.CurrentManagedThreadId;
        private bool _disposed;
        internal Action ContentChanged;
        internal int Count => _entries.Count;
        internal void CheckThread() { if (Environment.CurrentManagedThreadId != _thread) throw new InvalidOperationException("Audio bank operations require the Unity main thread."); }

        // Metadata acquisition is deliberately synchronous here, at an explicit preparation boundary.
        internal async Task<AudioBankLease> Acquire(AudioBankGroup group, float timeout, CancellationToken cancellation)
        {
            CheckThread();
            if (_disposed) throw new ObjectDisposedException(nameof(AudioBanks));
            if (!group || group.Validate() != null) throw new ArgumentException("Invalid bank group.", nameof(group));
            var names = (string[])group.Banks.Clone();
            int acquired = 0;
            try
            {
                foreach (string name in names)
                {
                    cancellation.ThrowIfCancellationRequested();
                    bool samples = group.PreloadSamples && !name.EndsWith(".strings", StringComparison.OrdinalIgnoreCase);
                    if (!_entries.TryGetValue(name, out var entry))
                    {
                        RuntimeManager.LoadBank(name, samples);
                        entry = new Entry { Samples = samples };
                        _entries.Add(name, entry);
                    }
                    else if (samples && !entry.Samples)
                    {
                        // Take and immediately return an additional RuntimeManager reference to request samples.
                        RuntimeManager.LoadBank(name, true);
                        RuntimeManager.UnloadBank(name);
                        entry.Samples = true;
                    }
                    entry.Interests++;
                    acquired++;
                }
                double deadline = UnityEngine.Time.realtimeSinceStartupAsDouble + timeout;
                while (!Ready(group))
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (_disposed) throw new ObjectDisposedException(nameof(AudioBanks));
                    if (UnityEngine.Time.realtimeSinceStartupAsDouble >= deadline) throw new TimeoutException("Bank/sample preparation timed out for " + group.Id);
                    await Task.Yield();
                }
                return new AudioBankLease(this, names);
            }
            catch
            {
                for (int i = 0; i < acquired; i++) ReleaseOne(names[i]);
                throw;
            }
        }

        internal bool Ready(AudioBankGroup group)
        {
            CheckThread();
            if (_disposed || !group) return false;
            foreach (string name in group.Banks)
            {
                if (!_entries.TryGetValue(name, out var entry) || entry.Interests == 0 || !RuntimeManager.HasBankLoaded(name)) return false;
                if (!group.PreloadSamples || name.EndsWith(".strings", StringComparison.OrdinalIgnoreCase)) continue;
                string path = "bank:/" + (name.EndsWith(".bank", StringComparison.Ordinal) ? name.Substring(0, name.Length - 5) : name);
                if (RuntimeManager.StudioSystem.getBank(path, out var bank) != FMOD.RESULT.OK) return false;
                if (bank.getSampleLoadingState(out var state) != FMOD.RESULT.OK || state == FMOD.Studio.LOADING_STATE.ERROR) throw new InvalidOperationException("Bank sample preparation failed: " + name);
                if (state != FMOD.Studio.LOADING_STATE.LOADED) return false;
            }
            return true;
        }

        internal AudioBankLease Retain(AudioBankGroup group)
        {
            if (!Ready(group)) return null;
            foreach (string name in group.Banks) _entries[name].Interests++;
            return new AudioBankLease(this, (string[])group.Banks.Clone());
        }
        internal string Describe(AudioBankGroup group)
        {
            CheckThread();
            if (_disposed || !group || group.Validate() != null) return "Group unavailable or invalid.";
            int interests = 0; bool metadata = true;
            foreach (string name in group.Banks)
            {
                if (!_entries.TryGetValue(name, out var entry)) { metadata = false; continue; }
                interests += entry.Interests; metadata &= RuntimeManager.HasBankLoaded(name);
            }
            try { return "Metadata=" + metadata + "; sample readiness=" + (group.PreloadSamples ? Ready(group).ToString() : "not requested") + "; aggregate bank interests=" + interests; }
            catch (Exception error) { return "Metadata=" + metadata + "; samples failed: " + error.Message; }
        }

        internal void Release(string[] names) { CheckThread(); foreach (string name in names) ReleaseOne(name); }
        private void ReleaseOne(string name)
        {
            if (!_entries.TryGetValue(name, out var entry)) return;
            if (--entry.Interests > 0) return;
            _entries.Remove(name);
            ContentChanged?.Invoke();
            RuntimeManager.UnloadBank(name);
        }
        /// <summary>Releases only this owner's resources; repeated disposal is safe.</summary>
        public void Dispose()
        {
            CheckThread();
            _disposed = true;
            ContentChanged?.Invoke(); ContentChanged = null;
            foreach (string name in new List<string>(_entries.Keys))
                try { RuntimeManager.UnloadBank(name); } catch (Exception error) { AudioService.LogFailure("Bank cleanup", error); }
            _entries.Clear();
        }
    }
}
