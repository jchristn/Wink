namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Signs in to a camera over ONVIF and fills in its make, model, and streams. Changes only the camera object, and only
    /// after the camera has answered. The caller stores it and starts it.
    /// </summary>
    public class CameraSetup
    {
        #region Private-Members

        private const int _MaxName = 128;
        private const int _IdealSubWidth = 640;
        private const int _MinSubWidth = 320;
        private const int _MaxSubWidth = 1280;
        private const int _PortAnswerTimeoutMs = 3000;

        private readonly SecretProtector _Protector;
        private readonly Func<WinkSettings> _Settings;
        private readonly DiscoveryOptions _Options;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="protector">Encrypts and decrypts camera passwords.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="options">Ports to try, or null for the usual ones.</param>
        public CameraSetup(SecretProtector protector, Func<WinkSettings> settings, DiscoveryOptions? options = null)
        {
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Options = options ?? new DiscoveryOptions();
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Sign in with new or stored credentials, read the camera, and keep the credentials. When discovery saw the camera at a
        /// new address, the sign-in goes there and the camera moves, but only with a password that the caller gives.
        /// </summary>
        /// <param name="camera">Camera to fill in. Not changed when this throws.</param>
        /// <param name="request">Name and credentials. Null values keep what is stored, and an empty user name or password clears it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The same camera, ready to be stored and started.</returns>
        /// <exception cref="ArgumentException">Thrown when the camera has no address, or a value is missing or too long.</exception>
        /// <exception cref="WinkException">Thrown when the camera does not answer, refuses the sign-in, or offers no video.</exception>
        public async Task<Camera> SignInAsync(Camera camera, CameraSignInRequest request, CancellationToken token = default)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (request == null) throw new ArgumentNullException(nameof(request));
            string? name = String.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
            string? username = request.Username == null ? camera.Username : (String.IsNullOrWhiteSpace(request.Username) ? null : request.Username.Trim());
            if (name != null && name.Length > _MaxName) throw new ArgumentException("The name can have at most " + _MaxName + " characters.");
            if (username != null && username.Length > _MaxName) throw new ArgumentException("The user name can have at most " + _MaxName + " characters.");
            if (username == null && !String.IsNullOrEmpty(request.Password)) throw new ArgumentException("Enter the user name of the camera.");

            string host = Host(camera) ?? throw new ArgumentException("Enter the address of the camera first.");
            if (camera.DetectedHostname != null && !String.Equals(camera.DetectedHostname, host, StringComparison.OrdinalIgnoreCase))
            {
                // Another device could claim to be this camera, so a stored password never goes to a new address by itself.
                if (request.Password == null && camera.HasPassword)
                    throw new WinkException("This camera is now at " + camera.DetectedHostname + ". Enter its password again to connect there.");
                host = camera.DetectedHostname;
            }

            string? password = request.Password ?? _Protector.Unprotect(CameraStreams.PasswordPurpose, camera.PasswordEncrypted);
            await ReadAsync(camera, host, username, password, _Settings().Media.ProbeTimeoutMs, token).ConfigureAwait(false);

            camera.Username = username;
            if (request.Password != null) camera.PasswordEncrypted = request.Password.Length < 1 ? null : _Protector.Protect(CameraStreams.PasswordPurpose, request.Password);
            if (name != null) camera.Name = name;
            camera.IsNew = false;
            return camera;
        }

        /// <summary>
        /// Read a camera over ONVIF and fill in its address, make, model, and streams. Does not store the credentials.
        /// </summary>
        /// <param name="camera">Camera to fill in. Not changed when this throws.</param>
        /// <param name="host">Address to ask. The camera gets this address.</param>
        /// <param name="username">User name, or null to try without a sign-in.</param>
        /// <param name="password">Password, or null.</param>
        /// <param name="timeoutMs">Milliseconds to wait for each answer.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="WinkException">Thrown when the camera does not answer, refuses the sign-in, or offers no video.</exception>
        public async Task ReadAsync(Camera camera, string host, string? username, string? password, int timeoutMs, CancellationToken token = default)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (String.IsNullOrWhiteSpace(host)) throw new ArgumentNullException(nameof(host));

            IPAddress? address = NetworkRange.ParseAddress(host);
            int port = camera.OnvifPort;
            if (address != null)
            {
                int? found = await OnvifClient.FindPortAsync(address, new int[] { port }.Concat(_Options.OnvifPorts), _Options.ConnectTimeoutMs * 2, Math.Min(timeoutMs, _PortAnswerTimeoutMs), token).ConfigureAwait(false);
                if (found == null)
                {
                    throw new WinkException("Wink could not reach ONVIF on the camera at " + host + ". Check that the camera is on and that ONVIF is enabled in its own settings, then try again. "
                        + "If the camera has no ONVIF, edit it and enter its stream address, such as rtsp://" + host + ":554/stream1.");
                }

                port = found.Value;
            }

            OnvifProbeResult result = await new OnvifClient(host, port, username, password, timeoutMs).ProbeAsync(token).ConfigureAwait(false);
            CameraStreamProfile main = MainStream(result.Profiles)
                ?? throw new WinkException("The camera at " + host + " accepted the sign-in but offers no video stream over ONVIF. Edit the camera and enter its stream address, such as rtsp://" + host + ":554/stream1.");

            bool automaticName = camera.IsNew && camera.Name.StartsWith(DefaultName(host), StringComparison.Ordinal);
            camera.Hostname = host;
            camera.DetectedHostname = null;
            camera.OnvifPort = port;
            camera.Manufacturer = Limit(result.Manufacturer) ?? camera.Manufacturer;
            camera.Model = Limit(result.Model) ?? camera.Model;
            camera.FirmwareVersion = Limit(result.FirmwareVersion) ?? camera.FirmwareVersion;
            camera.SerialNumber = Limit(result.SerialNumber) ?? camera.SerialNumber;
            camera.MainStreamUrl = main.Url;
            camera.SubStreamUrl = SubStream(result.Profiles, main)?.Url;
            camera.Status = CameraStatusEnum.Unknown;
            camera.StatusMessage = null;
            if (automaticName) camera.Name = NameFor(camera.Manufacturer, camera.Model, host);
        }

        /// <summary>
        /// Name for a camera that nobody has named.
        /// </summary>
        /// <param name="manufacturer">Manufacturer, or null.</param>
        /// <param name="model">Model, or null.</param>
        /// <param name="host">Address.</param>
        /// <returns>Manufacturer and model, or "Camera" and the address when the model is not known.</returns>
        public static string NameFor(string? manufacturer, string? model, string host)
        {
            if (String.IsNullOrWhiteSpace(model)) return String.IsNullOrWhiteSpace(manufacturer) ? DefaultName(host) : manufacturer.Trim() + " " + host;
            if (String.IsNullOrWhiteSpace(manufacturer) || model.StartsWith(manufacturer, StringComparison.OrdinalIgnoreCase)) return Limit(model)!;
            return Limit(manufacturer.Trim() + " " + model.Trim())!;
        }

        /// <summary>
        /// Stream for recording: the one with the largest picture that is real video.
        /// </summary>
        /// <param name="profiles">Profiles of the camera.</param>
        /// <returns>Profile, or null when no profile has a usable stream.</returns>
        public static CameraStreamProfile? MainStream(List<CameraStreamProfile> profiles)
        {
            return Usable(profiles).OrderBy(p => IsJpeg(p) ? 1 : 0).ThenByDescending(Pixels).FirstOrDefault();
        }

        /// <summary>
        /// Stream for live view and motion detection: smaller than the main one, close to 640 pixels wide.
        /// </summary>
        /// <param name="profiles">Profiles of the camera.</param>
        /// <param name="main">Main stream.</param>
        /// <returns>Profile, or null when there is no smaller stream of a usable size.</returns>
        public static CameraStreamProfile? SubStream(List<CameraStreamProfile> profiles, CameraStreamProfile main)
        {
            if (main == null) throw new ArgumentNullException(nameof(main));
            List<CameraStreamProfile> smaller = Usable(profiles)
                .Where(p => Pixels(p) < Pixels(main) && p.Width >= _MinSubWidth && !IsJpeg(p) && !String.Equals(p.Url, main.Url, StringComparison.Ordinal))
                .OrderBy(Pixels).ToList();
            return smaller.FirstOrDefault(p => p.Width >= _IdealSubWidth && p.Width <= _MaxSubWidth)
                ?? smaller.LastOrDefault(p => p.Width < _IdealSubWidth)
                ?? smaller.FirstOrDefault();
        }

        #endregion

        #region Private-Methods

        private static string? Host(Camera camera)
        {
            if (!String.IsNullOrWhiteSpace(camera.Hostname)) return camera.Hostname;
            string? url = camera.MainStreamUrl ?? camera.SubStreamUrl;
            return url == null ? null : StreamUrl.Parse(url).Host;
        }

        private static List<CameraStreamProfile> Usable(List<CameraStreamProfile> profiles)
        {
            if (profiles == null) throw new ArgumentNullException(nameof(profiles));
            return profiles.Where(p => p.Url != null && p.Url.Length <= 1024 && (p.Url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase)
                || p.Url.StartsWith("rtsps://", StringComparison.OrdinalIgnoreCase) || p.Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || p.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))).ToList();
        }

        private static bool IsJpeg(CameraStreamProfile profile)
        {
            return String.Equals(profile.Codec, "JPEG", StringComparison.OrdinalIgnoreCase);
        }

        private static long Pixels(CameraStreamProfile profile)
        {
            return (long)profile.Width * profile.Height;
        }

        private static string DefaultName(string host)
        {
            return "Camera " + host;
        }

        private static string? Limit(string? value)
        {
            string? text = String.IsNullOrWhiteSpace(value) ? null : value.Trim();
            return text != null && text.Length > _MaxName ? text.Substring(0, _MaxName).Trim() : text;
        }

        #endregion
    }
}
