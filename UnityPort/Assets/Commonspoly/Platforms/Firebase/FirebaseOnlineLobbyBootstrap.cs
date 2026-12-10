#if COMMONSPOLY_FIREBASE_UNITY
using UnityEngine;
using Commonspoly.Core.Networking;
using Commonspoly.Presentation;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Scene bootstrap that waits for Firebase dependency resolution before
    /// constructing Auth/Firestore singletons and injecting the online lobby.
    /// Attach this to the same scene as the UIDocument lobby view.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirebaseOnlineLobbyBootstrap : MonoBehaviour
    {
        [SerializeField] private CommonspolyOnlineLobbyView lobbyView;

        private CommonspolyAuthenticatedRoomTransport _transport;
        private bool _destroyed;

        private void Awake()
        {
            if (lobbyView == null)
                lobbyView = FindObjectOfType<CommonspolyOnlineLobbyView>();
        }

        private void Start()
        {
            if (lobbyView == null)
            {
                Debug.LogError("COMMONSPOLY_ONLINE_LOBBY_VIEW_MISSING");
                return;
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
                    lobbyView.Configure(_transport);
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
            if (_transport != null)
            {
                _transport.Dispose();
                _transport = null;
            }
        }
    }
}
#endif
