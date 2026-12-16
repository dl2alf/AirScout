using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Globalization;
using System.IO;
using AirScout.Core;
using AirScout.Aircrafts;
using ScoutBase.Core;
using ScoutBase.Stations;
using ScoutBase.Elevation;
using ScoutBase.Propagation;
using AirScout.AircraftPositions;
using AirScout.Signals;

namespace AirScout
{
    public partial class CrossingHistoryDlg : Form
    {

        DateTime From;
        DateTime To;
        int Stepwidth;
        List<PlaneInfo> AllPositions;
        List<PlaneInfo> NearestPositions = new List<PlaneInfo>();

        PropagationPathDesignator PPath;
        // snapshot of the effective propagation path of the live view (same stations, band and settings), if available
        PropagationPathDesignator LivePath = null;

        const int TOOLTIP_XOFFSET =3;
        const int TOOLTIP_YOFFSET = 3;

        List<PlaneInfo> Crossings = new List<PlaneInfo>();

        public CrossingHistoryDlg(DateTime from, DateTime to, int stepwidth, ref List<PlaneInfo> alllpositions, PropagationPathDesignator livepath = null)
        {
            LivePath = livepath;
            InitializeComponent();
            From = new DateTime(from.Year, from.Month, from.Day, 0, 0, 0, 0, from.Kind);
            DateTime oldest = AircraftPositionData.Database.AircraftPositionOldestEntry();
            if (From < oldest)
                From = oldest;
            To = to;
            // check bounds
            if (From > To)
                From = To;
            Stepwidth = stepwidth;
            AllPositions = alllpositions;
            // set minimum stepwidth to 1sec
            if (Stepwidth <= 0)
                Stepwidth = 1;
            this.Text = "Path Crossing History: " + Properties.Settings.Default.MyCall + " >>> " + Properties.Settings.Default.DXCall;
            btn_History_Export.Enabled = false;

        }

        private void ResolvePropagationPath()
        {
            // fallback only: resolve the propagation path if no snapshot of the live path is available
            bw_History.ReportProgress(0, "Calculating Path....");
            LocationDesignator mycall = StationData.Database.LocationFindOrCreate(Properties.Settings.Default.MyCall, MaidenheadLocator.LocFromLatLon(Properties.Settings.Default.MyLat, Properties.Settings.Default.MyLon, false, 3));
            // keep the unshifted position (where local obstructions are stored)
            double myrawlat = mycall.Lat;
            double myrawlon = mycall.Lon;
            QRVDesignator myqrv = StationData.Database.QRVFindOrCreateDefault(mycall.Call, mycall.Loc, Properties.Settings.Default.Band);
            // set qrv defaults if zero
            if (myqrv.AntennaHeight == 0)
                myqrv.AntennaHeight = StationData.Database.QRVGetDefaultAntennaHeight(Properties.Settings.Default.Band);
            if (myqrv.AntennaGain == 0)
                myqrv.AntennaGain = StationData.Database.QRVGetDefaultAntennaGain(Properties.Settings.Default.Band);
            if (myqrv.Power == 0)
                myqrv.Power = StationData.Database.QRVGetDefaultPower(Properties.Settings.Default.Band);
            if (Properties.Settings.Default.Path_BestCaseElevation)
            {
                if (!MaidenheadLocator.IsPrecise(mycall.Lat, mycall.Lon, 3))
                {
                    ElvMinMaxInfo maxinfo = ElevationData.Database.ElevationTileFindMinMaxInfo(mycall.Loc, Properties.Settings.Default.ElevationModel);
                    if (maxinfo != null)
                    {
                        mycall.Lat = maxinfo.MaxLat;
                        mycall.Lon = maxinfo.MaxLon;
                    }
                }
            }
            LocationDesignator dxcall = StationData.Database.LocationFindOrCreate(Properties.Settings.Default.DXCall, MaidenheadLocator.LocFromLatLon(Properties.Settings.Default.DXLat, Properties.Settings.Default.DXLon, false, 3));
            // keep the unshifted position
            double dxrawlat = dxcall.Lat;
            double dxrawlon = dxcall.Lon;
            QRVDesignator dxqrv = StationData.Database.QRVFindOrCreateDefault(dxcall.Call, dxcall.Loc, Properties.Settings.Default.Band);
            // set qrv defaults if zero
            if (dxqrv.AntennaHeight == 0)
                dxqrv.AntennaHeight = StationData.Database.QRVGetDefaultAntennaHeight(Properties.Settings.Default.Band);
            if (dxqrv.AntennaGain == 0)
                dxqrv.AntennaGain = StationData.Database.QRVGetDefaultAntennaGain(Properties.Settings.Default.Band);
            if (dxqrv.Power == 0)
                dxqrv.Power = StationData.Database.QRVGetDefaultPower(Properties.Settings.Default.Band);
            if (Properties.Settings.Default.Path_BestCaseElevation)
            {
                if (!MaidenheadLocator.IsPrecise(dxcall.Lat, dxcall.Lon, 3))
                {
                    ElvMinMaxInfo maxinfo = ElevationData.Database.ElevationTileFindMinMaxInfo(dxcall.Loc, Properties.Settings.Default.ElevationModel);
                    if (maxinfo != null)
                    {
                        dxcall.Lat = maxinfo.MaxLat;
                        dxcall.Lon = maxinfo.MaxLon;
                    }
                }
            }

            // find local obstruction, if any
            // the local obstruction is stored at the unshifted station position --> look it up and get its bearing there, not at a best case position
            LocalObstructionDesignator o = ElevationData.Database.LocalObstructionFind(myrawlat, myrawlon, Properties.Settings.Default.ElevationModel);
            double mybearing = LatLon.Bearing(myrawlat, myrawlon, dxrawlat, dxrawlon);
            double myobstr = (o != null) ? o.GetObstruction(myqrv.AntennaHeight, mybearing) : double.MinValue;
            
            // try to find propagation path in database or create new one and store
            PPath = PropagationData.Database.PropagationPathFindOrCreateFromLatLon(
                bw_History,
                mycall.Lat,
                mycall.Lon,
                ElevationData.Database[mycall.Lat, mycall.Lon,Properties.Settings.Default.ElevationModel] + myqrv.AntennaHeight,
                dxcall.Lat,
                dxcall.Lon,
                ElevationData.Database[dxcall.Lat, dxcall.Lon,Properties.Settings.Default.ElevationModel] + dxqrv.AntennaHeight,
                Bands.ToGHz(Properties.Settings.Default.Band),
                LatLon.Earth.Radius * Properties.Settings.Default.Path_Band_Settings[Properties.Settings.Default.Band].K_Factor,
                Properties.Settings.Default.Path_Band_Settings[Properties.Settings.Default.Band].F1_Clearance,
                ElevationData.Database.GetDefaultStepWidth(Properties.Settings.Default.ElevationModel),
                Properties.Settings.Default.ElevationModel,
                myobstr);
        }

        private void bw_History_DoWork(object sender, DoWorkEventArgs e)
        {
            // check that Stepwidth ist positive in any case
            if (Properties.Settings.Default.Path_History_StepWidth <= 0)
                Properties.Settings.Default.Path_History_StepWidth = 1;
            // use the same effective propagation path as the live view (same position, best case and elevation rules)
            if (LivePath != null)
                PPath = LivePath;
            else
                ResolvePropagationPath();
            DateTime time = From;
            lock (Crossings)
            {
                Crossings.Clear();
            }
            lock(NearestPositions)
            {
                NearestPositions.Clear();
            }
            // pre-select nearest positions only
            bw_History.ReportProgress(0, "Pre-selecting nearest positions...");
            LatLon.GPoint midpoint = PPath.GetMidPoint();
            // coarse pre-filter only: the configured midpoint radius is applied to the forecast positions at each step (GetNearestPlanes)
            // use the configured radius (< 0 = unlimited, 0 = half path length) widened by the distance a report can travel during one TTL
            double maxradius = Properties.Settings.Default.Planes_Filter_Max_Circumcircle;
            if (maxradius == 0)
                maxradius = PPath.Distance / 2;
            // include one TTL before From (pre-roll for the first evaluation step)
            DateTime preselectfrom = From.AddMinutes(-Properties.Settings.Default.Planes_Position_TTL);
            foreach (PlaneInfo info in AllPositions)
            {
                double maxdist = maxradius + UnitConverter.kts_kmh(Math.Max(info.Speed, 800)) * Properties.Settings.Default.Planes_Position_TTL / 60.0;
                if ((info.Time >= preselectfrom) && (info.Time <= To) && ((maxradius < 0) || (LatLon.Distance(info.Lat, info.Lon, midpoint.Lat, midpoint.Lon) <= maxdist)))
                {
                    lock (NearestPositions)
                    {
                        NearestPositions.Add(info);
                    }
                    if (NearestPositions.Count % 1000 == 0)
                        bw_History.ReportProgress(0, "Pre-selecting nearest positions..." + "[" + NearestPositions.Count.ToString() + "]");
                }
                if (bw_History.CancellationPending)
                    break;
            }
            bw_History.ReportProgress(0, "Pre-selecting nearest positions finished, " + NearestPositions.Count.ToString() + " positions.");
            // return if no positions left over
            if (NearestPositions.Count == 0)
                return;
            // evaluate at From and then every step through To (inclusive)
            // the plane position cache is kept over all steps, its window advances with the time
            PlaneInfoCache ac = new PlaneInfoCache();
            // index of the next report not consumed so far, kept independently of the window contents
            int nextindex = 0;
            // pre-roll: reports older than one TTL before From cannot be eligible at the first step
            DateTime preroll = From.AddMinutes(-Properties.Settings.Default.Planes_Position_TTL);
            while ((nextindex < NearestPositions.Count) && (NearestPositions[nextindex].Time < preroll))
                nextindex++;
            time = From;
            while ((!bw_History.CancellationPending) && (time <= To))
            {
                if (Crossings.Count % 1000 == 0)
                    bw_History.ReportProgress(0, "Calculating at " + time.ToString("yyyy-MM-dd HH:mm:ss") + ", " + Crossings.Count.ToString() + " crossings so far.");
                // consume all reports at or before the current step
                // reports older than one TTL before the step are expired by GetAll
                while ((!bw_History.CancellationPending) && (nextindex < NearestPositions.Count) && (NearestPositions[nextindex].Time <= time))
                {
                    lock (ac)
                    {
                        ac.InsertOrUpdateIfNewer(NearestPositions[nextindex]);
                    }
                    nextindex++;
                }
                List<PlaneInfo> allplanes = ac.GetAll(time, Properties.Settings.Default.Planes_Position_TTL);
                // get nearest planes
                List<PlaneInfo> nearestplanes = AircraftData.Database.GetNearestPlanes(time, PPath, allplanes, Properties.Settings.Default.Planes_Filter_Max_Circumcircle, Properties.Settings.Default.Path_Band_Settings[Properties.Settings.Default.Band].MaxDistance, Properties.Settings.Default.Planes_MaxAlt, Properties.Settings.Default.Planes_MaxDelta);
                if ((nearestplanes != null) && (nearestplanes.Count() > 0))
                {
                    // get all planes crossing the path
                    foreach (PlaneInfo plane in nearestplanes)
                    {
                        if (plane.IntQRB <= Properties.Settings.Default.Path_Band_Settings[Properties.Settings.Default.Band].MaxDistance)
                        {
                            // check if level value is available
                            SignalLevelDesignator ad = SignalData.Database.SignalLevelFind(plane.Time);
                            if (ad != null)
                                plane.SignalStrength = ad.Level;
                            else
                                plane.SignalStrength = double.MinValue;
                            lock (Crossings)
                            {
                                if (!Properties.Settings.Default.Analysis_CrossingHistory_WithSignalLevel || (ad != null))
                                    Crossings.Add(plane);
                            }
                        }
                        bw_History.ReportProgress(0, "Calculating at " + time.ToString("yyyy-MM-dd HH:mm:ss") + ", " + Crossings.Count.ToString() + " crossings so far.");
                    }
                }
                time = time.AddSeconds(Stepwidth);
            }
            bw_History.ReportProgress(100, "Calculation done.");
        }

        private void bw_History_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (e.ProgressPercentage == 0)
            {
                tsl_Main.Text = (string)e.UserState;
//                ss_Main.Refresh();
            }
            else if (e.ProgressPercentage == 100)
            {
                tsl_Main.Text = (string)e.UserState;
                // this.Refresh();
                try
                {
                    Dictionary<DateTime, int> planeshi = new Dictionary<DateTime, int>();
                    Dictionary<DateTime, int> planeslo = new Dictionary<DateTime, int>();
                    foreach (PlaneInfo pl in Crossings)
                    {
                        if (pl.Potential == 100)
                        {
                            if (!planeshi.ContainsKey(pl.Time))
                                planeshi[pl.Time] = 0;
                            planeshi[pl.Time]++;
                        }
                        else
                        {
                            if (!planeslo.ContainsKey(pl.Time))
                                planeslo[pl.Time] = 0;
                            planeslo[pl.Time]++;
                        }
                    }
                    foreach (DateTime time in planeshi.Keys)
                    {
                        ch_Crossing_History.Series["Count_Hi"].Points.AddXY(time, planeshi[time]);
                        if (!planeslo.ContainsKey(time))
                            ch_Crossing_History.Series["Count_Lo"].Points.AddXY(time, 0);
                    }
                    foreach (DateTime time in planeslo.Keys)
                    {
                        ch_Crossing_History.Series["Count_Lo"].Points.AddXY(time, planeslo[time]);
                        if (!planeshi.ContainsKey(time))
                            ch_Crossing_History.Series["Count_Hi"].Points.AddXY(time, 0);
                    }
                    ch_Crossing_History.Show();
                }
                catch (Exception ex) 
                {
                    tsl_Main.Text = "Error while calculating crossings: " + ex.ToString();
                    ss_Main.Refresh();
                }
            }
        }

        private void bw_History_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (!bw_History.CancellationPending)
                btn_History_Export.Enabled = true;
        }

        private void btn_History_Calculate_Click(object sender, EventArgs e)
        {
            btn_History_Calculate.Enabled = false;
            // drwaing charts
            ch_Crossing_History.Series.Clear();
            ch_Crossing_History.Series.Add("Count_Lo");
            ch_Crossing_History.Series["Count_Lo"].ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Column;
            ch_Crossing_History.Series["Count_Lo"].Color = Color.Blue;
            ch_Crossing_History.Series["Count_Lo"].BorderWidth = 2;
            ch_Crossing_History.Series["Count_Lo"].BackSecondaryColor = Color.Blue;
            ch_Crossing_History.Series["Count_Lo"].XValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.DateTime;
//            ch_Crossing_History.Series["Count_Lo"]["PointWidth"] = "1";
            ch_Crossing_History.Series.Add("Count_Hi");
            ch_Crossing_History.Series["Count_Hi"].ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Column;
            ch_Crossing_History.Series["Count_Hi"].Color = Color.Red;
            ch_Crossing_History.Series["Count_Hi"].BorderWidth = 2;
            ch_Crossing_History.Series["Count_Hi"].BackSecondaryColor = Color.Red;
            ch_Crossing_History.Series["Count_Hi"].XValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.DateTime;
//            ch_Crossing_History.Series["Count_Hi"]["PointWidth"] = "1";

            ch_Crossing_History.ChartAreas[0].AxisX.LabelStyle.Format = "yyyy-MM-dd\nHH:mm:ss";
            bw_History.RunWorkerAsync();
        }

        private void btn_History_Export_Click(object sender, EventArgs e)
        {
            if (PPath == null)
                return;
            if (Crossings == null)
                return;
            if (Crossings.Count() <= 0)
                return;
            tsl_Main.Text = "Checking ambiguous crossings...";
            // partition the crossings into groups separated by gaps strictly greater than the configured gap
            // mark every member of a group as ambiguous iff its group contains at least two different planes (also the last group)
            int start = 0;
            for (int i = 1; i <= Crossings.Count; i++)
            {
                if ((i == Crossings.Count) || ((Crossings[i].Time - Crossings[i - 1].Time).TotalSeconds > (double)Properties.Settings.Default.Analysis_CrossingHistory_AmbigousGap))
                {
                    // gap detected --> check group [start .. i-1]
                    HashSet<string> hexes = new HashSet<string>();
                    for (int j = start; j < i; j++)
                        hexes.Add(Crossings[j].Hex);
                    for (int j = start; j < i; j++)
                        Crossings[j].Ambiguous = hexes.Count > 1;
                    // start new crossing
                    start = i;
                }
            }
            CultureInfo uiculture = CultureInfo.CurrentUICulture;
            SaveFileDialog Dlg = new SaveFileDialog();
            Dlg.AddExtension = true;
            Dlg.DefaultExt = "csv";
            Dlg.FileName = "Path Crossing History_" + Properties.Settings.Default.MyCall + "_" + Properties.Settings.Default.DXCall + "_" + From.ToString("yyyyMMdd_HHmmss") + "_to_" + To.ToString("yyyyMMdd_HHmmss");
//            Dlg.InitialDirectory = Application.StartupPath;
            Dlg.OverwritePrompt = true;
            string separator = SupportFunctions.GetCSVSeparator();
            if (Dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                using (StreamWriter sw = new StreamWriter(Dlg.FileName))
                {
                    sw.WriteLine("time[utc]" +
                        "call" +
                        "lat[deg]" +
                        "lon[deg]" +
                        "type" +
                        "category" +
                        "potential" +
                        "track[deg]" +
                        "alt[m]" +
                        "altdiff[m]" +
                        "dist[km]" +
                        "crossangle[deg]" +
                        "squint[deg]" +
                        "dist1[km]" +
                        "dist2[km]" +
                        "eps1[deg]" +
                        "eps2[deg]" +
                        "theta1[deg]" +
                        "theta2[deg]" +
                        "signal_strength[dB]" +
                        "ambiguous");
                    foreach (PlaneInfo plane in Crossings)
                    {
                        double a1 = LatLon.Distance(PPath.Lat1, PPath.Lon1, plane.Lat, plane.Lon);
                        double a2 = LatLon.Distance(PPath.Lat2, PPath.Lon2, plane.Lat, plane.Lon);
                        double sl = plane.SignalStrength;
                        if (sl == double.MinValue)
                            sl = -255;
                        sw.WriteLine(plane.Time.ToString("yyyy-MM-dd HH:mm:ss") + separator +
                            plane.Call + separator +
                            plane.Lat.ToString("F8", uiculture) + separator +
                            plane.Lon.ToString("F8", uiculture) + separator +
                            plane.Type + separator +
                            plane.Category.ToString() + separator +
                            plane.Potential.ToString() + separator +
                            plane.Track.ToString("F8", uiculture) + separator +
                            plane.Alt_m.ToString("F8", uiculture) + separator +
                            plane.AltDiff.ToString("F8", uiculture) + separator +
                            plane.IntQRB.ToString("F8", uiculture) + separator +
                            (plane.Angle / Math.PI * 180.0).ToString("F8", uiculture) + separator +
                            (plane.Squint / Math.PI * 180.0).ToString("F8", uiculture) + separator +
                            a1.ToString("F8", uiculture) + separator +
                            a2.ToString("F8", uiculture) + separator +
                            (plane.Eps1 / Math.PI * 180.0).ToString("F8", uiculture) + separator +
                            (plane.Eps2 / Math.PI * 180.0).ToString("F8", uiculture) + separator +
                            (plane.Theta1 / Math.PI * 180.0).ToString("F8", uiculture) + separator +
                            (plane.Theta2 / Math.PI * 180.0).ToString("F8", uiculture) + separator +
                            sl.ToString("F2", uiculture) + separator +
                            plane.Ambiguous.ToString());
                    }
                }
                tsl_Main.Text = "Export done.";
            }
        }

        private void CrossingHistoryDlg_FormClosing(object sender, FormClosingEventArgs e)
        {
            bw_History.CancelAsync();
        }

        private void btn_History_Cancel_Click(object sender, EventArgs e)
        {
            bw_History.CancelAsync();
            this.Close();
        }

        private void ch_Crossing_History_MouseMove(object sender, MouseEventArgs e)
        {
        }
    }
}
