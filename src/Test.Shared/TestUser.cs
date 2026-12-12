namespace Test.Shared
{
    /// <summary>
    /// A signed-in user created by a test.
    /// </summary>
    public sealed class TestUser
    {
        /// <summary>
        /// Password of every test user.
        /// </summary>
        public const string Password = "first password";

        /// <summary>
        /// Identifier.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Email address.
        /// </summary>
        public string Email { get; }

        /// <summary>
        /// Session token.
        /// </summary>
        public string Token { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="id">Identifier.</param>
        /// <param name="email">Email address.</param>
        /// <param name="token">Session token.</param>
        public TestUser(string id, string email, string token)
        {
            Id = id;
            Email = email;
            Token = token;
        }
    }
}
