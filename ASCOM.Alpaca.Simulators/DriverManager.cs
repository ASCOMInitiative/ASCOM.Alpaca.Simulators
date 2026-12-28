using ASCOM.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using ASCOM.Simulators;

namespace ASCOM.Alpaca.Simulators
{
    public class DriverManager
    {
        internal static void LoadCamera(int DeviceID)
        {
            var dev = new ASCOM.Simulators.Camera(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("Camera", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.Camera, (uint)DeviceID));

            DeviceManager.LoadCamera(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadCoverCalibrators()
        {
            for (int i = 0; i < ServerSettings.NumberOfCoverCalibrators; i++)
            {
                LoadCoverCalibrator(i);
            }
        }

        internal static void LoadCoverCalibrator(int DeviceID)
        {
            var dev = new ASCOM.Simulators.CoverCalibratorSimulator(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("CoverCalibrator", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.CoverCalibrator, (uint)DeviceID));
            DeviceManager.LoadCoverCalibrator(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadDome(int DeviceID)
        {
            var dev = new ASCOM.Simulators.Dome(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("Dome", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.Dome, (uint)DeviceID));
            DeviceManager.LoadDome(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadDomes()
        {
            for (int i = 0; i < ServerSettings.NumberOfDomes; i++)
            {
                LoadDome(i);
            }
        }

        internal static void LoadFilterWheel(int DeviceID)
        {
            var dev = new ASCOM.Simulators.FilterWheel(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("FilterWheel", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.FilterWheel, (uint)DeviceID));
            DeviceManager.LoadFilterWheel(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadFilterWheels()
        {
            for (int i = 0; i < ServerSettings.NumberOfFilterWheels; i++)
            {
                LoadFilterWheel(i);
            }
        }

        internal static void LoadFocuser(int DeviceID)
        {
            var dev = new ASCOM.Simulators.Focuser(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("Focuser", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.Focuser, (uint)DeviceID));
            DeviceManager.LoadFocuser(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadFocusers()
        {
            for (int i = 0; i < ServerSettings.NumberOfFocusers; i++)
            {
                LoadFocuser(i);
            }
        }

        internal static void LoadObservingConditions(int DeviceID)
        {
            var dev = new ASCOM.Simulators.ObservingConditions(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("ObservingConditions", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.ObservingCondition, (uint)DeviceID));
            DeviceManager.LoadObservingConditions(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadRotator(int DeviceID)
        {
            var dev = new ASCOM.Simulators.Rotator(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("Rotator", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.Rotator, (uint)DeviceID));
            DeviceManager.LoadRotator(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadRotators()
        {
            for (int i = 0; i < ServerSettings.NumberOfRotators; i++)
            {
                LoadRotator(i);
            }
        }

        internal static void LoadSafetyMonitor(int DeviceID)
        {
            var dev = new ASCOM.Simulators.SafetyMonitor(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("SafetyMonitor", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.SafetyMonitor, (uint)DeviceID));
            DeviceManager.LoadSafetyMonitor(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadSafetyMonitors()
        {
            for (int i = 0; i < ServerSettings.NumberOfSafetyMonitors; i++)
            {
                LoadSafetyMonitor(i);
            }
        }

        internal static void LoadSwitches()
        {
            for (int i = 0; i < ServerSettings.NumberOfSwitches; i++)
            {
                LoadSwitch(i);
            }
        }

        internal static void LoadSwitch(int DeviceID)
        {
            var dev = new ASCOM.Simulators.Switch(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("Switch", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.Switch, (uint)DeviceID));
            DeviceManager.LoadSwitch(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        internal static void LoadTelescope(int DeviceID)
        {
            var dev = new ASCOM.Simulators.Telescope(DeviceID, new OmniSim.Tools.DualLogger(ServerSettings.LogFileNameDevice("Telescope", DeviceID), Logging.Log), new XMLProfile(ServerSettings.SettingsFolderName, DeviceManager.Telescope, (uint)DeviceID));
            DeviceManager.LoadTelescope(DeviceID, dev, dev.DeviceName, dev.UniqueID);
        }

        /// <summary>
        /// Reset all device settings profiles.
        /// </summary>
        internal static void Reset()
        {
            var devices = new List<ISimulation>();
            devices.AddRange(DeviceManager.Cameras.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.CoverCalibrators.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.Domes.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.FilterWheels.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.Focusers.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.ObservingConditions.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.Rotators.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.SafetyMonitors.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.Switches.Values.Where(device => device is ISimulation).Cast<ISimulation>());
            devices.AddRange(DeviceManager.Telescopes.Values.Where(device => device is ISimulation).Cast<ISimulation>());

            foreach (var device in devices)
            {
                try
                {
                    device.ResetSettings();
                }
                catch (Exception ex)
                {
                    Logging.LogError($"Failed to reset {device.GetType().Name} settings with error: {ex.Message}");
                }
            }
        }
    }
}