namespace Wink.Core.Cameras
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Settings;

    /// <summary>
    /// Describes a picture with an AI model.
    /// </summary>
    public interface IImageDescriber
    {
        /// <summary>
        /// Describe a picture.
        /// </summary>
        /// <param name="settings">Provider, model, and prompt.</param>
        /// <param name="jpeg">Picture.</param>
        /// <param name="context">Extra context, such as the camera name and location.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Description.</returns>
        Task<string> DescribeAsync(AnalysisSettings settings, byte[] jpeg, string context, CancellationToken token = default);
    }
}
