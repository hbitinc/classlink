using System;

namespace ClassLink.Unity.Auth
{
    internal static class OfflineAuthPolicy
    {
        // The allowance is a lead time before license expiry, not a duration after authentication.
        internal static DateTimeOffset OfflineEnd(AuthGrant grant)
        {
            try { return grant.ExpiresAt.AddDays(-grant.OfflineCompletionAllowanceDays); }
            catch (ArgumentOutOfRangeException) { return DateTimeOffset.MinValue; }
        }
        internal static AuthPresentation Evaluate(AuthLocalRecord record, string deviceId, DateTimeOffset now)
        {
            if (record == null || !record.Matches(deviceId) || !record.HasValidGrant)
                return new AuthPresentation(AuthState.Failed, AuthScreen.Help, AuthAction.ConfirmExit);
            var grant = record.Grant;
            if (now >= grant.ExpiresAt)
                return new AuthPresentation(AuthState.Failed, AuthScreen.SubscriptionExpired, AuthAction.ConfirmExit);
            if (now < grant.AuthenticatedAt)
                return new AuthPresentation(AuthState.Failed, AuthScreen.Help, AuthAction.ConfirmExit);
            var end = OfflineEnd(grant);
            if (now >= end)
                return new AuthPresentation(AuthState.Failed, AuthScreen.OfflineExpired, AuthAction.ConfirmExit);
            var remaining = (int)Math.Ceiling((end - now).TotalDays);
            return new AuthPresentation(AuthState.Authenticated, AuthScreen.OfflineNotice, AuthAction.Continue,
                remainingOfflineDays: remaining);
        }
    }
}
