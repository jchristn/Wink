namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;

    /// <summary>
    /// Tenancy, roles, credentials, and protection against gaining more access than intended.
    /// </summary>
    public static class AccessSuite
    {
        private const string _Id = "Access";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Users and keys", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Credentials", "An API key works for as long as its owner does", CredentialsAsync),
                new TestCaseDescriptor(_Id, "DefaultPassword", "The first sign-in is admin@wink with the default password, and Wink asks for a new one", DefaultPasswordAsync),
                new TestCaseDescriptor(_Id, "Passwords", "A new password ends sessions, and the first user stays", PasswordsAsync),
                new TestCaseDescriptor(_Id, "CameraPassword", "A stored camera password is never returned and never sent to a new address", CameraPasswordAsync)
            });
        }

        private static async Task CredentialsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            TestUser user = await AddUserAsync(f, admin, ct).ConfigureAwait(false);
            CredentialCreateResponse created = await f.JsonAsync<CredentialCreateResponse>(HttpMethod.Post, "/api/v1/credentials", admin, new CredentialCreateRequest { UserId = user.Id, Name = "key" }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            string key = "key:" + created.Credential.AccessKey + ":" + created.SecretKey;
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);

            UserAccount account = await f.JsonAsync<UserAccount>(HttpMethod.Get, "/api/v1/users/" + user.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            account.Active = false;
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/users/" + user.Id, admin, account, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", key, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", user.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
        }


        private static async Task PasswordsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            TestUser user = await AddUserAsync(f, admin, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", user.Token, new ChangePasswordRequest { CurrentPassword = "wrong", NewPassword = "another password" }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", user.Token, new ChangePasswordRequest { CurrentPassword = TestUser.Password, NewPassword = "short" }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", user.Token, new ChangePasswordRequest { CurrentPassword = TestUser.Password, NewPassword = "another password" }, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", user.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.SignInAsync(user.Email, "another password", ct).ConfigureAwait(false);
            string text = await f.ExpectAsync(HttpMethod.Get, "/api/v1/users/" + user.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains("PasswordHash") && !text.Contains("\"Password\""), "no password in the answer");
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/users", admin, new UserAccount { Email = user.Email.ToUpperInvariant(), Password = "long enough" }, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
            string ownerId = (await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).PrincipalId;
            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/users/" + ownerId, admin, null, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
        }

        private static async Task DefaultPasswordAsync(CancellationToken ct)
        {
            using (ServerFixture f = await ServerFixture.StartAsync(null, null, ct, true).ConfigureAwait(false))
            {
                string token = await f.SignInAsync("admin@wink", "password", ct).ConfigureAwait(false);
                PrincipalDetails me = await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(me.PasswordIsDefault, "asks for a new password");
                await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", token, new ChangePasswordRequest { CurrentPassword = "password", NewPassword = "my own password" }, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                token = await f.SignInAsync("admin@wink", "my own password", ct).ConfigureAwait(false);
                me = await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!me.PasswordIsDefault, "stops asking");
            }
        }

        private static async Task CameraPasswordAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Secret", Active = false, MainStreamUrl = "rtsp://viewer:p%40ss@10.9.8.7/main" }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            Check.Equal("rtsp://10.9.8.7/main", camera.MainStreamUrl, "URL without credentials");
            Check.Equal("viewer", camera.Username, "user name from the URL");
            Check.True(camera.Password == null, "password is not echoed");
            Camera stored = (await f.Server.Context.Database.Cameras.ReadAsync(camera.Id, ct).ConfigureAwait(false))!;
            Check.Equal("p@ss", f.Server.Context.Protector.Unprotect(Wink.Core.Cameras.CameraStreams.PasswordPurpose, stored.PasswordEncrypted), "password stored");
            string text = await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains("p@ss") && !text.Contains("PasswordEncrypted"), "not returned");
            camera.Name = "Renamed";
            camera = await f.JsonAsync<Camera>(HttpMethod.Put, "/api/v1/cameras/" + camera.Id, admin, camera, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal("Renamed", camera.Name, "name");
            Check.Equal(stored.PasswordEncrypted, (await f.Server.Context.Database.Cameras.ReadAsync(camera.Id, ct).ConfigureAwait(false))!.PasswordEncrypted, "password kept when unchanged");
            camera.SubStreamUrl = "rtsp://10.6.6.6/steal";
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/cameras/" + camera.Id, admin, camera, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            camera.Password = "new";
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/cameras/" + camera.Id, admin, camera, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Bad", MainStreamUrl = "file:///etc/passwd" }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
        }

        private static async Task<TestUser> AddUserAsync(ServerFixture f, string admin, CancellationToken ct)
        {
            string email = "u" + Guid.NewGuid().ToString("N") + "@example.com";
            UserAccount user = await f.JsonAsync<UserAccount>(HttpMethod.Post, "/api/v1/users", admin, new UserAccount { Email = email, Password = TestUser.Password }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            return new TestUser(user.Id, email, await f.SignInAsync(email, TestUser.Password, ct).ConfigureAwait(false));
        }

    }
}
