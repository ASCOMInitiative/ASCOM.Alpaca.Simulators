#nullable enable
using ASCOM;
using ASCOM.Common;
using ASCOM.Common.DeviceInterfaces;
using ASCOM.Common.Interfaces;
using ASCOM.Simulators;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Timers;

namespace OmniSim.BaseDriver
{
    public static class SimulatorSettings
    {
        public const string UniqueIDKey = "UniqueID";
        public const string LoggingLevelKey = "LoggingLevel";
        public const string ConnectDelayKey = "ConnectDelay";
        public const string InterfaceVersionKey = "InterfaceVersion";
        public const short DefaultConnectDelayMilliseconds = 1500;
    }

    public abstract class Driver : ASCOM.Common.DeviceInterfaces.IAscomDevice, ASCOM.Common.DeviceInterfaces.IAscomDeviceV2, ISimulation, IAlpacaDevice, ISettingsProvider
    {
        #region Internal Values

        public abstract DeviceTypes DeviceType {get;}

        public int DeviceNumber
        {
            get; set;
        } = 0;

        public abstract string DeviceName { get; }

        private const string UNIQUE_ID_PROFILE_NAME = SimulatorSettings.UniqueIDKey;

        public string UniqueID
        {
            get;
            set;
        }

        public bool IsConnecting { get; set; } = false;

        public bool IsConnected { get; set; } = false;

        public Timer ConnectTimer = new();
        private bool disposed;

        protected virtual void OnTimedEvent(object source, ElapsedEventArgs e)
        {
            if (disposed)
            {
                return;
            }

            IsConnected = true;
            IsConnecting = false;
        }

        public ILogger TraceLogger; // ASCOM Trace Logger component

        public IProfile Profile; //Access to device settings

        public void CheckConnected(string message)
        {
            if (!IsConnected)
            {
                throw new NotConnectedException(message);
            }
        }

        public void CheckConnected()
        {
            CheckConnected($"{DeviceName} is not connected.");
        }

        public static string NotConnectedMessage(DeviceTypes deviceType)
        {
            return $"{deviceType} simulator is not connected.";
        }


        protected void StopConnectionTimer()
        {
            if (!disposed)
            {
                ConnectTimer.Stop();
            }

            IsConnecting = false;
        }

        protected void StartConnectionTimer(int interval)
        {
            if (disposed)
            {
                throw new System.InvalidOperationException("Cannot connect after the driver has been disposed.");
            }

            IsConnecting = true;
            ConnectTimer.Interval = interval;
            ConnectTimer.Stop();
            ConnectTimer.Start();
        }

        protected SettingRegistry Settings { get; } = new();

        protected void RegisterSettings(params ISetting[] settings)
        {
            Settings.Register(settings);
        }

        protected void RegisterSettings(object owner)
        {
            SettingsHelpers.RegisterSettings(Settings, owner);
        }

        public IReadOnlyCollection<ISetting> SettingsMetadata => Settings.Settings;

        public ISetting? FindSetting(string key)
        {
            return Settings.Find(key);
        }

        public bool TrySetSetting(string key, object? value, out ISetting? setting, out string? error)
        {
            setting = Settings.Find(key);
            if (setting == null)
            {
                error = $"Unknown setting '{key}'.";
                return false;
            }

            if (!setting.TrySet(value, out error))
                return false;

            return true;
        }

        public bool LoadSettingsFromProfile(out IReadOnlyCollection<string> errors)
        {
            if (Profile == null)
            {
                errors = [];
                return true;
            }

            return Settings.TryLoad(Profile, out errors);
        }

        public bool SaveSettingsToProfile(out IReadOnlyCollection<string> errors)
        {
            if (Profile == null)
            {
                errors = [];
                return true;
            }

            return Settings.TrySave(Profile, out errors);
        }

        public void ResetSettingsToDefaults()
        {
            if (Profile == null)
            {
                Settings.Reset();
                return;
            }

            Settings.Reset(Profile);
        }

        #endregion Internal Values

        #region ISimulation

        public virtual void LoadSettings()
        {

        }

        public virtual void ResetSettings()
        {
            var uniqueId = UniqueID;
            Profile?.Clear();

            if (Profile != null && !string.IsNullOrWhiteSpace(uniqueId))
            {
                Profile.WriteValue(UNIQUE_ID_PROFILE_NAME, uniqueId);
            }

            EnsureUniqueId();
            ResetSettingsToDefaults();
            LoadSettings();
        }

        public string GetXMLProfile()
        {
            return Profile?.GetProfile() ?? string.Empty;
        }

        #endregion ISimulation

        public LogLevel SavedLoggingLevel
        {
            get
            {
                if (Profile != null &&
                    Enum.TryParse(Profile.GetValue(SimulatorSettings.LoggingLevelKey, LogLevel.Information.ToString()), out LogLevel result))
                {
                    return result;
                }
                TraceLogger?.SetMinimumLoggingLevel(LogLevel.Information);
                return LogLevel.Information;
            }
            set
            {
                TraceLogger?.SetMinimumLoggingLevel(value);
                Profile?.WriteValue(SimulatorSettings.LoggingLevelKey, value.ToString());
            }
        }

        public Driver()
        {

        }

        public Driver(int deviceNumber, ILogger logger, IProfile profile)
        {
            DeviceNumber = deviceNumber;
            TraceLogger = logger;
            Profile = profile;

            TraceLogger?.SetMinimumLoggingLevel(SavedLoggingLevel);

            ConnectTimer.AutoReset = false;
            ConnectTimer.Interval = SimulatorSettings.DefaultConnectDelayMilliseconds;
            ConnectTimer.Elapsed += OnTimedEvent;

            EnsureUniqueId();

            TraceLogger?.LogInformation($"{DeviceType} {DeviceNumber} - UUID of {UniqueID}");
        }

        private void EnsureUniqueId()
        {
            if (Profile == null)
            {
                UniqueID ??= Guid.NewGuid().ToString();
                return;
            }

            try
            {
                if (!Profile.ContainsKey(UNIQUE_ID_PROFILE_NAME))
                {
                    var uniqueid = Guid.NewGuid().ToString();
                    Profile.WriteValue(UNIQUE_ID_PROFILE_NAME, uniqueid);
                }
                UniqueID = Profile.GetValue(UNIQUE_ID_PROFILE_NAME);
            }
            catch (Exception ex)
            {
                TraceLogger?.LogError($"{DeviceType} {DeviceNumber} - {ex.Message}");
                UniqueID ??= Guid.NewGuid().ToString();
            }
        }

        public void CheckSupportedInterface(short requiredLevel, string call, string message = "")
        {
            if (SafeInterfaceVersion < requiredLevel)
            {
                if (string.IsNullOrEmpty(message))
                {
                    throw new ASCOM.DriverException($"ASCOM call {call} requires Interface Version {requiredLevel} but the simulator is running at {SafeInterfaceVersion}.");
                }
                else
                {
                    throw new ASCOM.DriverException($"ASCOM call {call} requires Interface Version {requiredLevel} but the simulator is running at {SafeInterfaceVersion}. Extra information {message}");
                }
            }
        }

        #region ASCOM Methods

        public virtual bool Connecting
        {
            get
            {
                return ProcessCommand(() => IsConnecting, DeviceType, MemberNames.Connecting, "Get");
            }
        }

        public virtual List<StateValue> DeviceState => [];

        public virtual bool Connected
        {
            get
            {
                return ProcessCommand(() => IsConnected, DeviceType, MemberNames.Connected, "Get");
            }
            set
            {
                ProcessCommand(() =>
                {
                    if (value == IsConnected)
                    {
                        if (!value)
                        {
                            StopConnectionTimer();
                        }
                        return;
                    }

                    if (!value)
                    {
                        StopConnectionTimer();
                    }
                    else
                    {
                        StopConnectionTimer();
                    }
                    IsConnected = value;

                }, DeviceType, MemberNames.Connected, "Set");
            }
        }

        public virtual string Description => $"ASCOM {DeviceType} simulator";

        public virtual string DriverInfo => $"ASCOM {DeviceType} simulator driver";

        public virtual string DriverVersion
        {
            get
            {
                return ProcessCommand(() =>
                {
                    Version version = GetType().Assembly.GetName().Version ?? new Version(0, 0);
                    return $"{version.Major}.{version.Minor}";
                }, DeviceType, MemberNames.DriverVersion, "Get"
                );
            }
        }

        public virtual short InterfaceVersion => throw new ASCOM.NotImplementedException();

        public virtual short SafeInterfaceVersion => InterfaceVersion;

        public virtual string Name => DeviceName;

        public virtual IList<string> SupportedActions
        {
            get
            {
                TraceLogger?.LogVerbose("SupportedActions - Returning empty list");
                return [];
            }
        }

        public virtual string Action(string actionName, string actionParameters)
        {
            ProcessCommand(() =>
            {
                throw new ASCOM.ActionNotImplementedException(actionName);
            }, DeviceType, MemberNames.Action, "Action");
            throw new ASCOM.ActionNotImplementedException(actionName);
        }

        public virtual void CommandBlind(string command, bool raw = false)
        {
            ProcessCommand(() =>
            {
                CheckConnected("CommandBlind");
                throw new ASCOM.MethodNotImplementedException("CommandBlind");
            }, DeviceType, MemberNames.CommandBlind, "Command");
            throw new ASCOM.ActionNotImplementedException("CommandBlind");
        }

        public virtual bool CommandBool(string command, bool raw = false)
        {
            ProcessCommand(() =>
            {
                CheckConnected("CommandBool");
                throw new ASCOM.MethodNotImplementedException("CommandBool");
            }, DeviceType, MemberNames.CommandBool, "Command");
            throw new ASCOM.ActionNotImplementedException("CommandBool");
        }

        public virtual string CommandString(string command, bool raw = false)
        {
            ProcessCommand(() =>
            {
                CheckConnected("CommandString");
                throw new ASCOM.MethodNotImplementedException("CommandString");
            }, DeviceType, MemberNames.CommandString, "Command");
            throw new ASCOM.ActionNotImplementedException("CommandString");
        }

        public virtual void Connect()
        {
            ProcessCommand(() =>
            {
                if (IsConnected) return;

                StartConnectionTimer((int)ConnectTimer.Interval);
            }, DeviceType, MemberNames.Connect, "Called");
        }

        public virtual void Disconnect()
        {
            ProcessCommand(() =>
            {
                StopConnectionTimer();
                Connected = false;
            }, DeviceType, MemberNames.Disconnect, "Called");
        }

        public virtual void Dispose()
        {
            ProcessCommand(() =>
            {
                StopConnectionTimer();
                IsConnected = false;
                if (!disposed)
                {
                    ConnectTimer.Elapsed -= OnTimedEvent;
                    ConnectTimer.Dispose();
                    disposed = true;
                }
            }, DeviceType, MemberNames.Dispose, "Called");
        }

        #endregion ASCOM Methods

        #region LogTools
        public T ProcessCommand<T>(Func<T> Operation, DeviceTypes ASCOMDeviceType, MemberNames Name, string CommandType)
        {
            Stopwatch stopWatch = new();
            TraceLogger?.LogVerbose($"{ASCOMDeviceType} - {Name} - {CommandType} - Called");
            stopWatch.Start();
            try
            {
                this.CheckSupportedInterface(DeviceCapabilities.VersionIntroduced(Name, ASCOMDeviceType), Name.ToString());
                var result = Operation.Invoke();
                TraceLogger?.LogVerbose($"{ASCOMDeviceType} - {Name} - {CommandType} - Succeed or started in {stopWatch.Elapsed.TotalSeconds} seconds with result: {result}");
                return result;
            }
            catch (Exception ex)
            {
                TraceLogger?.LogInformation($"{ASCOMDeviceType} - {Name} - {CommandType} - Failed in {stopWatch.Elapsed.TotalSeconds} seconds with Exception {ex.Message}");
                throw;
            }
        }

        public void ProcessCommand(Action Operation, DeviceTypes ASCOMDeviceType, MemberNames Name, string CommandType)
        {
            Stopwatch stopWatch = new();
            TraceLogger?.LogVerbose($"{ASCOMDeviceType} -  {Name} {CommandType} -Called");
            stopWatch.Start();
            try
            {
                this.CheckSupportedInterface(DeviceCapabilities.VersionIntroduced(Name, ASCOMDeviceType), Name.ToString());
                Operation.Invoke();
                TraceLogger?.LogVerbose($"{ASCOMDeviceType} - {Name} - {CommandType} - Succeed or started in {stopWatch.Elapsed.TotalSeconds} seconds with no result.");
            }
            catch (Exception ex)
            {
                TraceLogger?.LogInformation($"{ASCOMDeviceType} - {Name} - {CommandType} -Failed in {stopWatch.Elapsed.TotalSeconds} seconds with Exception {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// No-op but part of the ASCOM Interface. Settings are set through Alpaca.
        /// </summary>
        public void SetupDialog()
        {
            this.ProcessCommand(
                () => { }, DeviceType, MemberNames.SetupDialog, "SetupDialog");
        }

        #endregion LogTools
    }
}