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
            return new TestSuiteDescriptor(_Id, "Users and permissions", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "CameraScope", "A viewer of one camera sees only that camera and cannot change it", CameraScopeAsync),
                new TestCaseDescriptor(_Id, "Escalation", "A security administrator cannot make itself or others more powerful", EscalationAsync),
                new TestCaseDescriptor(_Id, "Credentials", "A credential does only what its role and its owner both allow", CredentialsAsync),
                new TestCaseDescriptor(_Id, "Tenants", "One tenant cannot see or use another", TenantsAsync),
                new TestCaseDescriptor(_Id, "Passwords", "Changing a password ends sessions, and the protected administrator stays", PasswordsAsync),
                new TestCaseDescriptor(_Id, "CameraPassword", "A stored camera password is never returned and never sent to a new address", CameraPasswordAsync)
            });
        }

        private static async Task CameraScopeAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            Camera first = await AddCameraAsync(f, admin, "Front", ct).ConfigureAwait(false);
            Camera second = await AddCameraAsync(f, admin, "Back", ct).ConfigureAwait(false);
            TestUser user = await AddUserAsync(f, admin, null, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", user.Token, null, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/assignments", admin, new RoleAssignment { PrincipalId = user.Id, RoleId = BuiltInRoles.IdFor(BuiltInRoles.Viewer), Scope = ResourceScopeEnum.Resource, ResourceId = first.Id }, HttpStatusCode.Created, ct).ConfigureAwait(false);

            EnumerationResult<Camera> list = await f.JsonAsync<EnumerationResult<Camera>>(HttpMethod.Get, "/api/v1/cameras?maxResults=1000", user.Token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(list.Objects.Count == 1 && list.Objects[0].Id == first.Id && list.TotalRecords == 1, "list");
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras/" + second.Id, user.Token, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/cameras/" + second.Id + "/live", user.Token, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/cameras/" + first.Id, user.Token, first, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            OverviewResponse overview = await f.JsonAsync<OverviewResponse>(HttpMethod.Get, "/api/v1/overview", user.Token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(overview.CamerasTotal == 1 && overview.FreeBytes == null, "overview");
        }

        private static async Task EscalationAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            TestUser security = await AddUserAsync(f, admin, BuiltInRoles.SecurityAdmin, ct).ConfigureAwait(false);
            string ownerId = (await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).PrincipalId;
            UserAccount owner = await f.JsonAsync<UserAccount>(HttpMethod.Get, "/api/v1/users/" + ownerId, security.Token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            owner.Password = "taken over 123";
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/users/" + ownerId, security.Token, owner, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/users/" + ownerId, security.Token, null, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/credentials", security.Token, new CredentialCreateRequest { UserId = ownerId, Name = "x" }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/users", security.Token, new UserAccount { Email = "boss@example.com", Password = "long enough", IsTenantAdmin = true }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/users", security.Token, new UserAccount { Email = "boss@example.com", Password = "long enough", IsAdmin = true }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/assignments", security.Token, new RoleAssignment { PrincipalId = security.Id, RoleId = BuiltInRoles.IdFor(BuiltInRoles.TenantAdmin) }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", security.Token, null, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);

            Role role = await f.JsonAsync<Role>(HttpMethod.Post, "/api/v1/roles", security.Token, new Role { Name = "r" + Guid.NewGuid().ToString("N") }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/permissions", security.Token, new Permission { RoleId = role.Id, ResourceType = ResourceTypeEnum.All, Operation = OperationTypeEnum.All }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/permissions", security.Token, new Permission { RoleId = role.Id, ResourceType = ResourceTypeEnum.RequestHistory, Operation = OperationTypeEnum.Read }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/permissions", admin, new Permission { RoleId = BuiltInRoles.IdFor(BuiltInRoles.Viewer), ResourceType = ResourceTypeEnum.All, Operation = OperationTypeEnum.All }, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
        }

        private static async Task CredentialsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            TestUser viewer = await AddUserAsync(f, admin, BuiltInRoles.Viewer, ct).ConfigureAwait(false);
            string none = await AddKeyAsync(f, admin, viewer.Id, null, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", none, null, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            string editor = await AddKeyAsync(f, admin, viewer.Id, BuiltInRoles.Editor, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", editor, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/cameras", editor, new Camera { Name = "x" }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);

            string ownerId = (await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).PrincipalId;
            string ownerKey = await AddKeyAsync(f, admin, ownerId, BuiltInRoles.Viewer, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", ownerKey, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", ownerKey, null, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", ownerKey.Substring(0, ownerKey.Length - 1) + "#", null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);

            UserAccount user = await f.JsonAsync<UserAccount>(HttpMethod.Get, "/api/v1/users/" + viewer.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            user.Active = false;
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/users/" + viewer.Id, admin, user, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", editor, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras", viewer.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
        }

        private static async Task TenantsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            Camera camera = await AddCameraAsync(f, admin, "Home camera", ct).ConfigureAwait(false);
            Tenant tenant = await f.JsonAsync<Tenant>(HttpMethod.Post, "/api/v1/tenants", admin, new Tenant { Name = "Cabin" }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            UserAccount user;
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/users"))
            {
                request.Headers.Add("Authorization", "Bearer " + admin);
                request.Headers.Add("x-tenant-guid", tenant.Id);
                request.Content = new StringContent("{\"Email\":\"cabin@example.com\",\"Password\":\"cabin password\",\"IsTenantAdmin\":true}");
                using (HttpResponseMessage response = await f.Http.SendAsync(request, ct).ConfigureAwait(false))
                {
                    Check.Equal(HttpStatusCode.Created, response.StatusCode, "administrator works in another tenant");
                    user = Wink.Core.Serialization.WinkSerializer.Deserialize<UserAccount>(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false))!;
                }
            }

            Check.Equal(tenant.Id, user.TenantId, "user tenant");
            TokenResponse session = await f.JsonAsync<TokenResponse>(HttpMethod.Post, "/v1.0/token", null, new TokenRequest { Email = "cabin@example.com", Password = "cabin password" }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, session.Token, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
            EnumerationResult<Tenant> tenants = await f.JsonAsync<EnumerationResult<Tenant>>(HttpMethod.Get, "/api/v1/tenants", session.Token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(tenants.Objects.Count == 1 && tenants.Objects[0].Id == tenant.Id, "sees only its own tenant");
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/tenants", session.Token, new Tenant { Name = "More" }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/cameras"))
            {
                request.Headers.Add("Authorization", "Bearer " + session.Token);
                request.Headers.Add("x-tenant-guid", "default");
                using (HttpResponseMessage response = await f.Http.SendAsync(request, ct).ConfigureAwait(false)) Check.Equal(HttpStatusCode.Unauthorized, response.StatusCode, "cannot switch tenant");
            }

            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/tenants/" + tenant.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", session.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/tenants/default", admin, null, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
        }

        private static async Task PasswordsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            TestUser user = await AddUserAsync(f, admin, BuiltInRoles.Viewer, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", user.Token, new ChangePasswordRequest { CurrentPassword = "wrong", NewPassword = "another password" }, HttpStatusCode.Forbidden, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", user.Token, new ChangePasswordRequest { CurrentPassword = TestUser.Password, NewPassword = "short" }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token/password", user.Token, new ChangePasswordRequest { CurrentPassword = TestUser.Password, NewPassword = "another password" }, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", user.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.SignInAsync(user.Email, "another password", ct).ConfigureAwait(false);
            string text = await f.ExpectAsync(HttpMethod.Get, "/api/v1/users/" + user.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains("PasswordHash") && !text.Contains("\"Password\""), "no password in the answer");
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/users", admin, new UserAccount { Email = user.Email.ToUpperInvariant(), Password = "long enough" }, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
        }

        private static async Task CameraPasswordAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Secret", Active = false, MainStreamUrl = "rtsp://viewer:p%40ss@10.9.8.7/main" }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            Check.Equal("rtsp://10.9.8.7/main", camera.MainStreamUrl, "URL without credentials");
            Check.Equal("viewer", camera.Username, "user name from the URL");
            Check.True(camera.Password == null, "password is not echoed");
            Camera stored = (await f.Server.Context.Database.Cameras.ReadAsync("default", camera.Id, ct).ConfigureAwait(false))!;
            Check.Equal("p@ss", f.Server.Context.Protector.Unprotect(Wink.Core.Cameras.CameraStreams.PasswordPurpose, stored.PasswordEncrypted), "password stored");
            string text = await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains("p@ss") && !text.Contains("PasswordEncrypted"), "not returned");
            camera.Name = "Renamed";
            camera = await f.JsonAsync<Camera>(HttpMethod.Put, "/api/v1/cameras/" + camera.Id, admin, camera, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal("Renamed", camera.Name, "name");
            Check.Equal(stored.PasswordEncrypted, (await f.Server.Context.Database.Cameras.ReadAsync("default", camera.Id, ct).ConfigureAwait(false))!.PasswordEncrypted, "password kept when unchanged");
            camera.SubStreamUrl = "rtsp://10.6.6.6/steal";
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/cameras/" + camera.Id, admin, camera, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            camera.Password = "new";
            await f.ExpectAsync(HttpMethod.Put, "/api/v1/cameras/" + camera.Id, admin, camera, HttpStatusCode.OK, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Bad", MainStreamUrl = "file:///etc/passwd" }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
        }

        private static Task<Camera> AddCameraAsync(ServerFixture f, string admin, string name, CancellationToken ct)
        {
            return f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = name, Active = false }, HttpStatusCode.Created, ct);
        }

        private static async Task<TestUser> AddUserAsync(ServerFixture f, string admin, string? role, CancellationToken ct)
        {
            string email = "u" + Guid.NewGuid().ToString("N") + "@example.com";
            UserAccount user = await f.JsonAsync<UserAccount>(HttpMethod.Post, "/api/v1/users", admin, new UserAccount { Email = email, Password = TestUser.Password }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            if (role != null) await f.ExpectAsync(HttpMethod.Post, "/api/v1/assignments", admin, new RoleAssignment { PrincipalId = user.Id, RoleId = BuiltInRoles.IdFor(role) }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            return new TestUser(user.Id, email, await f.SignInAsync(email, TestUser.Password, ct).ConfigureAwait(false));
        }

        private static async Task<string> AddKeyAsync(ServerFixture f, string admin, string userId, string? role, CancellationToken ct)
        {
            CredentialCreateResponse created = await f.JsonAsync<CredentialCreateResponse>(HttpMethod.Post, "/api/v1/credentials", admin, new CredentialCreateRequest { UserId = userId, Name = "key", RoleId = role == null ? null : BuiltInRoles.IdFor(role) }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            return "key:" + created.Credential.AccessKey + ":" + created.SecretKey;
        }
    }
}
