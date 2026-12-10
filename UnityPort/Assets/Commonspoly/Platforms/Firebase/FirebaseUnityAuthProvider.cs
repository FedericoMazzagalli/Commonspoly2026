#if COMMONSPOLY_FIREBASE_UNITY
using System;
using Firebase.Auth;
using Firebase.Extensions;
using Commonspoly.Core.Networking;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Firebase Auth adapter for the existing provider-neutral transport.
    /// SignIn() reuses an already authenticated Firebase user. The explicit
    /// email/password method is available to a login UI; passwords are never
    /// stored in this adapter or in NetworkAuthIdentity.
    /// </summary>
    public sealed class FirebaseUnityAuthProvider : ICommonspolyCredentialAuthProvider
    {
        private readonly FirebaseAuth _auth;

        public FirebaseUnityAuthProvider(FirebaseAuth auth = null)
        {
            _auth = auth ?? FirebaseAuth.DefaultInstance;
        }

        public void SignIn(Action<NetworkAuthIdentity, string> completed)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));

            FirebaseUser user = _auth.CurrentUser;
            if (user == null)
            {
                completed(null, "FIREBASE_USER_NOT_SIGNED_IN");
                return;
            }

            CompleteIdentity(user, completed);
        }

        public void SignInWithCredentials(
            string email,
            string password,
            Action<NetworkAuthIdentity, string> completed)
        {
            SignInWithEmailPassword(email, password, completed);
        }

        public void SignInWithEmailPassword(
            string email,
            string password,
            Action<NetworkAuthIdentity, string> completed)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            {
                completed(null, "EMAIL_AND_PASSWORD_REQUIRED");
                return;
            }

            _auth.SignInWithEmailAndPasswordAsync(email.Trim(), password)
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsCanceled)
                    {
                        completed(null, "FIREBASE_SIGN_IN_CANCELLED");
                        return;
                    }

                    if (task.IsFaulted)
                    {
                        completed(null, "FIREBASE_SIGN_IN_FAILED: " +
                            task.Exception?.GetBaseException().Message);
                        return;
                    }

                    FirebaseUser user = _auth.CurrentUser;
                    if (user == null)
                    {
                        completed(null, "FIREBASE_USER_NOT_AVAILABLE_AFTER_SIGN_IN");
                        return;
                    }

                    CompleteIdentity(user, completed);
                });
        }

        private void CompleteIdentity(
            FirebaseUser user,
            Action<NetworkAuthIdentity, string> completed)
        {
            user.ReloadAsync().ContinueWithOnMainThread(reloadTask =>
            {
                if (reloadTask.IsCanceled)
                {
                    completed(null, "FIREBASE_USER_REFRESH_CANCELLED");
                    return;
                }

                if (reloadTask.IsFaulted)
                {
                    completed(null, "FIREBASE_USER_REFRESH_FAILED: " +
                        reloadTask.Exception?.GetBaseException().Message);
                    return;
                }

                FirebaseUser refreshedUser = _auth.CurrentUser ?? user;
                refreshedUser.TokenAsync(true).ContinueWithOnMainThread(tokenTask =>
                {
                    if (tokenTask.IsCanceled)
                    {
                        completed(null, "FIREBASE_ID_TOKEN_REFRESH_CANCELLED");
                        return;
                    }

                    if (tokenTask.IsFaulted)
                    {
                        completed(null, "FIREBASE_ID_TOKEN_REFRESH_FAILED: " +
                            tokenTask.Exception?.GetBaseException().Message);
                        return;
                    }

                    string token = tokenTask.Result;
                    if (string.IsNullOrWhiteSpace(token))
                    {
                        completed(null, "FIREBASE_ID_TOKEN_MISSING");
                        return;
                    }

                    completed(new NetworkAuthIdentity
                    {
                        Uid = refreshedUser.UserId,
                        Email = refreshedUser.Email ?? string.Empty,
                        EmailVerified = refreshedUser.IsEmailVerified,
                        IdToken = token,
                        TokenExpiresAtUnixMilliseconds = 0
                    }, null);
                });
            });
        }

        public void SignOut()
        {
            _auth.SignOut();
        }
    }
}
#endif
