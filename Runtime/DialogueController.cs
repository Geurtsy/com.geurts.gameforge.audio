// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    public enum AUDIO_DIALOGUE_POLICY { QUEUE, REJECT_IF_BUSY, INTERRUPT }
    /// <summary>One authored dialogue line linking its speaker, text and optional sound definition for ordered playback.</summary>
    public sealed class DialogueLine
    {
        public string Channel = "Default";
        public string SubtitleKey;
        public AudioSoundDefinition Sound;
        public UnityEngine.Object Owner;
        public Transform Attachment;
        public AUDIO_DIALOGUE_POLICY Policy;
        public Action<string> Started;
        public Action<string, AUDIO_COMPLETION_REASON> Completed;
    }
    /// <summary>Sixteen channels maximum; each has one active line and eight prepared queued lines.</summary>
    public sealed class DialogueController
    {
        /// <summary>Retains a pending or playing dialogue line and its owned preparation, ducking and voice resources.</summary>
        private sealed class Entry { internal DialogueLine Line; internal IDisposable Bank; internal IDisposable Duck; internal AudioHandle Handle; internal bool Finished, Prepared; internal CancellationTokenSource Preparation; }
        /// <summary>Tracks ordered pending entries and the active line for one dialogue channel.</summary>
        private sealed class Channel { internal readonly Queue<Entry> Queue = new Queue<Entry>(8); internal Entry Active; internal int Pending; internal bool PendingInterrupt; }
        private readonly AudioService _service;
        private readonly Dictionary<string, Channel> _channels = new Dictionary<string, Channel>(StringComparer.Ordinal);
        private readonly Channel[] _channelSlots = new Channel[16];
        private CancellationTokenSource _lifetime = new CancellationTokenSource();
        /// <summary>Creates the bounded dialogue controller for an Audio service.</summary>
        /// <param name="service">The service that owns playback and ducking handles.</param>
        internal DialogueController(AudioService service) { this._service = service; }
        /// <summary>Prepares and admits a bounded dialogue line under its explicit queue, reject or interrupt policy.</summary>
        /// <param name="line">Caller-supplied DialogueLine input selecting the line for this operation.</param>
        /// <param name="cancellation">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        public async Task<ForgeAudioResult> Enqueue(DialogueLine line, CancellationToken cancellation = default)
        {
            _service.CheckThread();
            if (line == null || !line.Owner || !line.Sound || line.Sound.Loop || line.Sound.Category != FORGE_AUDIO_CATEGORY.DIALOGUE || string.IsNullOrWhiteSpace(line.Channel) || line.Channel.Length > 64 || !Enum.IsDefined(typeof(AUDIO_DIALOGUE_POLICY), line.Policy)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_CONFIGURATION);
            if (_service.State != FORGE_AUDIO_STATE.READY) return new ForgeAudioResult(FORGE_AUDIO_STATUS.AUDIO_NOT_READY);
            if (line.Sound.Spatial && !line.Attachment) return new ForgeAudioResult(FORGE_AUDIO_STATUS.INVALID_PARAMETER, "A spatial dialogue line needs an attachment.");
            line = new DialogueLine { Channel = line.Channel, SubtitleKey = line.SubtitleKey, Sound = line.Sound, Owner = line.Owner, Attachment = line.Attachment, Policy = line.Policy, Started = line.Started, Completed = line.Completed };
            if (!_channels.TryGetValue(line.Channel, out var channel))
            {
                if (_channels.Count >= 16) return new ForgeAudioResult(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED, "Dialogue has sixteen channels already.");
                channel = new Channel(); _channelSlots[_channels.Count] = channel; _channels.Add(line.Channel, channel);
            }
            if (line.Policy == AUDIO_DIALOGUE_POLICY.REJECT_IF_BUSY && (channel.Active != null || channel.Queue.Count > 0 || channel.Pending > 0)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED, "Dialogue channel is busy.");
            if (channel.Queue.Count + (channel.PendingInterrupt ? 1 : 0) >= 8 || (line.Policy == AUDIO_DIALOGUE_POLICY.INTERRUPT && channel.Pending > 0)) return new ForgeAudioResult(FORGE_AUDIO_STATUS.VOICE_LIMIT_REACHED, "Dialogue queue is full or a replacement is preparing.");
            channel.Pending++;
            if (line.Policy == AUDIO_DIALOGUE_POLICY.INTERRUPT) channel.PendingInterrupt = true;
            IDisposable bank = null;
            var entry = new Entry { Line = line };
            // Reserve queue order before awaiting; a smaller bank must not overtake an earlier line.
            bool queued = line.Policy != AUDIO_DIALOGUE_POLICY.INTERRUPT;
            if (queued) channel.Queue.Enqueue(entry);
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, _lifetime.Token))
            {
                entry.Preparation = linked;
                try
                {
                    bank = await _service.PrepareSoundAsync(line.Sound, linked.Token);
                    linked.Token.ThrowIfCancellationRequested();
                    if (!Alive(line.Owner) || entry.Finished) { bank.Dispose(); entry.Finished = true; return new ForgeAudioResult(FORGE_AUDIO_STATUS.OWNER_RELEASED); }
                    if (line.Policy == AUDIO_DIALOGUE_POLICY.INTERRUPT)
                    {
                        if (channel.Active != null) End(channel.Active, AUDIO_COMPLETION_REASON.INTERRUPTED);
                        channel.Active = null;
                        while (channel.Queue.Count > 0) End(channel.Queue.Dequeue(), AUDIO_COMPLETION_REASON.INTERRUPTED);
                    }
                    entry.Bank = bank; entry.Prepared = true;
                    if (!queued) channel.Queue.Enqueue(entry);
                    return new ForgeAudioResult(FORGE_AUDIO_STATUS.ACCEPTED);
                }
                catch (OperationCanceledException) { entry.Finished = true; bank?.Dispose(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.CANCELLED); }
                catch (Exception error) { entry.Finished = true; bank?.Dispose(); return new ForgeAudioResult(FORGE_AUDIO_STATUS.BANK_LOAD_FAILED, error.Message); }
                finally { entry.Preparation = null; channel.Pending--; if (line.Policy == AUDIO_DIALOGUE_POLICY.INTERRUPT) channel.PendingInterrupt = false; }
            }
        }
        /// <summary>Starts prepared lines in channel order and releases finished or ownerless dialogue entries.</summary>
        internal void Tick()
        {
            foreach (var channel in _channelSlots)
            {
                if (channel == null) continue;
                if (channel.Active != null && !Alive(channel.Active.Line.Owner)) End(channel.Active, AUDIO_COMPLETION_REASON.OWNER_RELEASED);
                if (channel.Active != null && channel.Active.Finished) channel.Active = null;
                while (channel.Queue.Count > 0 && (channel.Queue.Peek().Finished || !Alive(channel.Queue.Peek().Line.Owner))) End(channel.Queue.Dequeue(), AUDIO_COMPLETION_REASON.OWNER_RELEASED);
                if (channel.Active != null || channel.Queue.Count == 0) continue;
                if (!channel.Queue.Peek().Prepared) continue;
                var entry = channel.Queue.Dequeue();
                if (!Alive(entry.Line.Owner)) { End(entry, AUDIO_COMPLETION_REASON.OWNER_RELEASED); continue; }
                var duck = _service.Project ? _service.Project.DialogueDuckSnapshot : null;
                if (duck && !_service.AcquireSnapshot(duck, out entry.Duck).Accepted) { End(entry, AUDIO_COMPLETION_REASON.NATIVE_FAILURE); continue; }
                var result = _service.TryPlay(entry.Line.Sound, new AudioPlayRequest { Owner = entry.Line.Owner, OwnerLimit = 256, Attachment = entry.Line.Attachment, HasPosition = entry.Line.Attachment, Position = entry.Line.Attachment ? entry.Line.Attachment.position : default, Completed = (_, reason) => End(entry, reason) }, out entry.Handle);
                if (!result.Accepted) { End(entry, AUDIO_COMPLETION_REASON.NATIVE_FAILURE); continue; }
                channel.Active = entry;
                try { entry.Line.Started?.Invoke(entry.Line.SubtitleKey); } catch (Exception error) { AudioService.LogFailure("Dialogue started observer", error); }
            }
        }
        /// <summary>Checks whether a dialogue owner still has an active hierarchy or enabled component.</summary>
        /// <param name="owner">The object that owns the dialogue line.</param>
        /// <returns>Whether the object can continue owning the queued or playing line.</returns>
        private static bool Alive(UnityEngine.Object owner) => owner && (!(owner is Behaviour behaviour) || behaviour.isActiveAndEnabled) && (!(owner is GameObject gameObject) || gameObject.activeInHierarchy);
        /// <summary>Completes an entry once and releases only its own preparation, playback and ducking resources.</summary>
        /// <param name="entry">The dialogue entry being completed.</param>
        /// <param name="reason">The reason supplied to the completion observer.</param>
        private void End(Entry entry, AUDIO_COMPLETION_REASON reason)
        {
            if (entry.Finished) return; entry.Finished = true;
            entry.Preparation?.Cancel();
            try { _service.TryStop(entry.Handle, true); } catch (Exception error) { AudioService.LogFailure("Dialogue stop", error); }
            try { entry.Bank?.Dispose(); } catch (Exception error) { AudioService.LogFailure("Dialogue bank release", error); }
            try { entry.Duck?.Dispose(); } catch (Exception error) { AudioService.LogFailure("Dialogue duck release", error); }
            if (!entry.Prepared) return;
            try { entry.Line.Completed?.Invoke(entry.Line.SubtitleKey, reason); } catch (Exception error) { AudioService.LogFailure("Dialogue completion observer", error); }
        }
        /// <summary>Cancels only this owner's active and queued dialogue lines with one completion notification each.</summary>
        /// <param name="owner">Caller-supplied UnityEngine.Object input selecting the owner for this operation.</param>
        public void CancelOwner(UnityEngine.Object owner)
        {
            _service.CheckThread();
            foreach (var channel in _channelSlots)
            {
                if (channel == null) continue;
                if (channel.Active?.Line.Owner == owner) End(channel.Active, AUDIO_COMPLETION_REASON.OWNER_RELEASED);
                int count = channel.Queue.Count;
                for (int i = 0; i < count; i++) { var entry = channel.Queue.Dequeue(); if (entry.Line.Owner == owner) End(entry, AUDIO_COMPLETION_REASON.OWNER_RELEASED); else channel.Queue.Enqueue(entry); }
            }
        }
        /// <summary>Cancels pending preparation and releases all active and queued dialogue from this service.</summary>
        internal void Reset()
        {
            _lifetime.Cancel(); _lifetime.Dispose(); _lifetime = new CancellationTokenSource();
            foreach (var channel in _channelSlots) { if (channel == null) continue; if (channel.Active != null) End(channel.Active, AUDIO_COMPLETION_REASON.SERVICE_STOPPED); while (channel.Queue.Count > 0) End(channel.Queue.Dequeue(), AUDIO_COMPLETION_REASON.SERVICE_STOPPED); }
            _channels.Clear();
            Array.Clear(_channelSlots, 0, _channelSlots.Length);
        }
    }
}
