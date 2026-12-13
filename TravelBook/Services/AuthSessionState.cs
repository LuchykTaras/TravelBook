namespace TravelBook.Services
{
    public sealed class AuthSessionState
    {
        public Guid UserId { get; private set; }

        public Guid SessionId { get; private set; }

        public string Email { get; private set; } =
            string.Empty;

        /*
         * Access token існує тільки в RAM.
         * На диск його не записуємо.
         */
        public string AccessToken { get; private set; } =
            string.Empty;

        public DateTime AccessTokenExpiresAtUtc
        {
            get;
            private set;
        }


        public bool IsAuthenticated =>
            UserId != Guid.Empty
            &&
            !string.IsNullOrWhiteSpace(
                AccessToken);


        // =====================================================
        // SET AUTHENTICATED SESSION
        // =====================================================

        public void SetAuthenticated(
            Guid userId,
            Guid sessionId,
            string email,
            string accessToken,
            DateTime accessTokenExpiresAtUtc)
        {
            UserId =
                userId;

            SessionId =
                sessionId;

            Email =
                email;

            AccessToken =
                accessToken;

            AccessTokenExpiresAtUtc =
                accessTokenExpiresAtUtc;
        }


        // =====================================================
        // CLEAR RAM SESSION
        // =====================================================

        public void Clear()
        {
            UserId =
                Guid.Empty;

            SessionId =
                Guid.Empty;

            Email =
                string.Empty;

            AccessToken =
                string.Empty;

            AccessTokenExpiresAtUtc =
                default;
        }
    }
}