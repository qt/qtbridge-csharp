// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

using System.ComponentModel;
using OpenMeteo;
using Qt.Bridge.Utils;

namespace CityTemperatures
{
    public class Weather : INotifyPropertyChanged
    {
        private readonly LazyFactory lazy = new();
        // Refreshes overlap when the location changes or the timer fires; only the last one
        // applies its result.
        private int refreshCount;

        public Weather()
        {
            lazy.PropertyChanged += OnPropertyChanged;
            _ = RefreshLoopAsync();
        }

        public string Location
        {
            get => lazy.Get(() => Location, () => "");
            set => lazy.Set(() => Location, value);
        }

        public bool IsValid
        {
            get => lazy.Get(() => IsValid, () => false);
            set => lazy.Set(() => IsValid, value);
        }

        public double Temperature
        {
            get => lazy.Get(() => Temperature, () => 0.0);
            set => lazy.Set(() => Temperature, value);
        }

        public string TemperatureUnits
        {
            get => lazy.Get(() => TemperatureUnits, () => "");
            set => lazy.Set(() => TemperatureUnits, value);
        }

        public event PropertyChangedEventHandler PropertyChanged
        {
            add => lazy.PropertyChanged += value;
            remove => lazy.PropertyChanged -= value;
        }

        private OpenMeteoClient Client { get; } = new();

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Location))
                Refresh();
        }

        // QML creates the item on the UI thread, so every await here continues on that thread:
        // the query runs in the background and the properties change on the UI thread.
        private async Task RefreshLoopAsync()
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
            do {
                await RefreshAsync();
            } while (await timer.WaitForNextTickAsync());
        }

        public void Refresh() => _ = RefreshAsync();

        private async Task RefreshAsync()
        {
            var refresh = ++refreshCount;
            var location = Location;
            WeatherForecast result = null;
            if (!string.IsNullOrEmpty(location)) {
                try {
                    result = await Client.QueryAsync(location);
                } catch (Exception ex) {
                    Console.Error.WriteLine($"[weather] query for {location} failed: {ex.Message}");
                }
            }
            if (refresh != refreshCount)
                return;
            if (result is not null) {
                Temperature = result.Current?.Temperature ?? 0;
                TemperatureUnits = result.CurrentUnits?.Temperature;
                IsValid = true;
            } else {
                Temperature = 0;
                TemperatureUnits = "";
                IsValid = false;
            }
        }
    }
}
