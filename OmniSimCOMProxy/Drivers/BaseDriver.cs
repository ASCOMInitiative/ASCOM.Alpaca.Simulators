using ASCOM.Common;
using ASCOM.Common.DeviceInterfaces;
using ASCOM.LocalServer;
using System;
using System.Collections;
using OmniSim.COMAdapter;

namespace ASCOM.Simulators.LocalServer.Drivers
{
    public class BaseDriver : ReferenceCountedObjectBase, IDisposable
    {
        internal Func<IAscomDeviceV2> GetDevice;

        internal IAscomDeviceV2 DeviceV2 { get => GetDevice(); }
        private ComDeviceAdapter Adapter => new ComDeviceAdapter(GetDevice);

        public bool Connecting => Adapter.Connecting;

        public void Connect()
        {
            Adapter.Connect();
        }

        public void Disconnect()
        {
            Adapter.Disconnect();
        }

        public ArrayList SupportedActions => Adapter.SupportedActions;

        public bool Connected { get => Adapter.Connected; set => Adapter.Connected = value; }

        public string Description => Adapter.Description;

        public string DriverInfo => Adapter.DriverInfo;

        public string DriverVersion => Adapter.DriverVersion;

        public short InterfaceVersion => Adapter.InterfaceVersion;

        public string Name => Adapter.Name;

        public string Action(string ActionName, string ActionParameters)
        {
            return Adapter.Action(ActionName, ActionParameters);
        }

        public void CommandBlind(string Command, bool Raw = false)
        {
            Adapter.CommandBlind(Command, Raw);
        }

        public bool CommandBool(string Command, bool Raw = false)
        {
            return Adapter.CommandBool(Command, Raw);
        }

        public string CommandString(string Command, bool Raw = false)
        {
            return Adapter.CommandString(Command, Raw);
        }

        public void Dispose()
        {
            Adapter.Dispose();
        }

        public DeviceInterface.IStateValueCollection DeviceState
        {
            get
            {
                return Adapter.DeviceState;
            }
        }

        public void SetupDialog()
        {
            using (SetupDialog dialog = new SetupDialog())
            {
                dialog.ShowDialog();
            }
        }
    }
}
