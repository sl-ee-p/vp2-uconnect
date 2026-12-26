// Stand-in for Continental.VehicleBus (docs/01 rule 9): same names and signatures (IL of 12.00.24.01), and as there nothing is read
// before InitCanNetwork, and a failed read sets number and value to 0. Every call is written to FAKE_CALLS, the sending ones too.
//   FAKE_NETWORK   network number (2 = NetIdFgaClassB)      FAKE_MISSING   "214,280": signals the car does not send
//   FAKE_DIE       a read of this signal ends the process, as a fault in the native library would
using System;
using System.IO;

namespace Continental.VehicleEnvironment
{
    public class VehicleSignalTypes
    {
        public enum CANnetworkID : byte { NetIdChrCUSW, NetIdChrPowerNet, NetIdFgaClassB, NetIdFgaAutosar, NetIdFgaNextGen, NetIdLastEntry }
        public struct Signal { public int signal_Id; public ulong signal_value; }
    }

    public class VehicleSignal
    {
        private VehicleSignalTypes.CANnetworkID used = VehicleSignalTypes.CANnetworkID.NetIdLastEntry;
        private static int reads;

        private static string Env(string name) { return Environment.GetEnvironmentVariable(name) ?? ""; }
        private static void Called(string s) { if (Env("FAKE_CALLS") != "") File.AppendAllText(Env("FAKE_CALLS"), s + "\n"); }

        public byte InitCanNetwork()
        {
            Called("InitCanNetwork");
            used = (VehicleSignalTypes.CANnetworkID)(Env("FAKE_NETWORK") == "" ? 2 : int.Parse(Env("FAKE_NETWORK")));
            return 1;
        }

        public VehicleSignalTypes.CANnetworkID GetActualCANNetworkID() { Called("GetActualCANNetworkID"); return used; }

        public bool GetDirectCanSigValueBySigId(out VehicleSignalTypes.Signal sig)
        {
            unsafe { fixed (VehicleSignalTypes.Signal* p = &sig) return Read(p); }
        }

        private unsafe bool Read(VehicleSignalTypes.Signal* s)
        {
            int n = s->signal_Id;
            Called("Read " + n);
            if (Env("FAKE_DIE") == n.ToString()) Environment.Exit(5);
            bool ok = used != VehicleSignalTypes.CANnetworkID.NetIdLastEntry && Array.IndexOf(Env("FAKE_MISSING").Split(','), n.ToString()) < 0;
            if (!ok) { s->signal_Id = 0; s->signal_value = 0; return false; }
            s->signal_value = (ulong)(n * 10 + reads++ % 5);
            return true;
        }

        public bool SetSignalValue(VehicleSignalTypes.Signal sig) { Called("SENT " + sig.signal_Id); return true; }
        public bool ConfirmSignalGroup(int group) { Called("SENT group " + group); return true; }
    }
}
