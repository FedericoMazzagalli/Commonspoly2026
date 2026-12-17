using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Scripting;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Loads the WebGL IDBFS backing store before any scene reads Application.persistentDataPath.
    /// Other platforms complete synchronously because their persistent file APIs are synchronous.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyPersistentStorageBootstrap : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void CommonspolyInitializePersistentFs(string callbackObjectName);
#endif

        private static readonly List<Action<string>> PendingCallbacks = new List<Action<string>>();
        private static bool _initialized;
        private static bool _initializing;

        public static void EnsureInitialized(MonoBehaviour owner, Action<string> callback)
        {
            if (owner == null)
            {
                callback?.Invoke("PERSISTENT_STORAGE_OWNER_MISSING");
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (_initialized)
            {
                callback?.Invoke(string.Empty);
                return;
            }

            if (callback != null)
                PendingCallbacks.Add(callback);
            if (_initializing)
                return;

            _initializing = true;
            var bridge = owner.GetComponent<CommonspolyPersistentStorageBootstrap>();
            if (bridge == null)
                bridge = owner.gameObject.AddComponent<CommonspolyPersistentStorageBootstrap>();

            try
            {
                CommonspolyInitializePersistentFs(bridge.gameObject.name);
            }
            catch (Exception exception)
            {
                bridge.CompleteInitialization(
                    "IDBFS_INIT_START_FAILED:" + exception.GetType().Name);
            }
#else
            callback?.Invoke(string.Empty);
#endif
        }

        /// <summary>Called by the WebGL .jslib after IndexedDB has populated the virtual filesystem.</summary>
        [Preserve]
        public void OnWebGlStorageInitComplete(string result)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            CompleteInitialization(result);
#endif
        }

        private void CompleteInitialization(string result)
        {
            _initializing = false;
            _initialized = string.IsNullOrEmpty(result);

            Action<string>[] callbacks = PendingCallbacks.ToArray();
            PendingCallbacks.Clear();
            for (int i = 0; i < callbacks.Length; i++)
            {
                try
                {
                    callbacks[i]?.Invoke(result ?? string.Empty);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }
    }
}
