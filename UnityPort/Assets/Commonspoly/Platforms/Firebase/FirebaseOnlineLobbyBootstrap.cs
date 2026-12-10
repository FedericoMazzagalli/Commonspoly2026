#if COMMONSPOLY_FIREBASE_UNITY
using System.Collections;
using UnityEngine;
using Commonspoly.Core.Networking;
using Commonspoly.Presentation;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Wires the Firebase room transport, network session, gameplay session and
    /// lobby view. Firebase SDK singletons are created only after dependencies
    /// are available and the gameplay component has completed Start().
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirebaseOnlineLobbyBootstrap : MonoBehaviour
    {
        [SerializeField] private CommonspolyOnlineLobbyView lobbyView;
        [SerializeField] private CommonspolyGameSession gameSession;
        [SerializeField] private CommonspolyNetworkGameBridge networkBridge;

        private CommonspolyAuthenticatedRoomTransport _transport;
        private CommonspolyNetworkSession _networkSession;
        private bool _destroyed;

        private void Awake()
        {
            if (lobbyView == null)
                lobbyView = FindObjectOfType<CommonspolyOnlineLobbyView>();
            if (gameSession == null)
                gameSession = FindObjectOfType<CommonspolyGameSession>();
            if (networkBridge == null && gameSession != null)
                networkBridge = gameSession.GetComponent<CommonspolyNetworkGameBridge>();
        }

        private void Start()
        {
            StartCoroutine(InitializeAfterGameplaySession());
        }

        private IEnumerator InitializeAfterGameplaySession()
        {
            int frames = 0;
            while (!_destroyed && gameSession != null && gameSession.State == null && frames < 120)
            {
                frames++;
                yield return null;
            }

            if (_destroyed) yield break;
            if (lobbyView == null)
            {
                Debug.LogError("COMMONSPOLY_ONLINE_LOBBY_VIEW_MISSING");
                yield break;
            }
            if (gameSession == null || gameSession.State == null)
            {
                Debug.LogError("COMMONSPOLY_GAME_SESSION_NOT_READY");
                yield break;
            }

            FirebaseUnityBootstrap.CheckDependencies((available, error) =>
            {
                if (_destroyed) return;
                if (!available)
                {
                    Debug.LogError(error ?? "FIREBASE_DEPENDENCIES_UNAVAILABLE");
                    return;
                }

                try
                {
                    var auth = new FirebaseUnityAuthProvider();
                    var gateway = new FirebaseFirestoreRoomGateway();
                    _transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway);
                    _networkSession = new CommonspolyNetworkSession(_transport);

                    if (networkBridge == null)
                        networkBridge = gameSession.GetComponent<CommonspolyNetworkGameBridge>();
                    if (networkBridge == null)
                        networkBridge = gameSession.gameObject.AddComponent<CommonspolyNetworkGameBridge>();

                    networkBridge.Initialize(_networkSession, gameSession);
                    lobbyView.Configure(_transport, _networkSession, networkBridge);
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception);
                }
            });
        }

        private void OnDestroy()
        {
            _destroyed = true;
            if (networkBridge != null)
                networkBridge.Shutdown();
            if (_networkSession != null)
            {
                _networkSession.Dispose();
                _networkSession = null;
            }
            if (_transport != null)
            {
                _transport.Dispose();
                _transport = null;
            }
        }
    }
}
#endif
