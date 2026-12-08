#if COMMONSPOLY_FIREBASE_UNITY
using System;
using Firebase;
using Firebase.Extensions;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Runs Firebase's platform dependency check before any FirebaseAuth or
    /// FirebaseFirestore DefaultInstance is accessed by the application.
    /// Enable only after importing Firebase App, Auth and Firestore packages.
    /// </summary>
    public static class FirebaseUnityBootstrap
    {
        public static void CheckDependencies(Action<bool, string> completed)
        {
            if (completed == null)
                throw new ArgumentNullException(nameof(completed));

            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled)
                {
                    completed(false, "FIREBASE_DEPENDENCY_CHECK_CANCELLED");
                    return;
                }

                if (task.IsFaulted)
                {
                    completed(false, "FIREBASE_DEPENDENCY_CHECK_FAILED: " +
                        task.Exception?.GetBaseException().Message);
                    return;
                }

                DependencyStatus status = task.Result;
                if (status != DependencyStatus.Available)
                {
                    completed(false, "FIREBASE_DEPENDENCIES_UNAVAILABLE: " + status);
                    return;
                }

                completed(true, null);
            });
        }
    }
}
#endif
