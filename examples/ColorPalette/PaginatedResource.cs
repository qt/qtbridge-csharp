// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

using System.ComponentModel;

namespace ColorPalette
{
    public sealed partial class PaginatedResource : AbstractResource, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public string Path { get; set; }

        private int _Page = 1;
        public int Page
        {
            get => _Page;
            set
            {
                if (_Page == value || value < 1)
                    return;
                _Page = value;
                PropertyChanged?.Invoke(this, new(nameof(Page)));
                RefreshCurrentPage();
            }
        }

        public int Pages { get; private set; } = 0;

        // Only the last refresh applies its response, and none once the connection has changed.
        private int refreshCount;

        // QML calls the public methods on the UI thread, and the awaits continue there.
        public void RefreshCurrentPage() => _ = RefreshCurrentPageAsync();

        private async Task RefreshCurrentPageAsync()
        {
            if (ResourceApi == null) {
                ErrorMsg("Service not ready");
                return;
            }
            var refresh = ++refreshCount;
            try {
                var response = await ResourceApi.RefreshAsync(Path, Page);
                if (refresh != refreshCount)
                    return; // A later refresh replaces this one.
                Pages = response.TotalPages;
                _Page = response.CurrentPage;
                RefreshData(response.Data);
                PropertyChanged?.Invoke(this, new(nameof(Pages)));
                PropertyChanged?.Invoke(this, new(nameof(Page)));
                PropertyChanged?.Invoke(this, new(nameof(Data)));
            } catch (Exception e) {
                if (refresh != refreshCount)
                    return;
                HandleRequestException(e, apiException =>
                {
                    if (Page != 1) {
                        // A failed refresh. If we weren't on page 1, try that.
                        // Last resource on currentPage might have been deleted, causing a failure
                        Page = 1;
                    } else {
                        // Refresh failed and we're already on page 1 => clear data
                        ErrorMsg($"Refresh failed: {apiException.Message}");
                        Pages = 0;
                        PropertyChanged?.Invoke(this, new(nameof(Pages)));
                        if (Resources.Any()) {
                            Resources.Clear();
                            PropertyChanged?.Invoke(this, new(nameof(Data)));
                        }
                    }
                });
            }
        }

        public void Add(ResourceData resource) =>
            _ = ChangeAsync("Add", api => api.AddAsync(Path, resource));

        public void Update(int resourceId, ResourceData resource) =>
            _ = ChangeAsync("Update", api => api.UpdateAsync(Path, resourceId, resource));

        public void Remove(int resourceId) =>
            _ = ChangeAsync("Remove", api => api.RemoveAsync(Path, resourceId));

        private async Task ChangeAsync(string action, Func<IResourceApi, Task> request)
        {
            if (ResourceApi == null) {
                ErrorMsg("Service not ready");
                return;
            }
            try {
                await request(ResourceApi);
            } catch (Exception e) {
                HandleRequestException(e, apiException =>
                {
                    ErrorMsg($"{action} failed: {apiException.Message}");
                });
                return;
            }
            await RefreshCurrentPageAsync();
        }
    }
}
