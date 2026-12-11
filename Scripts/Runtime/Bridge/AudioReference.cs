using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RoyTheunissen.AudioSyntax
{
    /// <summary>
    /// Inspector reference to FMOD audio config. Can be used to get a simple parameterless audio config.
    /// </summary>
    #if UNITY_6000_5_OR_NEWER
    [NoAutoStaticsCleanup]
    #endif
    [Serializable]
    public class AudioReference : IAudioConfig
    {
        public enum Modes
        {
            Unity,
            FMOD,
        }
        
#pragma warning disable CS0414 // Field is assigned but its value is never used
#if FMOD_AUDIO_SYNTAX
        [SerializeField] private Modes mode = Modes.FMOD;
#else
        [SerializeField] private Modes mode = Modes.Unity;
#endif
#pragma warning restore CS0414 // Field is assigned but its value is never used

        public Modes Mode => mode;

        [SerializeField] private UnityAudioEventConfigAssetBase unityAudioEventConfig;
        public UnityAudioEventConfigAssetBase UnityAudioEventConfig => unityAudioEventConfig;

        [SerializeField] private string fmodEventGuid;
        
#if FMOD_AUDIO_SYNTAX
        [NonSerialized] private FmodParameterlessAudioConfig cachedFmodAudioConfig;
        [NonSerialized] private string guidFmodAudioConfigIsCachedFor;
        public FmodParameterlessAudioConfig FmodAudioConfig
        {
            get
            {
                if (guidFmodAudioConfigIsCachedFor != fmodEventGuid)
                {
                    guidFmodAudioConfigIsCachedFor = fmodEventGuid;
                    cachedFmodAudioConfig = GetParameterlessEventConfig(fmodEventGuid) as FmodParameterlessAudioConfig;
                    if (!string.IsNullOrEmpty(fmodEventGuid) && cachedFmodAudioConfig == null)
                    {
                        Debug.LogError($"FMOD event was assigned to audio reference but its corresponding config could " +
                                  $"not be found at runtime. Did you forget to compile FMOD code?");
                    }
                }
                return cachedFmodAudioConfig;
            }
        }
#endif // FMOD_AUDIO_SYNTAX

        public bool IsAssigned => Config != null;

        public string Name => IsAssigned ? Config.Name : "";
        public string Path => IsAssigned ? Config.Path : "";

        private IAudioConfig Config
        {
            get
            {
                switch (Mode)
                {
                    case Modes.Unity: 
#if UNITY_AUDIO_SYNTAX
                        return UnityAudioEventConfig;
#else
                        return null;
#endif // !UNITY_AUDIO_SYNTAX
                    
                    case Modes.FMOD: 
#if FMOD_AUDIO_SYNTAX
                        return FmodAudioConfig;
#else
                        return null;
#endif // !FMOD_AUDIO_SYNTAX
                    
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
        }

#if FMOD_AUDIO_SYNTAX
        [NonSerialized] private static bool didCacheParameterlessEvents;
        
        private static readonly Dictionary<string, IAudioConfigParameterless> parameterlessEventsByGuid = new();

        public FmodParameterlessAudioPlayback PlayFMOD(Transform source = null)
        {
            return FmodAudioConfig.Play(source);
        }
        public FmodParameterlessAudioPlayback PlayFMOD(Vector3 position)
        {
            return FmodAudioConfig.Play(position);
        }
#endif // FMOD_AUDIO_SYNTAX
        
#if UNITY_AUDIO_SYNTAX
        public UnityAudioPlayback PlayUnity(Transform source = null, float volumeFactor = 1.0f)
        {
            return UnityAudioEventConfig.PlayGeneric(source, volumeFactor);
        }
        
        public UnityAudioPlayback PlayUnity(Vector3 position, float volumeFactor = 1.0f)
        {
            return UnityAudioEventConfig.PlayGeneric(position, volumeFactor);
        }
#endif // UNITY_AUDIO_SYNTAX
        
        public IAudioPlayback Play(Transform source = null)
        {
            switch (Mode)
            {
                case Modes.Unity:
#if UNITY_AUDIO_SYNTAX
                    return PlayUnity(source);
#else
                    Debug.LogError("Trying to play a Unity Audio Reference while the project is not configured for "+
                                    "Unity native audio. Is the UNITY_AUDIO_SYNTAX scripting define symbol missing?");
                    return null;
#endif
                case Modes.FMOD:
#if FMOD_AUDIO_SYNTAX
                    return PlayFMOD(source);
#else
                    Debug.LogError("Trying to play an FMOD Audio Reference while the project is not configured for "+
                                    "FMOD. Is the FMOD_AUDIO_SYNTAX scripting define symbol missing?");
                    return null;
#endif
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public IAudioPlayback Play(Vector3 position)
        {
            switch (Mode)
            {
                case Modes.Unity:
#if UNITY_AUDIO_SYNTAX
                    return PlayUnity(position);
#else
                    Debug.LogError("Trying to play a Unity Audio Reference while the project is not configured for "+
                                   "Unity native audio. Is the UNITY_AUDIO_SYNTAX scripting define symbol missing?");
                    return null;
#endif
                case Modes.FMOD:
#if FMOD_AUDIO_SYNTAX
                    return PlayFMOD(position);
#else
                    Debug.LogError("Trying to play an FMOD Audio Reference while the project is not configured for "+
                                    "FMOD. Is the FMOD_AUDIO_SYNTAX scripting define symbol missing?");
                    return null;
#endif
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void Initialize()
        {
#if FMOD_AUDIO_SYNTAX
            parameterlessEventsByGuid.Clear();
            didCacheParameterlessEvents = false;
#endif // FMOD_AUDIO_SYNTAX
        }
#endif // UNITY_EDITOR
        
        
#if FMOD_AUDIO_SYNTAX
        public static IAudioConfigParameterless GetParameterlessEventConfig(string guid)
        {
            CacheParameterlessEventConfigs();
            
            return parameterlessEventsByGuid.GetValueOrDefault(guid);
        }
        
        private static void CacheParameterlessEventConfigs()
        {
            if (didCacheParameterlessEvents)
                return;

            didCacheParameterlessEvents = true;
            
            parameterlessEventsByGuid.Clear();
            
            const string containerClassName = "AudioParameterlessEvents";
            IEnumerable<Type> containerTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(assembly => assembly.GetTypes()).Where(t => t.Name == containerClassName);

            foreach (Type containerType in containerTypes)
            {
                // Get the dictionary of parameter events by GUID.
                FieldInfo eventsByGuidDictionaryField = containerType.GetField(
                    "EventsByGuid", BindingFlags.Public | BindingFlags.Static);
                Dictionary<string, IAudioConfigParameterless> eventsByGuidDictionary = 
                    (Dictionary<string, IAudioConfigParameterless>)eventsByGuidDictionaryField.GetValue(null);
                
                // Compile them all into one big dictionary.
                foreach (KeyValuePair<string,IAudioConfigParameterless> kvp in eventsByGuidDictionary)
                {
                    parameterlessEventsByGuid.Add(kvp.Key, kvp.Value);
                }
            }
        }
#endif // FMOD_AUDIO_SYNTAX
        
        public bool IsPlaybackOfThisType(IAudioPlayback audioPlayback)
        {
            switch (Mode)
            {
                case Modes.Unity:
#if UNITY_AUDIO_SYNTAX
                    if (audioPlayback is UnityAudioPlayback unityAudioPlayback)
                        return unityAudioPlayback.BaseEventConfig == UnityAudioEventConfig;
#endif // UNITY_AUDIO_SYNTAX
                    
                    return false;
                
                case Modes.FMOD:
#if FMOD_AUDIO_SYNTAX
                    if (audioPlayback is FmodAudioPlayback fmodAudioPlayback)
                        return string.Equals(fmodAudioPlayback.Path, fmodEventGuid, StringComparison.OrdinalIgnoreCase);
#endif // FMOD_AUDIO_SYNTAX
                    
                    return false;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public override string ToString()
        {
            IAudioConfig config = Config;
            return config == null ? "" : config.ToString();
        }
    }
}
