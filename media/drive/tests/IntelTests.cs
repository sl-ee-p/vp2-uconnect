// Track 2.2, 2.3 & Track 4 unit tests (docs/71):
//   - IndirectTpms (torque-compensated 4-corner wheel share & 3-drive +0.40% slow-puncture alarm)
//   - DieselWearSuite (VGT boost/fuel, spool timing, DPF regen anomaly, TCT shift-settle, brake MJ, warmup slope)
//   - RoadIntelligence (yaw-only standstill zeroing, corners, roundabouts, 72-byte commute fingerprint matching)
//   - VirtualDyno (slope-corrected Natural vs Dynamic curves)
//   - CofanoCards (TripDebrief, StandstillRecordCard, Glance Mode, DPF & Tyre alerts — 0 CAFE image slots)
using System;
using System.Collections.Generic;
using Drive.Core;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;

public static class IntelTests
{
    [Test]
    public static void IndirectTpmsCompensatesTorqueAndAlarmsAfterThreeDrives()
    {
        IndirectTpms tpms = new IndirectTpms();
        // Calibration drive under varying drive torque: front wheels slip +0.15% per +100 raw torque
        for (int i = 0; i < 80; i++)
        {
            double trq = 30 + (i % 4) * 50;
            double slip = (trq - CarScale.FreeWarm) * IndirectTpms.FrontSlipPerRawTorque;
            double[] w = { 1000.0, 1000.0, 1000.0 * (1.0 + slip), 1000.0 * (1.0 + slip) };
            Assert.True(tpms.Add(70, 0.0, 0.0, trq, 5.0, w), "accepted straight steady sample");
        }
        double[] shares = tpms.Shares();
        for (int i = 0; i < 4; i++) Assert.True(Math.Abs(shares[i] - 1.0) < 0.0005, "torque slip regressed out: " + shares[i]);
        Assert.Equal(-1, tpms.FinishDrive(), "calibration drive never alarms");

        // 3 drives with Front-Left (index 3) spinning +0.55% faster (slow puncture)
        for (int drive = 1; drive <= 3; drive++)
        {
            for (int i = 0; i < 70; i++)
                tpms.Add(65, 0.0, 0.0, 30, 0.0, new double[] { 1000, 1000, 1000, 1005.5 });
            int alarm = tpms.FinishDrive();
            Assert.Equal(drive < 3 ? -1 : 3, alarm, "3-drive confirmation on drive " + drive);
        }

        // Calibra gomme resets baseline & streak
        tpms.Calibrate();
        for (int i = 0; i < 70; i++) tpms.Add(65, 0.0, 0.0, 30, 0.0, new double[] { 1000, 1000, 1000, 1000 });
        Assert.Equal(-1, tpms.FinishDrive(), "clean after calibration");
    }

    [Test]
    public static void DieselWearSuiteTracksVgtDpfBrakesTctAndThermostat()
    {
        DieselWearSuite w = new DieselWearSuite();
        // Loaded pull: VGT boost/fuel ratio & spool 0.2 -> 0.6 bar in 0.8 s
        w.Step(0, 60, 2000, 0.25, 4.0, 120, 160, 42, 3, false, false, false);
        w.Step(400, 64, 2150, 0.45, 6.0, 140, 170, 45, 3, false, false, false);
        w.Step(800, 70, 2300, 0.70, 9.5, 160, 180, 50, 3, false, false, false);
        Assert.True(Math.Abs(w.LastSpoolSeconds - 0.8) < 0.01, "spool time: " + w.LastSpoolSeconds);
        Assert.True(w.BoostPerFuel > 0.07 && w.BoostPerFuel < 0.08, "boost/fuel: " + w.BoostPerFuel);

        // TCT upshift 3 -> 4 settling in 0.8 s
        w.Step(1000, 72, 2400, 0.5, 6.0, 110, 100, 55, 4, false, false, false);
        w.Step(1400, 72, 2000, 0.3, 4.0, 80, 80, 60, 4, false, false, false);
        w.Step(1800, 73, 2020, 0.3, 4.0, 80, 80, 71, 4, false, false, false);
        Assert.True(!double.IsNaN(w.MeanShiftSettleS) && w.MeanShiftSettleS < 1.2, "shift settle: " + w.MeanShiftSettleS);

        // Friction braking adds positive brake energy (MJ)
        w.Step(2800, 50, 1500, 0.0, 0.0, 30, 0, 75, 4, true, false, false);
        Assert.True(w.BrakeEnergyMJ > 0.05, "brake energy > 0: " + w.BrakeEnergyMJ);

        // DPF regen anomaly: coasting with zero pedal & rear defrost on, yet fuel = 1.2 L/h for 3.5 s
        for (long t = 3500; t <= 7500; t += 500)
            w.Step(t, 60, 1600, 0.0, 1.2, 30, 0, 85, 4, false, false, true);
        Assert.True(w.DpfRegenActive, "DPF regen detected on persistent coast fuel");

        // Clean DFCO cut clears regen flag
        w.Step(8000, 58, 1550, 0.0, 0.0, 30, 0, 85, 4, false, false, false);
        Assert.False(w.DpfRegenActive, "clean DFCO proves regen ended");
    }

    [Test]
    public static void RoadIntelligenceZeroesYawDetectsRoundaboutsAndMatchesCommute()
    {
        RoadIntelligence a = new RoadIntelligence(), b = new RoadIntelligence();
        // Build two identical commutes with a 2-step yaw bias (raw 2050 at rest) and 3 corners + 1 roundabout (140 deg left)
        foreach (RoadIntelligence ri in new RoadIntelligence[] { a, b })
        {
            long t = 0;
            for (int i = 0; i < 10; i++, t += 100) ri.Step(t, 0, 2050, 0); // standstill yaw-only zeroing
            Assert.True(Math.Abs(ri.YawZero - 2050) < 0.1, "yaw zeroed at standstill");

            // 150 m straight
            for (int i = 0; i < 100; i++, t += 100) ri.Step(t, 54, 2050, 0);
            // 90 deg right turn (-0.30 rad/s for 5.2 s)
            for (int i = 0; i < 52; i++, t += 100) ri.Step(t, 36, 2050 - 0.30 / RoadIntelligence.YawFactor, -0.32);
            // 120 m straight
            for (int i = 0; i < 80; i++, t += 100) ri.Step(t, 54, 2050, 0);
            // Roundabout: 150 deg left turn (+0.45 rad/s for 5.8 s)
            for (int i = 0; i < 58; i++, t += 100) ri.Step(t, 28, 2050 + 0.45 / RoadIntelligence.YawFactor, 0.38);
            // 120 m straight
            for (int i = 0; i < 80; i++, t += 100) ri.Step(t, 54, 2050, 0);
            // Fast sweeping left corner: 60 deg (+0.26 rad/s for 4.0 s, 0.45 g!)
            for (int i = 0; i < 40; i++, t += 100) ri.Step(t, 60, 2050 + 0.26 / RoadIntelligence.YawFactor, 0.45);
            ri.Finish();
        }
        Assert.Equal(1, a.Roundabouts, "detected roundabout");
        Assert.True(a.BestCorner != null && a.BestCorner.PeakLatG >= 0.44, "Curva Migliore tracked");
        byte[] fpa = a.Fingerprint(), fpb = b.Fingerprint();
        Assert.Equal(72, fpa.Length, "72-byte fingerprint");
        Assert.True(RoadIntelligence.Match(fpa, fpb) >= 95.0, "identical commutes match: " + RoadIntelligence.Match(fpa, fpb));
    }

    [Test]
    public static void VirtualDynoComputesSlopeCorrectedNaturalAndDynamicPower()
    {
        VirtualDyno dyno = new VirtualDyno();
        // Flat 3rd-gear pull at 80 km/h, 2500 rpm: 0.22 g sensor accel -> ~99 kW (~135 CV, realistic full-load 1.6 JTDm)
        Assert.True(dyno.Add(DnaMode.Natural, 80, 2500, 0.16, 1.1, 200), "Natural sample");
        Assert.True(dyno.Add(DnaMode.Dynamic, 80, 2500, 0.20, 1.35, 220), "Dynamic sample");
        double nat = dyno.PeakCv(DnaMode.Natural), dyn = dyno.PeakCv(DnaMode.Dynamic);
        Assert.True(nat > 80 && nat < 120 && dyn > nat, "Dynamic > Natural: " + nat + " vs " + dyn);
    }

    [Test]
    public static void ZeroCacheCofanoCardsRenderCleanlyWithZeroImages()
    {
        UnitFont meas = new UnitFont();
        TripDebriefTracker td = new TripDebriefTracker();
        TripDebriefData data = new TripDebriefData();
        data.Km = 16.9; data.AvgL100 = 6.0; data.PeakBoost = 1.4; data.PeakPower = 115; data.MaxG = 0.52; data.MaxWater = 88; data.DfcoPct = 23;
        Assert.False(td.Update(0, true, false, data), "driving");
        Assert.True(td.Update(1000, false, true, data), "engine off in P triggers debrief");
        Assert.True(td.Active(3000), "active during 5 s window");
        Assert.False(td.Active(6000), "dismisses after 5 s");

        StandstillRecordCard rc = new StandstillRecordCard();
        rc.Queue("0-100 km/h", 10.42, 10.66);
        Assert.False(rc.Step(1000, 102), "never opens mid-pull");
        Assert.True(rc.Step(5000, 0), "opens at standstill");
        Assert.True(rc.Active(7000), "visible at standstill");

        foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
            foreach (bool night in new bool[] { true, false })
            {
                List<List<DrawOp>> all = new List<List<DrawOp>>();
                all.Add(CofanoCards.RenderDebrief(data, night, "21:35", lang));
                all.Add(CofanoCards.RenderRecord("0-100 km/h", 10.42, -0.24, night, lang));
                all.Add(CofanoCards.RenderGlance(GlanceMetric.Speed, "130", night, "21:35", lang));
                all.Add(CofanoCards.RenderDpfRegen(true, night, lang));
                all.Add(CofanoCards.RenderTyreAlert(3, 0.48, night, lang));
                foreach (List<DrawOp> ops in all)
                {
                    foreach (DrawOp o in ops)
                    {
                        Assert.True(o.Kind != DrawKind.Image, "zero CAFE image slots");
                        Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240, "inside 400x240");
                        if (o.Kind == DrawKind.Text) Assert.True(meas.Width(o.Text, o.FontPx) <= o.W, "fits: " + o.Text);
                    }
                }
            }
    }
}
