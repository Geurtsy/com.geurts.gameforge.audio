// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using UnityEngine;

namespace Geurts.GameForge.Audio
{
    public enum AUDIO_PLAYBACK_MODE { ONE_SHOT_2D, ONE_SHOT_3D, LOOP_2D, LOOP_3D }
    public enum AUDIO_COMPLETION_REASON { NATURAL, REQUESTED_STOP, INTERRUPTED, OWNER_RELEASED, SCENE_UNLOADED, SERVICE_STOPPED, NATIVE_FAILURE }
    public enum AUDIO_PARAMETER_VALUE_KIND { NUMBER, LABEL }

    /// <summary>Only managed identity is exposed; reused slots cannot revive an earlier handle.</summary>
    public readonly struct AudioHandle : IEquatable<AudioHandle>
    {
        public readonly long ServiceGeneration;
        public readonly int Slot;
        public readonly uint SlotGeneration;
        public bool IsValid => ServiceGeneration != 0 && SlotGeneration != 0;
        /// <summary>Creates a handle tied to one service and one generation of a voice slot.</summary>
        /// <param name="service">The owning service generation.</param>
        /// <param name="slot">The selected voice slot index.</param>
        /// <param name="generation">The current slot generation.</param>
        internal AudioHandle(long service, int slot, uint generation) { ServiceGeneration = service; Slot = slot; SlotGeneration = generation; }
        /// <summary>Compares service generation, slot and slot generation as one immutable playback identity.</summary>
        /// <param name="other">Caller-supplied AudioHandle input selecting the other for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Equals(AudioHandle other) => ServiceGeneration == other.ServiceGeneration && Slot == other.Slot && SlotGeneration == other.SlotGeneration;
        /// <summary>Compares service generation, slot and slot generation as one immutable playback identity.</summary>
        /// <param name="obj">Caller-supplied object input selecting the obj for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public override bool Equals(object obj) => obj is AudioHandle other && Equals(other);
        /// <summary>Hashes the immutable managed playback identity.</summary>
        /// <returns>The int result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override int GetHashCode() => HashCode.Combine(ServiceGeneration, Slot, SlotGeneration);
    }

    [Serializable]
    public struct AudioParameterValue
    {
        public string Name;
        public AUDIO_PARAMETER_VALUE_KIND Kind;
        public float Value;
        public string Label;
    }

    /// <summary>Request gain is explicit; zero is a real gain. Owner is required for rich playback.</summary>
    public sealed class AudioPlayRequest
    {
        public UnityEngine.Object Owner;
        public Transform Attachment;
        public bool HasPosition;
        public Vector3 Position;
        public float Gain = 1f;
        public float EmitterGain = 1f;
        internal float Envelope = 1f;
        public int OwnerLimit = 4;
        public bool Persistent;
        public AudioParameterValue[] Parameters = Array.Empty<AudioParameterValue>();
        public Action<AudioHandle, AUDIO_COMPLETION_REASON> Completed;
    }

    /// <summary>Shared validation for authoring and runtime callers, independent of native initialization.</summary>
    public static class AudioValidation
    {
        /// <summary>Checks scalar or spatial values for NaN and infinity before they reach native audio.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the supplied value meets the shared predicate; otherwise false.</returns>
        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        /// <summary>Checks scalar or spatial values for NaN and infinity before they reach native audio.</summary>
        /// <param name="value">The Vector3 value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the supplied value meets the shared predicate; otherwise false.</returns>
        public static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        /// <summary>Accepts only finite local gain factors in the designed range from zero to two.</summary>
        /// <param name="value">The float value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool Gain(float value) => Finite(value) && value >= 0 && value <= 2;
        /// <summary>Checks whether the value names one of the six designed mix categories.</summary>
        /// <param name="value">The FORGE_AUDIO_CATEGORY value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool Category(FORGE_AUDIO_CATEGORY value) => (int)value >= 0 && (int)value <= 5;
        /// <summary>Creates a structured expected failure without native side effects.</summary>
        /// <param name="status">Caller-supplied FORGE_AUDIO_STATUS input selecting the status for this operation.</param>
        /// <param name="explanation">Caller-supplied string input selecting the explanation for this operation.</param>
        /// <returns>The ForgeAudioResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeAudioResult Fail(FORGE_AUDIO_STATUS status, string explanation) => new ForgeAudioResult(status, explanation);
    }
}
