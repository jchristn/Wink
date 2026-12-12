namespace Test.Shared
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Models;
    using Wink.Core.Settings;

    /// <summary>
    /// Describes every picture with the same sentence, so tests need no model.
    /// </summary>
    public sealed class StubDescriber : IImageDescriber
    {
        /// <summary>
        /// The sentence.
        /// </summary>
        public const string Sentence = "A person walks to the door.";

        /// <inheritdoc />
        public Task<string> DescribeAsync(AiConnection connection, AnalysisSettings settings, byte[] jpeg, string context, CancellationToken token = default)
        {
            return Task.FromResult(Sentence);
        }
    }
}
