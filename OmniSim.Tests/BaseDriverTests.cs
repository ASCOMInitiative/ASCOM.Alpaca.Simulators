using ASCOM;
using ASCOM.Common;
using ASCOM.Common.Interfaces;
using OmniSim.BaseDriver;

namespace OmniSim.Tests;

public sealed class BaseDriverTests
{
    [Fact]
    public void Constructor_creates_and_persists_unique_id()
    {
        var profile = new MemoryProfile();
        var logger = new MemoryLogger();

        var driver = new TestDriver(7, logger, profile);

        Assert.False(string.IsNullOrWhiteSpace(driver.UniqueID));
        Assert.True(profile.ContainsKey("UniqueID"));
        Assert.Equal(driver.UniqueID, profile.GetValue("UniqueID"));
        Assert.Equal(7, driver.DeviceNumber);
    }

    [Fact]
    public void Constructor_reuses_persisted_unique_id()
    {
        var profile = new MemoryProfile();
        profile.WriteValue("UniqueID", "persisted-id");

        var driver = new TestDriver(2, new MemoryLogger(), profile);

        Assert.Equal("persisted-id", driver.UniqueID);
    }

    [Fact]
    public void ResetSettings_clears_profile_loads_defaults_and_exports_profile()
    {
        var profile = new MemoryProfile();
        var driver = new TestDriver(0, new MemoryLogger(), profile);
        var uniqueId = driver.UniqueID;
        driver.TestSetting.Value = 42;
        profile.SetSetting(driver.TestSetting);

        Assert.Contains("TestSetting", driver.GetXMLProfile(), StringComparison.Ordinal);

        driver.ResetSettings();

        Assert.Equal(10, driver.TestSetting.Value);
        Assert.Equal("10", profile.GetValue("TestSetting"));
        Assert.Equal(uniqueId, driver.UniqueID);
        Assert.Equal(uniqueId, profile.GetValue("UniqueID"));
        Assert.False(string.IsNullOrWhiteSpace(driver.GetXMLProfile()));
    }

    [Fact]
    public async Task Connect_uses_timer_and_updates_connection_state()
    {
        var driver = new TestDriver(0, new MemoryLogger(), new MemoryProfile());
        driver.ConnectTimer.Interval = 20;

        driver.Connect();

        Assert.True(driver.Connecting);
        Assert.False(driver.Connected);

        await Task.Delay(100);

        Assert.False(driver.Connecting);
        Assert.True(driver.Connected);
    }

    [Fact]
    public void CheckConnected_throws_for_disconnected_driver()
    {
        var driver = new TestDriver(0, new MemoryLogger(), new MemoryProfile());

        Assert.Throws<NotConnectedException>(() => driver.CheckConnected("Test"));
    }

    [Fact]
    public void CheckSupportedInterface_rejects_higher_interface()
    {
        var driver = new TestDriver(0, new MemoryLogger(), new MemoryProfile());

        Assert.Throws<ASCOM.DriverException>(() =>
            driver.CheckSupportedInterface(4, "TestMember"));
    }

    [Fact]
    public void Action_returns_action_not_implemented()
    {
        var driver = new TestDriver(0, new MemoryLogger(), new MemoryProfile());

        Assert.Throws<ActionNotImplementedException>(() =>
            driver.Action("UnknownAction", "parameters"));
    }

    [Fact]
    public void SavedLoggingLevel_round_trips_through_profile()
    {
        var profile = new MemoryProfile();
        var driver = new TestDriver(0, new MemoryLogger(), profile);

        driver.SavedLoggingLevel = LogLevel.Verbose;

        Assert.Equal(LogLevel.Verbose, driver.SavedLoggingLevel);
        Assert.Equal(LogLevel.Verbose.ToString(), profile.GetValue("LoggingLevel"));
    }

    [Fact]
    public void Setting_extensions_use_culture_invariant_numeric_values()
    {
        var profile = new MemoryProfile();
        profile.WriteValue("DoubleSetting", "12.345");
        var setting = new Setting<double>("DoubleSetting", "Test", 1.0);

        Assert.Equal(12.345d, profile.GetSettingReturningDefault(setting));
    }

    [Fact]
    public void Setting_registry_loads_saves_resets_and_supports_aliases()
    {
        var profile = new MemoryProfile();
        var setting = new Setting<int>("CanonicalValue", "Test", 10)
            .WithAlias("LegacyValue")
            .WithRange(1, 100);
        var registry = new SettingRegistry();
        registry.Register(setting);
        profile.WriteValue("LegacyValue", "42");

        Assert.True(registry.TryLoad(profile, out var errors));
        Assert.Empty(errors);
        Assert.Equal(42, setting.Value);
        Assert.Equal("42", profile.GetValue("CanonicalValue"));

        setting.Value = 75;
        Assert.True(registry.TrySave(profile, out errors));
        Assert.Empty(errors);
        Assert.Equal("75", profile.GetValue("CanonicalValue"));

        registry.Reset(profile);
        Assert.Equal(10, setting.Value);
        Assert.Equal("10", profile.GetValue("CanonicalValue"));
    }

    [Fact]
    public void Setting_registry_rejects_invalid_persisted_values()
    {
        var profile = new MemoryProfile();
        profile.WriteValue("Count", "not-an-int");
        var setting = new Setting<int>("Count", "Test", 10);
        var registry = new SettingRegistry();
        registry.Register(setting);

        Assert.False(registry.TryLoad(profile, out var errors));
        Assert.Single(errors);
        Assert.Equal(10, setting.Value);
    }

    [Fact]
    public void Setting_validation_rejects_out_of_range_values()
    {
        var setting = new Setting<int>("Count", "Test", 10).WithRange(1, 20);

        Assert.Throws<ArgumentException>(() => setting.Value = 21);
    }

    [Fact]
    public void SettingsHelpers_finds_generic_setting_properties()
    {
        var properties = SettingsHelpers.GetSettingsProperties(typeof(TestDriver)).ToArray();

        Assert.Contains(properties, property => property.Name == nameof(TestDriver.TestSetting));
    }

    [Fact]
    public async Task Disconnect_cancels_pending_connection()
    {
        var driver = new TestDriver(0, new MemoryLogger(), new MemoryProfile());
        driver.ConnectTimer.Interval = 100;

        driver.Connect();
        driver.Disconnect();
        await Task.Delay(150);

        Assert.False(driver.Connecting);
        Assert.False(driver.Connected);
    }

    [Fact]
    public async Task Dispose_cancels_pending_connection_and_releases_timer()
    {
        var driver = new TestDriver(0, new MemoryLogger(), new MemoryProfile());
        driver.ConnectTimer.Interval = 100;

        driver.Connect();
        driver.Dispose();
        await Task.Delay(150);

        Assert.False(driver.Connecting);
        Assert.False(driver.Connected);
        Assert.Throws<System.InvalidOperationException>(() => driver.Connect());
    }

    [Fact]
    public void Null_logger_and_profile_are_tolerated()
    {
        var driver = new NullDependencyDriver();

        Assert.Equal(LogLevel.Information, driver.SavedLoggingLevel);
        Assert.Equal(string.Empty, driver.GetXMLProfile());
        Assert.False(driver.Connected);
    }

    [Fact]
    public void Base_driver_provides_standard_empty_device_state_and_metadata()
    {
        var driver = new MinimalTestDriver(0, new MemoryLogger(), new MemoryProfile());

        Assert.Empty(driver.DeviceState);
        Assert.Equal("ASCOM FilterWheel simulator", driver.Description);
        Assert.Equal("ASCOM FilterWheel simulator driver", driver.DriverInfo);
        Assert.Equal("Minimal Filter Wheel", driver.Name);
    }

    [Fact]
    public void Telescope_uses_base_identity_profile_and_reset()
    {
        var profile = new MemoryProfile();
        var telescope = new ASCOM.Simulators.Telescope(3, new MemoryLogger(), profile);
        var uniqueId = telescope.UniqueID;

        telescope.ResetSettings();

        Assert.Equal("Telescope", telescope.DeviceType.ToString());
        Assert.Equal(uniqueId, telescope.UniqueID);
        Assert.Equal(uniqueId, profile.GetValue("UniqueID"));
    }

    [Fact]
    public async Task Telescope_connect_and_disconnect_use_base_timer()
    {
        var profile = new MemoryProfile();
        var telescope = new ASCOM.Simulators.Telescope(4, new MemoryLogger(), profile);

        telescope.ConnectTimer.Interval = 20;
        telescope.Connect();

        Assert.True(telescope.Connecting);
        await Task.Delay(100);
        Assert.False(telescope.Connecting);
        Assert.True(telescope.Connected);

        telescope.ConnectTimer.Interval = 20;
        telescope.Disconnect();

        Assert.True(telescope.Connecting);
        await Task.Delay(100);
        Assert.False(telescope.Connecting);
        Assert.False(telescope.Connected);

        telescope.Dispose();
    }

    [Fact]
    public void Camera_uses_base_identity_profile_and_reset()
    {
        var profile = new MemoryProfile();
        var camera = new ASCOM.Simulators.Camera(5, new MemoryLogger(), profile);
        var uniqueId = camera.UniqueID;

        camera.ResetSettings();

        Assert.Equal(DeviceTypes.Camera, camera.DeviceType);
        Assert.Equal(uniqueId, camera.UniqueID);
        Assert.Equal(uniqueId, profile.GetValue("UniqueID"));

        camera.Dispose();
    }

    [Fact]
    public async Task Camera_connect_and_disconnect_use_base_timer()
    {
        var profile = new MemoryProfile();
        profile.WriteValue("InterfaceVersion", "4");
        var camera = new ASCOM.Simulators.Camera(6, new MemoryLogger(), profile);

        camera.ConnectTimer.Interval = 20;
        camera.Connect();

        Assert.True(camera.Connecting);
        await Task.Delay(100);
        Assert.False(camera.Connecting);
        Assert.True(camera.Connected);

        camera.ConnectTimer.Interval = 20;
        camera.Disconnect();

        Assert.True(camera.Connecting);
        await Task.Delay(100);
        Assert.False(camera.Connecting);
        Assert.False(camera.Connected);
        Assert.False(camera.Connecting);

        camera.Dispose();
    }

    private sealed class TestDriver : Driver
    {
        public TestDriver(int deviceNumber, ILogger logger, IProfile profile)
            : base(deviceNumber, logger, profile)
        {
            RegisterSettings(TestSetting);
        }

        public Setting<int> TestSetting { get; } = new("TestSetting", "Test setting", 10);

        public override DeviceTypes DeviceType => DeviceTypes.FilterWheel;
        public override string DeviceName => "Test Filter Wheel";
        public override short InterfaceVersion => 3;
        public override string Name => "Test Filter Wheel";
        public override string Description => "Test driver";
        public override string DriverInfo => "Test driver information";

        public override void LoadSettings()
        {
            TestSetting.Value = Profile.GetSettingReturningDefault(TestSetting);
        }
    }

    private sealed class MinimalTestDriver : Driver
    {
        public MinimalTestDriver(int deviceNumber, ILogger logger, IProfile profile)
            : base(deviceNumber, logger, profile)
        {
        }

        public override DeviceTypes DeviceType => DeviceTypes.FilterWheel;
        public override string DeviceName => "Minimal Filter Wheel";
        public override short InterfaceVersion => 3;
    }

    private sealed class NullDependencyDriver : Driver
    {
        public NullDependencyDriver()
            : base(0, null!, null!)
        {
        }

        public override DeviceTypes DeviceType => DeviceTypes.FilterWheel;
        public override string DeviceName => "Null Dependency Driver";
        public override short InterfaceVersion => 3;
    }

    private sealed class MemoryProfile : IProfile
    {
        private readonly Dictionary<string, string> values = new(StringComparer.Ordinal);

        public void Clear() => values.Clear();

        public bool ContainsKey(string key) => values.ContainsKey(key);

        public string GetValue(string key) => values[key];

        public string GetValue(string key, string defaultValue) =>
            values.TryGetValue(key, out var value) ? value : defaultValue;

        public string GetProfile()
        {
            if (values.Count == 0)
                return "<Profile />";

            var entries = values.Select(pair => $"{pair.Key}={pair.Value}");
            return $"<Profile>{string.Join(",", entries)}</Profile>";
        }

        public void DeleteValue(string key) => values.Remove(key);

        public void SetProfile(string rawProfile)
        {
            Clear();
            if (rawProfile == "<Profile />")
                return;

            foreach (var entry in rawProfile
                         .Replace("<Profile>", string.Empty)
                         .Replace("</Profile>", string.Empty)
                         .Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var separator = entry.IndexOf('=');
                if (separator > 0)
                    values[entry[..separator]] = entry[(separator + 1)..];
            }
        }

        public List<string> Values() => values.Values.ToList();

        public List<string> Keys() => values.Keys.ToList();

        public void WriteValue(string key, string value) => values[key] = value;
    }

    private sealed class MemoryLogger : ILogger
    {
        public LogLevel LoggingLevel { get; private set; } = LogLevel.Information;

        public void SetMinimumLoggingLevel(LogLevel level) => LoggingLevel = level;

        public void Log(LogLevel level, string message)
        {
        }
    }
}
