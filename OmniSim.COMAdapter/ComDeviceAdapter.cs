using System;
using System.Collections;
using System.Collections.Generic;
using ASCOM.Common;
using ASCOM.Common.DeviceInterfaces;

namespace OmniSim.COMAdapter
{
    public sealed class ComDeviceAdapter
    {
        private readonly Func<IAscomDeviceV2> getDevice;

        public ComDeviceAdapter(Func<IAscomDeviceV2> getDevice)
        {
            this.getDevice = getDevice ?? throw new ArgumentNullException(nameof(getDevice));
        }

        public IAscomDeviceV2 Device => getDevice();

        public bool Connecting => Device.Connecting;

        public bool Connected
        {
            get => Device.Connected;
            set => Device.Connected = value;
        }

        public string Description => Device.Description;

        public string DriverInfo => Device.DriverInfo;

        public string DriverVersion => Device.DriverVersion;

        public short InterfaceVersion => Device.InterfaceVersion;

        public string Name => Device.Name;

        public ArrayList SupportedActions
        {
            get
            {
                var actions = Device.SupportedActions;
                var result = new ArrayList();
                if (actions != null)
                {
                    foreach (var action in actions)
                        result.Add(action);
                }
                return result;
            }
        }

        public void Connect() => Device.Connect();

        public void Disconnect() => Device.Disconnect();

        public void Dispose() => Device.Dispose();

        public string Action(string actionName, string actionParameters)
        {
            return Device.Action(actionName, actionParameters);
        }

        public void CommandBlind(string command, bool raw)
        {
            Device.CommandBlind(command, raw);
        }

        public bool CommandBool(string command, bool raw)
        {
            return Device.CommandBool(command, raw);
        }

        public string CommandString(string command, bool raw)
        {
            return Device.CommandString(command, raw);
        }

        public ASCOM.DeviceInterface.IStateValueCollection DeviceState
        {
            get
            {
                var stateValues = new List<ASCOM.DeviceInterface.IStateValue>();
                foreach (ASCOM.Common.DeviceInterfaces.StateValue value in Device.DeviceState)
                {
                    stateValues.Add(new ASCOM.DeviceInterface.StateValue(value.Name, value.Value));
                }

                return new ASCOM.DeviceInterface.StateValueCollection(stateValues);
            }
        }
    }
}
