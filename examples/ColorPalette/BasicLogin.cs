// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

using System.ComponentModel;
using System.Text.Json.Serialization;
using Refit;

namespace ColorPalette
{
    public sealed class BasicLogin : AbstractResource, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public string LoginPath { get; set; }
        public string LogoutPath { get; set; }

        private string _User;
        public string User
        {
            get => _User;
            set
            {
                if (_User == value)
                    return;
                _User = value;
                PropertyChanged?.Invoke(this, new(nameof(User)));
                PropertyChanged?.Invoke(this, new(nameof(LoggedIn)));
            }
        }

        public bool LoggedIn => _User != null;

        // Login() and Logout() can overlap; only the response of the last call is applied, and
        // none once the connection has changed.
        private int requestCount;

        // QML calls Login() and Logout() on the UI thread, and the awaits continue there.
        public void Login(string email, string password) => _ = LoginAsync(email, password);

        public void Logout() => _ = LogoutAsync();

        private async Task LoginAsync(string email, string password)
        {
            if (LoginApi == null) {
                ErrorMsg("Service not ready");
                return;
            }
            var request = ++requestCount;
            try {
                var response = await LoginApi.LoginAsync(LoginPath, new()
                {
                    Email = email,
                    Password = password,
                });
                if (request != requestCount)
                    return;
                Service.AuthToken = response.Token;
                User = email;
            } catch (Exception e) {
                if (request != requestCount)
                    return;
                ErrorMsg($"Login request failed: {e.Message}");
            }
        }

        private async Task LogoutAsync()
        {
            if (LoginApi == null) {
                ErrorMsg("Service not ready");
                return;
            }
            var request = ++requestCount;
            try {
                await LoginApi.LogoutAsync(LogoutPath, new()
                {
                    Email = User,
                });
                if (request != requestCount)
                    return;
                Service.AuthToken = null;
                User = null;
            } catch (Exception e) {
                if (request != requestCount)
                    return;
                ErrorMsg($"Logout request failed: {e.Message}");
            }
        }

        private ILoginApi _LoginApi;
        private ILoginApi LoginApi
        {
            get
            {
                return _LoginApi ??= Service?.Create<ILoginApi>();
            }
        }

        internal override void ResetConnection()
        {
            _LoginApi = null;
            ++requestCount;
        }

        internal interface ILoginApi
        {
            [Post("/{path}")]
            Task<LoginResponse> LoginAsync([AliasAs("path")] string path, [Body] LoginRequest req);

            [Post("/{path}")]
            Task<string> LogoutAsync([AliasAs("path")] string path, [Body] LoginRequest req);
        }

        internal class LoginRequest
        {
            [JsonPropertyName("email")]
            public string Email { get; set; }

            [JsonPropertyName("password")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string Password { get; set; }
        }

        internal class LoginResponse
        {
            [JsonPropertyName("token")]
            public string Token { get; set; }
        }
    }
}
