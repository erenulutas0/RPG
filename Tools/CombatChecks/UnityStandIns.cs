using System;
using System.Text.Json;

namespace UnityEngine
{
    // The three names of UnityEngine that the profile's store and the climb's checkpoints use (ProfileStore, UnsavedProfile,
    // ClimbCheckpoints), so the checks play the real files' reads and writes (docs/75 section 15). Everything else the checks
    // compile is engine free, and stays so: a script that needs more of the engine does not belong here.
    internal static class JsonUtility
    {
        // As ClimbRestoreTests' stand-in: the same public fields, nested classes and arrays. A null text comes back null where
        // JsonUtility writes it empty; the save's readers take both.
        private static readonly JsonSerializerOptions Plain = new JsonSerializerOptions { IncludeFields = true };
        private static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };

        public static string ToJson(object value, bool pretty = false) => JsonSerializer.Serialize(value, value.GetType(), pretty ? Pretty : Plain);

        public static T FromJson<T>(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<T>(json, Plain);
            }
            catch (JsonException exception)
            {
                throw new ArgumentException(exception.Message, nameof(json));
            }
        }
    }

    internal static class Application
    {
        public static string version => "checks";
    }

    internal enum RuntimeInitializeLoadType
    {
        SubsystemRegistration = 4
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType)
        {
        }
    }
}
