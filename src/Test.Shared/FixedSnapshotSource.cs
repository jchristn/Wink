namespace Test.Shared
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Notifications;

    /// <summary>
    /// A picture source that always returns the same picture, or none.
    /// </summary>
    public sealed class FixedSnapshotSource : INotificationSnapshotSource
    {
        private readonly byte[]? _Picture;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="picture">Picture, or null for none.</param>
        public FixedSnapshotSource(byte[]? picture)
        {
            _Picture = picture;
        }

        /// <inheritdoc />
        public Task<byte[]?> ReadSnapshotAsync(string eventId, int waitSeconds, CancellationToken token)
        {
            return Task.FromResult(_Picture);
        }
    }
}
