// The car's signals for the app, READ-ONLY: the three calls of src/CarProbe/Car.cs and nothing else (checked in the compiled app by
// tools/tests/test_drive_app.py). Nothing is registered with the factory's driver, so nothing stays behind (docs/65 §2.2).
using System;
using Continental.VehicleEnvironment;
using Drive.Core;
using Media.Core;

namespace Vp2DriveApp
{
    internal sealed class CarReader : ICarSource
    {
        private readonly LogLine log;
        private VehicleSignal car;

        public CarReader(LogLine log) { this.log = log; }

        /// <summary>Signal numbers mean something else on another network: only the Giulietta's counts.</summary>
        public bool Open()
        {
            if (car == null) car = new VehicleSignal();
            log("car network...");
            byte ready = car.InitCanNetwork();
            VehicleSignalTypes.CANnetworkID id = car.GetActualCANNetworkID();
            log("car network " + ready.ToString() + " " + id.ToString());
            return id == VehicleSignalTypes.CANnetworkID.NetIdFgaClassB;
        }

        public bool Read(int signal, out ulong raw)
        {
            VehicleSignalTypes.Signal s = new VehicleSignalTypes.Signal();
            s.signal_Id = signal;
            bool ok = car.GetDirectCanSigValueBySigId(out s);
            raw = ok ? s.signal_value : 0;
            return ok;
        }
    }
}
