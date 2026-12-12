namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for users.
    /// </summary>
    public interface IUserAccountMethods : IEntityMethods<UserAccount, UserAccountQuery>
    {
        /// <summary>
        /// Read a user by email address.
        /// </summary>
        /// <param name="email">Email address.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>User or null.</returns>
        Task<UserAccount?> ReadByEmailAsync(string email, CancellationToken token = default);
    }
}
